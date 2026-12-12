using System.Globalization;

namespace Acordate.Services;

/// <summary>Comparaciones de texto para las búsquedas: sin distinguir mayúsculas ni tildes.</summary>
public static class Texto
{
    public static bool Contiene(string? donde, string texto) =>
        !string.IsNullOrEmpty(donde) &&
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(donde, texto, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
