using Acordate.Models;

namespace Acordate.Services;

public enum VistaCalendario { Mes, Semana }

/// <summary>Lógica de la pestaña Calendario (diseño §9): rango, navegación, títulos y franjas horarias de la semana.</summary>
public static class AgendaCalendario
{
    /// <summary>Hora a partir de la cual la semana tiene una fila por hora; antes va todo junto en "00–06".</summary>
    public const int PrimeraHora = 7;

    private static readonly string[] Meses =
        ["Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
         "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"];

    private static readonly string[] MesesCortos =
        ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

    public static RangoCalendario Rango(VistaCalendario vista, DateOnly ancla, DayOfWeek primerDia)
    {
        if (vista == VistaCalendario.Mes) return AgendaInicio.Rango(VistaInicio.Mes, ancla, primerDia);
        var desde = AgendaInicio.Rango(VistaInicio.DosSemanas, ancla, primerDia).Desde;
        return new RangoCalendario(desde, desde.AddDays(6), 0);
    }

    /// <summary>En Mes devuelve el día 1 (así el 31 de enero + 1 es febrero y no marzo).</summary>
    public static DateOnly Mover(VistaCalendario vista, DateOnly ancla, int pasos) =>
        vista == VistaCalendario.Mes
            ? new DateOnly(ancla.Year, ancla.Month, 1).AddMonths(pasos)
            : ancla.AddDays(7 * pasos);

    public static string Titulo(VistaCalendario vista, DateOnly ancla, DayOfWeek primerDia)
    {
        if (vista == VistaCalendario.Mes) return $"{Meses[ancla.Month - 1]} {ancla.Year}";

        var r = Rango(vista, ancla, primerDia);
        return TituloDias(r.Desde, r.Hasta);
    }

    /// <summary>«9 – 11 dic 2026», «28 dic – 3 ene» con años, etc.</summary>
    public static string TituloDias(DateOnly d, DateOnly h)
    {
        if (d.Year != h.Year) return $"{d.Day} {MesesCortos[d.Month - 1]} {d.Year} – {h.Day} {MesesCortos[h.Month - 1]} {h.Year}";
        if (d.Month != h.Month) return $"{d.Day} {MesesCortos[d.Month - 1]} – {h.Day} {MesesCortos[h.Month - 1]} {h.Year}";
        return $"{d.Day} – {h.Day} {MesesCortos[h.Month - 1]} {h.Year}";
    }

    /// <summary>Fila de la semana: null = todo el día, 0 = madrugada (00–06), si no la hora (7…23).</summary>
    public static int? Franja(TimeOnly? hora) => hora switch
    {
        null => null,
        { Hour: < PrimeraHora } => 0,
        { } h => h.Hour,
    };

    /// <summary>Hora que queda al soltar un evento en una franja: conserva los minutos.</summary>
    public static TimeOnly? HoraAlSoltar(TimeOnly? original, int? franja) => franja switch
    {
        null => null,
        0 when original is { Hour: < PrimeraHora } o => o,
        0 => new TimeOnly(PrimeraHora - 1, original?.Minute ?? 0),
        { } h => new TimeOnly(h, original?.Minute ?? 0),
    };
}
