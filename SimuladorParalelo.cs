namespace SimuladorEntregas;

public static class SimuladorParalelo
{
    public static Acumulador Ejecutar(byte[] datos, int n, int tamanoBloque)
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
                SimuladorSecuencial.ProcesarRango(datos, desde, hasta, local);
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
