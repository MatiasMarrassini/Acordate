using MudBlazor;

namespace Acordate.Layout;

public sealed record NavItem(string Titulo, string Icono, string Ruta);

public static class NavItems
{
    public const string RutaConfiguracion = "configuracion";

    public static IReadOnlyList<NavItem> Principales { get; } =
    [
        new("Inicio", Icons.Material.Outlined.Home, ""),
        new("Calendario", Icons.Material.Outlined.CalendarMonth, "calendario"),
        new("Recordatorios", Icons.Material.Outlined.ViewKanban, "recordatorios"),
        new("Notas", Icons.Material.Outlined.StickyNote2, "notas"),
    ];
}
