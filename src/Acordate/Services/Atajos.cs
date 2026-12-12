namespace Acordate.Services;

/// <summary>Una tecla presionada en la página, con lo que hace falta para decidir si es un atajo.</summary>
public sealed record TeclaPresionada(string Tecla, bool Ctrl, bool Alt, bool Meta, bool EnCampo, bool HayDialogo);

public enum AccionAtajo { Nuevo, Buscar, IrInicio, IrCalendario, IrRecordatorios, IrNotas, IrEtiquetas, Ayuda }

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
            "1" => AccionAtajo.IrInicio,
            "2" => AccionAtajo.IrCalendario,
            "3" => AccionAtajo.IrRecordatorios,
            "4" => AccionAtajo.IrNotas,
            "5" => AccionAtajo.IrEtiquetas,
            "?" => AccionAtajo.Ayuda,
            _ => null,
        };
    }

    public static IReadOnlyList<(string Tecla, string Descripcion)> Lista { get; } =
    [
        ("N", "Nuevo recordatorio (carga rápida)"),
        ("/", "Búsqueda global"),
        ("1", "Ir a Inicio"),
        ("2", "Ir a Calendario"),
        ("3", "Ir a Recordatorios"),
        ("4", "Ir a Notas"),
        ("5", "Ir a Etiquetas"),
        ("?", "Ver los atajos"),
        ("Esc", "Cerrar el diálogo abierto"),
    ];
}
