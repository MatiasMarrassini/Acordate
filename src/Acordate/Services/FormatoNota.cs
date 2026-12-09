using System.Globalization;
using Acordate.Models;

namespace Acordate.Services;

public sealed record LineaNota(bool EsVineta, string Texto);

/// <summary>Cómo se ven, se buscan y se ordenan las notas (diseño §10). Lógica pura.</summary>
public static class FormatoNota
{
    /// <summary>Las líneas que empiezan con "-" (con o sin espacios adelante) son viñetas.</summary>
    public static IReadOnlyList<LineaNota> Lineas(string cuerpo) =>
        (cuerpo ?? "").Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Select(l => l.TrimStart().StartsWith('-')
                ? new LineaNota(true, l.TrimStart()[1..].Trim())
                : new LineaNota(false, l))
            .ToList();

    public static IReadOnlyList<Nota> Ordenar(IEnumerable<Nota> notas) =>
        notas.OrderByDescending(n => n.Fijada).ThenByDescending(n => n.ActualizadoEn).ToList();

    /// <summary>Busca en título y cuerpo sin distinguir mayúsculas ni tildes; mantiene el orden.</summary>
    public static IReadOnlyList<Nota> Filtrar(IEnumerable<Nota> notas, string? busqueda)
    {
        var texto = busqueda?.Trim();
        if (string.IsNullOrEmpty(texto)) return notas.ToList();
        return notas.Where(n => Contiene(n.Titulo, texto) || Contiene(n.Cuerpo, texto)).ToList();
    }

    private static bool Contiene(string? donde, string texto) =>
        !string.IsNullOrEmpty(donde) &&
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(donde, texto, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
