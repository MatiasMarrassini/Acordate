using System.Globalization;
using Acordate.Models;

namespace Acordate.Services;


/// <summary>Cómo se ven, se buscan y se ordenan las notas (diseño §10). Lógica pura.</summary>
public static class FormatoNota
{
    public static IReadOnlyList<Nota> Ordenar(IEnumerable<Nota> notas) =>
        notas.OrderByDescending(n => n.Fijada).ThenByDescending(n => n.ActualizadoEn).ToList();

    /// <summary>Busca en título y cuerpo sin distinguir mayúsculas ni tildes; mantiene el orden.</summary>
    public static IReadOnlyList<Nota> Filtrar(IEnumerable<Nota> notas, string? busqueda)
    {
        var texto = busqueda?.Trim();
        if (string.IsNullOrEmpty(texto)) return notas.ToList();
        return notas.Where(n => Texto.Contiene(n.Titulo, texto) || Texto.Contiene(n.Cuerpo, texto)).ToList();
    }
}
