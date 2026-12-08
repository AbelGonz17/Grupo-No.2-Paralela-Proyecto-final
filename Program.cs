using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SimuladorEntregas;

/// <summary>
/// </summary>
public sealed class Acumulador
{
    public long Cantidad;
    public long SumaSegundos;
    public int Minimo = int.MaxValue;
    public int Maximo = int.MinValue;
    public long HastaTreintaMin;   
    public long MasDeCuarentaYCinco; 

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

    public double PromedioMinutos => Cantidad == 0 ? 0 : (double)SumaSegundos / Cantidad / 60.0;
    public double PorcentajeHasta30 => Cantidad == 0 ? 0 : 100.0 * HastaTreintaMin / Cantidad;
    public double PorcentajeMasDe45 => Cantidad == 0 ? 0 : 100.0 * MasDeCuarentaYCinco / Cantidad;
}

public static class Simulador
{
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


}
