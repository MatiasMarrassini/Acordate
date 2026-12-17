namespace Acordate.Services;

public static class Reordenar
{
    /// <summary>Una copia con el elemento de <paramref name="desde"/> puesto en <paramref name="hasta"/>; con índices inválidos, sin cambios.</summary>
    public static List<T> Mover<T>(IReadOnlyList<T> lista, int desde, int hasta)
    {
        var copia = lista.ToList();
        if (desde == hasta || desde < 0 || hasta < 0 || desde >= copia.Count || hasta >= copia.Count) return copia;
        var item = copia[desde];
        copia.RemoveAt(desde);
        copia.Insert(hasta, item);
        return copia;
    }
}
