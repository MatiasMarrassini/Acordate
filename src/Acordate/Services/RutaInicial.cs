namespace Acordate.Services;

/// <summary>La ruta que manda el 404.html de GitHub Pages (<c>?ruta=</c>) para abrir un link directo de la app.</summary>
public static class RutaInicial
{
    /// <summary>La ruta relativa a abrir dentro de la app, o null si podría llevar a otro sitio.</summary>
    public static string? Limpiar(string? ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return null;
        // El navegador ignora tabulaciones, saltos de línea y espacios iniciales al armar una URL:
        // «\t//otro.com» terminaría en otro sitio. Tampoco se acepta «\» ni subir de carpeta con «..».
        if (ruta.Any(c => c <= ' ' || c == '\\') || ruta.Contains("..")) return null;
        var r = ruta.StartsWith('/') ? ruta[1..] : ruta;
        if (r.Length == 0 || r[0] == '/') return null;
        var fin = r.IndexOfAny(['/', '?', '#']);
        var primera = fin < 0 ? r : r[..fin];
        return primera.Contains(':') ? null : r;
    }
}
