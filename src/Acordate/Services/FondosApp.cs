using Acordate.Models;

namespace Acordate.Services;

public sealed record FondoApp(string Clave, string Nombre, string Css);

/// <summary>Fondos de la app (tanda D): paleta por modo o una imagen propia.</summary>
public static class FondosApp
{
    public const int MaxLado = 1920;
    public const int MaxBytesDataUrl = 1_572_864;   // 1,5 MB

    public static IReadOnlyList<FondoApp> Claros { get; } =
    [
        new("azul", "Azul", "#4c5fd5"),
        new("violeta", "Violeta", "#7b5bd6"),
        new("verde", "Verde", "#2f9e74"),
        new("naranja", "Naranja", "#d9733b"),
        new("gris", "Gris", "#6b7280"),
        new("noche", "Noche", "#2b2f3a"),
        new("azul-violeta", "Azul y violeta", "linear-gradient(135deg, #4c5fd5, #8a5bd6)"),
        new("verde-azul", "Verde y azul", "linear-gradient(135deg, #2f9e74, #3b7fd9)"),
        new("atardecer", "Atardecer", "linear-gradient(135deg, #e0785a, #b65bd6)"),
    ];

    public static IReadOnlyList<FondoApp> Oscuros { get; } =
    [
        new("azul", "Azul", "#1f2a55"),
        new("violeta", "Violeta", "#2e2350"),
        new("verde", "Verde", "#163d33"),
        new("naranja", "Naranja", "#4a2a18"),
        new("gris", "Gris", "#1d2125"),
        new("noche", "Noche", "#0f1115"),
        new("azul-violeta", "Azul y violeta", "linear-gradient(135deg, #1f2a55, #3a2466)"),
        new("verde-azul", "Verde y azul", "linear-gradient(135deg, #163d33, #1d3557)"),
        new("atardecer", "Atardecer", "linear-gradient(135deg, #4a2418, #3a1f4f)"),
    ];

    /// <summary>La clave que se usa cuando no se eligió ninguna (los fondos de siempre).</summary>
    public const string DefaultClaro = "azul", DefaultOscuro = "gris";

    public static string ClaveElegida(Configuracion c, bool oscuro)
    {
        var (lista, clave, def) = oscuro ? (Oscuros, c.FondoOscuro, DefaultOscuro) : (Claros, c.FondoClaro, DefaultClaro);
        return lista.Any(f => f.Clave == clave) ? clave! : def;
    }

    public static string CssPara(Configuracion c, bool oscuro)
    {
        if (ImagenValida(c.FondoImagen)) return $"url(\"{c.FondoImagen}\") center / cover fixed";
        var lista = oscuro ? Oscuros : Claros;
        var clave = ClaveElegida(c, oscuro);
        return lista.First(f => f.Clave == clave).Css;
    }

    public static string Estilo(Configuracion c, bool oscuro) => $"--ac-fondo-app: {CssPara(c, oscuro)}";

    /// <summary>Data URL de un JPEG ya achicado, o null si pasa de <see cref="MaxBytesDataUrl"/>.</summary>
    public static string? DataUrl(byte[] jpeg)
    {
        var dataUrl = "data:image/jpeg;base64," + Convert.ToBase64String(jpeg);
        return dataUrl.Length >= MaxBytesDataUrl ? null : dataUrl;
    }

    // Solo una imagen embebida en base64: nada que pueda cerrar el url("…") (un backup editado a mano).
    private static bool ImagenValida(string? imagen) =>
        imagen is not null && System.Text.RegularExpressions.Regex.IsMatch(imagen, "^data:image/(jpeg|png|webp|gif);base64,[A-Za-z0-9+/=]+$");
}
