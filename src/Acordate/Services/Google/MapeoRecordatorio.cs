using Acordate.Models;

namespace Acordate.Services.Google;

/// <summary>Del recordatorio al evento que tiene que existir en el calendario «Acordate» (diseño §11.2). Puro.</summary>
public static class MapeoRecordatorio
{
    /// <summary>El diseño no fija la duración: un recordatorio con hora ocupa media hora en Google.</summary>
    public static readonly TimeSpan DuracionConHora = TimeSpan.FromMinutes(30);

    /// <summary>El id del evento en Google: el del recordatorio en hexadecimal (Google acepta a-v y 0-9, de 5 a 1024 caracteres).</summary>
    public static string IdEventoGoogle(Guid id) => id.ToString("N");
    public const string PrefijoFinalizado = "✓ ";

    /// <summary>Null si el recordatorio no tiene que estar en Google. No mira <see cref="Recordatorio.Archivado"/>.</summary>
    public static EventoGoogleDeseado? Deseado(Recordatorio r)
    {
        if (!r.EnviarAGoogle) return null;

        if (r.Tipo == TipoRecordatorio.Rutina && r.Repeticion is not null)
        {
            // Una serie: empieza en la primera ocurrencia real (Google cuenta el inicio como ocurrencia aunque no cumpla la regla).
            if (Recurrencia.ProximaOcurrencia(r, Inicio(r)) is not { } primera) return null;
            return new EventoGoogleDeseado(r.Id, r.Titulo, r.Descripcion, primera, r.Hora, Rrule(r), FinDe(r));
        }

        // Un Importante o General (con repetición o no) es un solo evento en su fecha, que ya es la próxima ocurrencia.
        if (r.Fecha is not { } fecha) return null;
        var titulo = r.Estado == EstadoTablero.Finalizado ? PrefijoFinalizado + r.Titulo : r.Titulo;
        return new EventoGoogleDeseado(r.Id, titulo, r.Descripcion, fecha, r.Hora, null, FinDe(r),
            Recurrencia.UltimoDia(r) is { } ultimo && ultimo > fecha ? ultimo : null);
    }

    private static TimeOnly? FinDe(Recordatorio r) => r.Hora is null ? null : r.HoraFin;

    /// <summary>La regla de una rutina en formato RFC 5545; null si no es rutina.</summary>
    public static string? Rrule(Recordatorio r)
    {
        if (r.Tipo != TipoRecordatorio.Rutina || r.Repeticion is not { } rep) return null;
        var inicio = Inicio(r);
        return rep.Frecuencia switch
        {
            FrecuenciaRepeticion.Diaria => "RRULE:FREQ=DAILY",
            FrecuenciaRepeticion.Semanal => "RRULE:FREQ=WEEKLY;BYDAY="
                + string.Join(",", (rep.Dias is { Count: > 0 } dias ? dias : [inicio.DayOfWeek]).Order().Select(Dia)),
            FrecuenciaRepeticion.Mensual => Mensual(rep.DiaDelMes ?? inicio.Day),
            _ => null,
        };
    }

    public static string SinPrefijo(string titulo) =>
        titulo.StartsWith(PrefijoFinalizado, StringComparison.Ordinal) ? titulo[PrefijoFinalizado.Length..] : titulo;

    private static DateOnly Inicio(Recordatorio r) => r.Fecha ?? DateOnly.FromDateTime(r.CreadoEn);

    // Del 29 en adelante, Acordate cae el último día de los meses cortos: "el último de 28..d" hace lo mismo en Google.
    private static string Mensual(int dia) => dia >= 29
        ? $"RRULE:FREQ=MONTHLY;BYMONTHDAY={string.Join(",", Enumerable.Range(28, dia - 27))};BYSETPOS=-1"
        : $"RRULE:FREQ=MONTHLY;BYMONTHDAY={dia}";

    private static string Dia(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "MO", DayOfWeek.Tuesday => "TU", DayOfWeek.Wednesday => "WE", DayOfWeek.Thursday => "TH",
        DayOfWeek.Friday => "FR", DayOfWeek.Saturday => "SA", _ => "SU",
    };
}
