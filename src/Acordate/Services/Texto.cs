using System.Globalization;

namespace Acordate.Services;

/// <summary>Comparaciones de texto para las búsquedas: sin distinguir mayúsculas ni tildes.</summary>
public static class Texto
{
    public static bool Contiene(string? donde, string texto) =>
        !string.IsNullOrEmpty(donde) &&
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(donde, texto, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private static readonly CultureInfo Es = new("es-AR");

    /// <summary>«500 bytes», «1,5 KB», «48 KB», «3 MB»: un decimal solo si hace falta.</summary>
    public static string TamanoLegible(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => $"{(bytes / 1024.0).ToString("0.#", Es)} KB",
        _ => $"{(bytes / (1024.0 * 1024)).ToString("0.#", Es)} MB",
    };
}
