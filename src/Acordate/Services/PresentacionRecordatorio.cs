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

    /// <summary>Resumen de la sección «Cuándo» del diálogo.</summary>
    public static string ResumenCuando(DateOnly? fecha, TimeOnly? hora, DateOnly hoy, TimeOnly? horaFin = null, bool rutina = false) =>
        fecha is not null ? TextoFecha(fecha, hora, hoy, horaFin)
        : hora is { } h ? (horaFin is { } fin ? $"De {h:HH\\:mm} a {fin:HH\\:mm}" : $"A las {h:HH\\:mm}")
        : rutina ? "Sin hora"
        : "Sin fecha";

    /// <summary>«18:00» o «18:00 – 20:00». Sin hora, vacío.</summary>
    public static string TextoHoras(TimeOnly? hora, TimeOnly? horaFin, string separador = " – ") =>
        hora is not { } h ? ""
        : horaFin is { } fin ? $"{h:HH\\:mm}{separador}{fin:HH\\:mm}"
        : $"{h:HH\\:mm}";

    public static string TextoRepeticion(Repeticion? r, DateOnly? fecha = null) => r?.Frecuencia switch
    {
        null => "No se repite",
        FrecuenciaRepeticion.Diaria => "Todos los días",
        FrecuenciaRepeticion.Semanal when r.Dias is { Count: > 0 } dias =>
            "Los " + string.Join(", ", dias.OrderBy(d => ((int)d + 6) % 7).Select(NombreDia)),
        FrecuenciaRepeticion.Semanal => "Todas las semanas",
        // Sin un día elegido se repite el día de la fecha: el resumen lo dice.
        _ => (r.DiaDelMes ?? fecha?.Day) is { } d ? $"Todos los meses, el {d}" : "Todos los meses",
    };

    private static string NombreDia(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "lunes", DayOfWeek.Tuesday => "martes", DayOfWeek.Wednesday => "miércoles",
        DayOfWeek.Thursday => "jueves", DayOfWeek.Friday => "viernes", DayOfWeek.Saturday => "sábados", _ => "domingos",
    };

    public static string TextoAviso(AvisoAnticipado a) => a switch
    {
        AvisoAnticipado.EnElMomento => "En el momento",
        AvisoAnticipado.Minutos5 => "5 min antes",
        AvisoAnticipado.Minutos15 => "15 min antes",
        AvisoAnticipado.Hora1 => "1 hora antes",
        _ => "1 día antes",
    };

    /// <summary>Si de verdad va a Google: pidió enviarse y tiene fecha, o es una rutina (que siempre se manda).</summary>
    public static bool SeMandaAGoogle(Recordatorio r) => r.EnviarAGoogle && (r.Fecha is not null || r.Tipo == TipoRecordatorio.Rutina);

    public static string ResumenAvisos(bool notificar, AvisoAnticipado aviso, bool google) =>
        (notificar ? TextoAviso(aviso) : "Sin aviso") + (google ? " · Google" : "");

    public static string TextoFecha(DateOnly? fecha, TimeOnly? hora, DateOnly hoy, TimeOnly? horaFin = null)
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

        return hora is not null ? $"{texto} · {TextoHoras(hora, horaFin)}" : texto;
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

    /// <summary>«1/3» (hechos/total), o null sin ítems.</summary>
    public static string? ResumenChecklist(IReadOnlyList<ItemChecklist> items) =>
        items.Count == 0 ? null : $"{items.Count(i => i.Hecho)}/{items.Count}";
}
