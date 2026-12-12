using MudBlazor;

namespace Acordate.Layout;

public sealed record NavItem(string Titulo, string Icono, string Ruta, string Tecla);

public static class NavItems
{
    public const string RutaConfiguracion = "configuracion";

    public static IReadOnlyList<NavItem> Principales { get; } =
    [
        new("Inicio", Icons.Material.Outlined.Home, "", "1"),
        new("Calendario", Icons.Material.Outlined.CalendarMonth, "calendario", "2"),
        new("Recordatorios", Icons.Material.Outlined.ViewKanban, "recordatorios", "3"),
        new("Notas", Icons.Material.Outlined.StickyNote2, "notas", "4"),
        new("Etiquetas", Icons.Material.Outlined.Label, "etiquetas", "5"),
    ];
}
