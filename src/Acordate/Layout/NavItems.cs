using Acordate.Models;
using MudBlazor;

namespace Acordate.Layout;

/// <summary>Una pestaña de la barra lateral. Su tecla (1, 2…) es su posición entre las visibles.</summary>
public sealed record NavItem(string Titulo, string Icono, string Ruta, string Clave);

public static class NavItems
{
    public const string RutaConfiguracion = "configuracion";
    public const string ClaveInicio = "inicio";

    public static IReadOnlyList<NavItem> Principales { get; } =
    [
        new("Inicio", Icons.Material.Outlined.Home, "", ClaveInicio),
        new("Calendario", Icons.Material.Outlined.CalendarMonth, "calendario", "calendario"),
        new("Recordatorios", Icons.Material.Outlined.ViewKanban, "recordatorios", "recordatorios"),
        new("Notas", Icons.Material.Outlined.StickyNote2, "notas", "notas"),
        new("Etiquetas", Icons.Material.Outlined.Label, "etiquetas", "etiquetas"),
        new("Hoy", Icons.Material.Outlined.Today, "hoy", "hoy"),
        new("Constancia", Icons.Material.Outlined.Insights, "constancia", "constancia"),
    ];

    /// <summary>Todas en el orden elegido (Inicio siempre primero; las que no están en el orden, al final).</summary>
    public static IReadOnlyList<NavItem> Ordenadas(Configuracion c)
    {
        var orden = c.OrdenPestanas ?? [];
        int Posicion(NavItem n) => n.Clave == ClaveInicio ? -1 : orden.IndexOf(n.Clave) is var i and >= 0 ? i : orden.Count + Principales.IndexOf(n);
        return Principales.OrderBy(Posicion).ToList();
    }

    /// <summary>Las que se muestran, en orden: Configuración → Pestañas.</summary>
    public static IReadOnlyList<NavItem> Visibles(Configuracion c) =>
        Ordenadas(c).Where(n => n.Clave == ClaveInicio || !(c.PestanasOcultas ?? []).Contains(n.Clave)).ToList();

    /// <summary>Las que van siempre en la barra de abajo del celular (Pestañas no las oculta ahí).</summary>
    public static IReadOnlyList<NavItem> EnBarraInferior { get; } =
        new[] { "inicio", "recordatorios", "notas" }.Select(c => Principales.First(n => n.Clave == c)).ToList();

    /// <summary>Las que van en «Más» del celular: las visibles que no están en la barra, en el orden elegido.</summary>
    public static IReadOnlyList<NavItem> EnMas(Configuracion c) =>
        Visibles(c).Where(n => !EnBarraInferior.Contains(n)).ToList();

    private static int IndexOf<T>(this IReadOnlyList<T> lista, T valor)
    {
        for (var i = 0; i < lista.Count; i++) if (Equals(lista[i], valor)) return i;
        return -1;
    }
}
