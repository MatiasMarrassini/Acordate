namespace Acordate.Services;

/// <summary>Una tecla presionada en la página, con lo que hace falta para decidir si es un atajo.</summary>
public sealed record TeclaPresionada(string Tecla, bool Ctrl, bool Alt, bool Meta, bool EnCampo, bool HayDialogo);

public enum AccionAtajo { Nuevo, Buscar, IrPestana, Ayuda }

/// <summary>Atajos de teclado (tanda A, §3). Las teclas tienen que coincidir con las de wwwroot/js/acordate-atajos.js.</summary>
public static class Atajos
{
    public static AccionAtajo? Para(TeclaPresionada t)
    {
        if (t.Ctrl || t.Alt || t.Meta || t.EnCampo || t.HayDialogo) return null;
        return t.Tecla switch
        {
            "n" or "N" => AccionAtajo.Nuevo,
            "/" => AccionAtajo.Buscar,
            "1" or "2" or "3" or "4" or "5" or "6" or "7" or "8" or "9" => AccionAtajo.IrPestana,
            "?" => AccionAtajo.Ayuda,
            _ => null,
        };
    }

    /// <summary>La pestaña visible que corresponde a la tecla (1 = la primera), o null.</summary>
    public static Acordate.Layout.NavItem? Pestana(string tecla, Acordate.Models.Configuracion cfg) =>
        int.TryParse(tecla, out var n) && Acordate.Layout.NavItems.Visibles(cfg) is var v && n >= 1 && n <= v.Count ? v[n - 1] : null;

    /// <summary>Los atajos para la ayuda: los números siguen las pestañas visibles, en su orden.</summary>
    public static IReadOnlyList<(string Tecla, string Descripcion)> Lista(Acordate.Models.Configuracion cfg) =>
    [
        ("N", "Nuevo recordatorio (carga rápida)"),
        ("/", "Búsqueda global"),
        .. Acordate.Layout.NavItems.Visibles(cfg).Select((p, i) => ((i + 1).ToString(), $"Ir a {p.Titulo}")),
        ("?", "Ver los atajos"),
        ("Esc", "Cerrar el diálogo abierto"),
    ];
}
