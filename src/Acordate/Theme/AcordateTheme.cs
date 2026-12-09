using MudBlazor;

namespace Acordate.Theme;

/// <summary>Tema de MudBlazor con los colores de la maqueta (docs/maqueta-inicio.html).</summary>
public static class AcordateTheme
{
    public static MudTheme Tema { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0c66e4",
            Secondary = "#4c5fd5",
            Background = "#f1f2f4",
            Surface = "#ffffff",
            TextPrimary = "#172b4d",
            TextSecondary = "#626f86",
            Divider = "#dcdfe4",
            LinesDefault = "#dcdfe4",
            Error = "#e2483d",
            Warning = "#f5a623",
            Success = "#4bce97",
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#85b8ff",
            Secondary = "#9f8fef",
            Background = "#161a1d",
            Surface = "#22272b",
            TextPrimary = "#b6c2cf",
            TextSecondary = "#8c9bab",
            Divider = "#2c333a",
            LinesDefault = "#2c333a",
            Error = "#e2483d",
            Warning = "#f5a623",
            Success = "#4bce97",
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "8px" },
    };
}
