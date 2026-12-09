using Acordate.Models;

namespace Acordate.Services;

public enum EstadoFecha { SinFecha, Futura, HoyOVencida }

/// <summary>Textos y colores para mostrar un recordatorio.</summary>
public static class PresentacionRecordatorio
{
    private static readonly string[] MesesCortos =
        ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

    public static EstadoFecha EstadoDe(DateOnly? fecha, DateOnly hoy) => fecha switch
    {
        null => EstadoFecha.SinFecha,
        var f when f > hoy => EstadoFecha.Futura,
        _ => EstadoFecha.HoyOVencida,
    };

    public static string TextoFecha(DateOnly? fecha, TimeOnly? hora, DateOnly hoy)
    {
        if (fecha is not { } f) return "";

        var texto = (f.DayNumber - hoy.DayNumber) switch
        {
            0 => "Hoy",
            1 => "Mañana",
            -1 => "Ayer",
            _ when f.Year == hoy.Year => $"{f.Day} {MesesCortos[f.Month - 1]}",
            _ => $"{f.Day} {MesesCortos[f.Month - 1]} {f.Year}",
        };

        return hora is { } h ? $"{texto} · {h:HH\\:mm}" : texto;
    }

    public static string VariableColor(Importancia i) => i switch
    {
        Importancia.Baja => "var(--ac-imp-baja)",
        Importancia.Media => "var(--ac-imp-media)",
        Importancia.Alta => "var(--ac-imp-alta)",
        _ => "var(--ac-imp-urgente)",
    };

    /// <summary>Círculo de color que va adelante del título de una notificación.</summary>
    public static string Marca(Importancia i) => i switch
    {
        Importancia.Baja => "🟢",
        Importancia.Media => "🟡",
        Importancia.Alta => "🟠",
        _ => "🔴",
    };

    public static string TextoImportancia(Importancia i) => i switch
    {
        Importancia.Baja => "Baja",
        Importancia.Media => "Media",
        Importancia.Alta => "Alta",
        _ => "Urgente",
    };
}
