namespace SimuladorEntregas;

public static class SimuladorSecuencial
{
    public static Acumulador Ejecutar(byte[] datos, int n)
    {
        var acc = new Acumulador();
        ProcesarRango(datos, 0, n, acc);
        return acc;
    }

    public static void ProcesarRango(byte[] datos, int desde, int hasta, Acumulador acc)
    {
        for (int i = desde; i < hasta; i++)
        {
            int k = i * Simulador.Tramos;
            acc.Agregar(Simulador.TiempoEntrega(datos[k], datos[k + 1], datos[k + 2]));
        }
    }
}
