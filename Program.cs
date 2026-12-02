using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SimuladorEntregas;

/// <summary>
/// Acumulador de resultados. Cada hilo usa uno propio (local) y luego se combinan.
/// Todo se trabaja en segundos enteros.
/// </summary>
public sealed class Acumulador
{
    public long Cantidad;
    public long SumaSegundos;
    public int Minimo = int.MaxValue;
    public int Maximo = int.MinValue;
    public long HastaTreintaMin;   // <= 30 min (1800 s) inclusive
    public long MasDeCuarentaYCinco; // > 45 min (2700 s)

    public void Agregar(int totalSegundos)
    {
        Cantidad++;
        SumaSegundos += totalSegundos;
        if (totalSegundos < Minimo) Minimo = totalSegundos;
        if (totalSegundos > Maximo) Maximo = totalSegundos;
        if (totalSegundos <= Simulador.LimiteTreintaSeg) HastaTreintaMin++;
        if (totalSegundos > Simulador.LimiteCuarentaYCincoSeg) MasDeCuarentaYCinco++;
    }

    public void Combinar(Acumulador otro)
    {
        Cantidad += otro.Cantidad;
        SumaSegundos += otro.SumaSegundos;
        if (otro.Minimo < Minimo) Minimo = otro.Minimo;
        if (otro.Maximo > Maximo) Maximo = otro.Maximo;
        HastaTreintaMin += otro.HastaTreintaMin;
        MasDeCuarentaYCinco += otro.MasDeCuarentaYCinco;
    }

    public bool IgualA(Acumulador o) =>
        Cantidad == o.Cantidad &&
        SumaSegundos == o.SumaSegundos &&
        Minimo == o.Minimo &&
        Maximo == o.Maximo &&
        HastaTreintaMin == o.HastaTreintaMin &&
        MasDeCuarentaYCinco == o.MasDeCuarentaYCinco;

    // Promedio y porcentajes se calculan SIEMPRE a partir de los totales.
    public double PromedioMinutos => Cantidad == 0 ? 0 : (double)SumaSegundos / Cantidad / 60.0;
    public double PorcentajeHasta30 => Cantidad == 0 ? 0 : 100.0 * HastaTreintaMin / Cantidad;
    public double PorcentajeMasDe45 => Cantidad == 0 ? 0 : 100.0 * MasDeCuarentaYCinco / Cantidad;
}

public static class Simulador
{
    // Tiempos base en segundos: 8, 12 y 5 minutos.
    public static readonly int[] BaseTramosSeg = { 8 * 60, 12 * 60, 5 * 60 };
    public const int Tramos = 3;
    public const int LimiteTreintaSeg = 30 * 60;
    public const int LimiteCuarentaYCincoSeg = 45 * 60;
    public const ulong Semilla = 20260101UL;

    /// <summary>Tiempo de un tramo según el entero r (0-99). Aritmética entera exacta.</summary>
    public static int TiempoTramo(int baseSeg, int r)
    {
        if (r < 60) return baseSeg;          // 0-59: normal
        if (r < 90) return baseSeg * 3 / 2;  // 60-89: +50 %
        return baseSeg * 2;                  // 90-99: se duplica
    }

    public static int TiempoEntrega(int r1, int r2, int r3) =>
        TiempoTramo(BaseTramosSeg[0], r1) +
        TiempoTramo(BaseTramosSeg[1], r2) +
        TiempoTramo(BaseTramosSeg[2], r3);

    // Generador reproducible (SplitMix64): depende solo de (semilla, id, tramo),
    // nunca del orden de ejecución de los hilos.
    private static ulong SplitMix64(ulong x)
    {
        unchecked
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }
    }

    /// <summary>Genera (fuera de la medición) los n*3 enteros 0..99 de todos los escenarios.</summary>
    public static byte[] GenerarDatos(int n)
    {
        var datos = new byte[(long)n * Tramos];
        for (int i = 0; i < n; i++)
        {
            for (int t = 0; t < Tramos; t++)
            {
                ulong h = SplitMix64(Semilla ^ (ulong)(i * (long)Tramos + t));
                datos[(long)i * Tramos + t] = (byte)(h % 100UL);
            }
        }
        return datos;
    }

    private static void ProcesarRango(byte[] datos, int desde, int hasta, Acumulador acc)
    {
        for (int i = desde; i < hasta; i++)
        {
            int k = i * Tramos;
            acc.Agregar(TiempoEntrega(datos[k], datos[k + 1], datos[k + 2]));
        }
    }

    public static Acumulador Secuencial(byte[] datos, int n)
    {
        var acc = new Acumulador();
        ProcesarRango(datos, 0, n, acc);
        return acc;
    }

    public static Acumulador Paralelo(byte[] datos, int n, int tamanoBloque)
    {
        var total = new Acumulador();   // única variable compartida (protegida con lock)
        var candado = new object();
        int bloques = (n + tamanoBloque - 1) / tamanoBloque;

        Parallel.For(0, bloques,
            // localInit: acumulador propio de cada tarea (sin compartir)
            () => new Acumulador(),
            // cuerpo: cada iteración procesa un bloque contiguo de simulaciones
            (b, _, local) =>
            {
                int desde = b * tamanoBloque;
                int hasta = Math.Min(n, desde + tamanoBloque);
                ProcesarRango(datos, desde, hasta, local);
                return local;
            },
            // localFinally: combinación segura, una sola vez por tarea
            local =>
            {
                lock (candado) total.Combinar(local);
            });

        return total;
    }
}

public static class Program
{
    private const int Calentamientos = 1;
    private const int Mediciones = 5;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string F(double v, int dec = 2) => v.ToString("F" + dec, Inv).Replace('.', ',');
    private static string Miles(long v) => v.ToString("N0", Inv).Replace(',', ' ');

    public static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        int[] tamanos = { 10_000, 100_000, 1_000_000 };
        if (args.Length > 0)
        {
            try { tamanos = args.Select(a => int.Parse(a.Replace("_", ""), Inv)).ToArray(); }
            catch
            {
                Console.WriteLine("Uso: dotnet run -c Release -- [n1 n2 n3 ...]");
                return 2;
            }
            if (tamanos.Any(n => n <= 0))
            {
                Console.WriteLine("Las cantidades deben ser mayores que cero.");
                return 2;
            }
        }

        Console.WriteLine("=== Simulador de tiempos de entrega: secuencial vs Parallel.For ===");
        Console.WriteLine($"Procesador: {NombreProcesador()}");
        Console.WriteLine($"Núcleos lógicos: {Environment.ProcessorCount}");
        Console.WriteLine($"Runtime: {RuntimeInformation.FrameworkDescription} | SO: {RuntimeInformation.OSDescription}");
        Console.WriteLine();

        if (!AutoPrueba()) return 1;

        bool todoOk = true;
        foreach (int n in tamanos)
            todoOk &= Ejecutar(n);

        Console.WriteLine();
        Console.WriteLine(todoOk
            ? "RESULTADO GLOBAL: todas las validaciones secuencial vs paralelo coinciden."
            : "RESULTADO GLOBAL: HAY DIFERENCIAS entre secuencial y paralelo.");
        return todoOk ? 0 : 1;
    }

    /// <summary>Verifica el ejemplo del enunciado: normal, moderada, congestionada = 8+18+10 = 36 min.</summary>
    private static bool AutoPrueba()
    {
        int seg = Simulador.TiempoEntrega(10, 70, 95); // normal, moderada, congestionada
        bool ok = seg == 36 * 60
                  && Simulador.TiempoTramo(480, 59) == 480
                  && Simulador.TiempoTramo(480, 60) == 720
                  && Simulador.TiempoTramo(480, 89) == 720
                  && Simulador.TiempoTramo(480, 90) == 960
                  && Simulador.TiempoTramo(300, 70) == 450;

        var a = new Acumulador();
        a.Agregar(seg);
        ok &= a.HastaTreintaMin == 0 && a.MasDeCuarentaYCinco == 0;

        Console.WriteLine($"Autoprueba del ejemplo del enunciado (36 min, no <=30 ni >45): {(ok ? "OK" : "FALLÓ")}");
        Console.WriteLine();
        return ok;
    }

    private static bool Ejecutar(int n)
    {
        Console.WriteLine($"--- {Miles(n)} simulaciones ---");

        // Preparación de datos: FUERA de la medición.
        byte[] datos = Simulador.GenerarDatos(n);
        int bloque = Math.Max(1_000, n / (Environment.ProcessorCount * 8));

        Acumulador resSec = null!, resPar = null!;

        // Calentamiento (JIT, pool de hilos, caché)
        for (int i = 0; i < Calentamientos; i++)
        {
            resSec = Simulador.Secuencial(datos, n);
            resPar = Simulador.Paralelo(datos, n, bloque);
        }

        var tSec = new double[Mediciones];
        var tPar = new double[Mediciones];

        for (int i = 0; i < Mediciones; i++)
        {
            long ini = Stopwatch.GetTimestamp();
            resSec = Simulador.Secuencial(datos, n);
            tSec[i] = Stopwatch.GetElapsedTime(ini).TotalMilliseconds;

            ini = Stopwatch.GetTimestamp();
            resPar = Simulador.Paralelo(datos, n, bloque);
            tPar[i] = Stopwatch.GetElapsedTime(ini).TotalMilliseconds;
        }

        double medSec = Mediana(tSec);
        double medPar = Mediana(tPar);
        double speedup = medPar > 0 ? medSec / medPar : double.NaN;

        bool coincide = resSec.IgualA(resPar)
                        && resSec.Cantidad == n
                        && F(resSec.PromedioMinutos) == F(resPar.PromedioMinutos)
                        && F(resSec.PorcentajeHasta30) == F(resPar.PorcentajeHasta30)
                        && F(resSec.PorcentajeMasDe45) == F(resPar.PorcentajeMasDe45);

        Console.WriteLine($"Simulaciones:                    {Miles(resPar.Cantidad)}");
        Console.WriteLine($"Suma total de segundos:          {Miles(resPar.SumaSegundos)}");
        Console.WriteLine($"Tiempo promedio de entrega:      {F(resPar.PromedioMinutos)} minutos");
        Console.WriteLine($"Tiempo mínimo / máximo:          {F(resPar.Minimo / 60.0)} / {F(resPar.Maximo / 60.0)} minutos");
        Console.WriteLine($"Entregas hasta 30 minutos:       {Miles(resPar.HastaTreintaMin)} ({F(resPar.PorcentajeHasta30)} %)");
        Console.WriteLine($"Entregas de más de 45 minutos:   {Miles(resPar.MasDeCuarentaYCinco)} ({F(resPar.PorcentajeMasDe45)} %)");
        Console.WriteLine($"Validación secuencial vs paralelo: {(coincide ? "Coinciden" : "NO COINCIDEN")}");
        Console.WriteLine($"Mediciones secuencial (ms):      {string.Join(" | ", tSec.Select(x => F(x, 3)))}");
        Console.WriteLine($"Mediciones paralelo (ms):        {string.Join(" | ", tPar.Select(x => F(x, 3)))}");
        Console.WriteLine($"Mediana secuencial / paralelo:   {F(medSec, 3)} / {F(medPar, 3)} ms");
        Console.WriteLine($"Speedup:                         {F(speedup)} veces");
        Console.WriteLine();

        return coincide;
    }

    private static double Mediana(double[] v)
    {
        var s = (double[])v.Clone();
        Array.Sort(s);
        int m = s.Length / 2;
        return s.Length % 2 == 1 ? s[m] : (s[m - 1] + s[m]) / 2.0;
    }

    private static string NombreProcesador()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && File.Exists("/proc/cpuinfo"))
            {
                var linea = File.ReadLines("/proc/cpuinfo")
                    .FirstOrDefault(l => l.StartsWith("model name", StringComparison.OrdinalIgnoreCase));
                if (linea != null)
                {
                    int i = linea.IndexOf(':');
                    if (i >= 0) return linea[(i + 1)..].Trim();
                }
            }
            var env = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER");
            if (!string.IsNullOrWhiteSpace(env)) return env;
        }
        catch { /* se ignora y se usa el valor por defecto */ }
        return RuntimeInformation.ProcessArchitecture.ToString();
    }
}
