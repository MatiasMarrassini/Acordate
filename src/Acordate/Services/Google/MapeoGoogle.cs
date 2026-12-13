using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Acordate.Models;

namespace Acordate.Services.Google;

/// <summary>Traduce las respuestas de la API de Google Calendar v3 al modelo de Acordate. Lógica pura.</summary>
public static class MapeoGoogle
{
    public static IReadOnlyList<CalendarioGoogle> Calendarios(JsonElement respuesta) =>
        Items(respuesta)
            .Select(c => new CalendarioGoogle(
                Texto(c, "id") ?? "",
                Texto(c, "summaryOverride") ?? Texto(c, "summary") ?? "",
                Texto(c, "backgroundColor"),
                c.TryGetProperty("primary", out var p) && p.ValueKind == JsonValueKind.True,
                Texto(c, "accessRole") == "owner"))
            .OrderByDescending(c => c.Principal).ThenBy(c => c.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public static IReadOnlyList<EventoExterno> Eventos(JsonElement respuesta, string calendarioId, string? color, TimeZoneInfo zona)
    {
        var eventos = new List<EventoExterno>();
        foreach (var e in Items(respuesta))
        {
            if (Texto(e, "status") == "cancelled") continue;
            if (!e.TryGetProperty("start", out var start) || !e.TryGetProperty("end", out var end)) continue;
            var id = Texto(e, "id") ?? "";

            var todoElDia = Texto(start, "date") is not null;
            var inicio = Momento(start, zona);
            var fin = Momento(end, zona);
            if (inicio is null || fin is null) continue;

            eventos.Add(new EventoExterno
            {
                Id = EventoExterno.IdPara(calendarioId, id),
                GoogleId = id,
                CalendarioId = calendarioId,
                Titulo = string.IsNullOrWhiteSpace(Texto(e, "summary")) ? "(Sin título)" : Texto(e, "summary")!,
                Inicio = inicio.Value,
                Fin = fin.Value,
                TodoElDia = todoElDia,
                Color = color,
                Ubicacion = Texto(e, "location"),
                Enlace = Texto(e, "htmlLink"),
                ActualizadoEn = Texto(e, "updated") is { } u && DateTimeOffset.TryParse(u, CultureInfo.InvariantCulture, DateTimeStyles.None, out var upd)
                    ? TimeZoneInfo.ConvertTime(upd, zona).DateTime
                    : default,
            });
        }
        return eventos;
    }

    public static string? SiguientePagina(JsonElement respuesta) => Texto(respuesta, "nextPageToken");

    // ---- Fase 6b ----

    /// <summary>El cuerpo de un evento del calendario «Acordate»: sin avisos de Google y con el id del recordatorio.</summary>
    public static JsonObject Cuerpo(EventoGoogleDeseado e, string zonaIana)
    {
        JsonObject inicio, fin;
        if (e.Hora is { } hora)
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById(zonaIana);
            var desde = e.Fecha.ToDateTime(hora);
            // Con hora de fin, termina ahí; si no, media hora.
            var hasta = e.HoraFin is { } horaFin && horaFin > hora ? e.Fecha.ToDateTime(horaFin) : desde + MapeoRecordatorio.DuracionConHora;
            inicio = new JsonObject { ["dateTime"] = Rfc3339(desde, zona), ["timeZone"] = zonaIana };
            fin = new JsonObject { ["dateTime"] = Rfc3339(hasta, zona), ["timeZone"] = zonaIana };
        }
        else
        {
            inicio = new JsonObject { ["date"] = e.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
            // El fin de un evento de todo el día es exclusivo: el día después del último.
            fin = new JsonObject { ["date"] = (e.FechaFin ?? e.Fecha).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        }

        var cuerpo = new JsonObject
        {
            ["summary"] = e.Titulo,
            ["description"] = e.Descripcion,
            // Reemplazar un evento cancelado (borrado en Google) lo vuelve a confirmar.
            ["status"] = "confirmed",
            ["start"] = inicio,
            ["end"] = fin,
            ["reminders"] = new JsonObject { ["useDefault"] = false, ["overrides"] = new JsonArray() },
            ["extendedProperties"] = new JsonObject { ["private"] = new JsonObject { ["acordateId"] = e.AcordateId.ToString() } },
        };
        if (e.Rrule is { } rrule) cuerpo["recurrence"] = new JsonArray(rrule);
        return cuerpo;
    }

    /// <summary>
    /// Para crear: lleva el id derivado del recordatorio, así dos dispositivos que lo mandan antes de juntarse
    /// no lo duplican (el segundo recibe 409).
    /// </summary>
    public static JsonObject CuerpoNuevo(EventoGoogleDeseado e, string zonaIana)
    {
        var cuerpo = Cuerpo(e, zonaIana);
        cuerpo["id"] = MapeoRecordatorio.IdEventoGoogle(e.AcordateId);
        return cuerpo;
    }

    /// <summary>Un evento del calendario «Acordate» como vino de Google. Los borrados pueden venir casi vacíos.</summary>
    public static EventoRemoto Remoto(JsonElement e, TimeZoneInfo zona)
    {
        DateOnly? fecha = null;
        TimeOnly? hora = null, horaFin = null;
        DateOnly? fechaFin = null;
        if (e.TryGetProperty("start", out var start) && Momento(start, zona) is { } inicio)
        {
            fecha = DateOnly.FromDateTime(inicio);
            hora = Texto(start, "date") is null ? TimeOnly.FromDateTime(inicio) : null;
            // El fin vale como «Hasta» si es el mismo día y no es la media hora que Acordate pone sola.
            if (hora is not null && e.TryGetProperty("end", out var end) && Texto(end, "dateTime") is not null
                && Momento(end, zona) is { } final && DateOnly.FromDateTime(final) == fecha
                && final > inicio && final - inicio != MapeoRecordatorio.DuracionConHora)
                horaFin = TimeOnly.FromDateTime(final);
            // Todo el día de varios días: el fin es exclusivo.
            if (hora is null && e.TryGetProperty("end", out var endDia) && Texto(endDia, "date") is { } d
                && DateOnly.TryParse(d, CultureInfo.InvariantCulture, out var exclusivo) && exclusivo.AddDays(-1) > fecha)
                fechaFin = exclusivo.AddDays(-1);
        }

        var privado = e.TryGetProperty("extendedProperties", out var ext) && ext.TryGetProperty("private", out var p) ? p : default;
        return new EventoRemoto(
            Texto(e, "id") ?? "",
            Texto(e, "etag") ?? "",
            Texto(e, "status") == "cancelled",
            Texto(e, "summary") ?? "",
            fecha,
            hora,
            e.TryGetProperty("recurrence", out var rec) && rec.ValueKind == JsonValueKind.Array && rec.GetArrayLength() > 0,
            Texto(e, "recurringEventId") is not null,
            Texto(e, "updated") is { } u && DateTimeOffset.TryParse(u, CultureInfo.InvariantCulture, DateTimeStyles.None, out var upd)
                ? TimeZoneInfo.ConvertTime(upd, zona).DateTime
                : default,
            Guid.TryParse(Texto(privado, "acordateId"), out var id) ? id : null,
            horaFin,
            fechaFin);
    }

    public static IEnumerable<JsonElement> ItemsDe(JsonElement respuesta) => Items(respuesta);

    /// <summary>Google pide zonas IANA; en el navegador ya lo son, en Windows (tests) se convierten.</summary>
    public static string ZonaIana(TimeZoneInfo zona) =>
        zona.HasIanaId ? zona.Id : TimeZoneInfo.TryConvertWindowsIdToIanaId(zona.Id, out var iana) ? iana : "UTC";

    public static string Rfc3339(DateTime local, TimeZoneInfo zona) =>
        new DateTimeOffset(local, zona.GetUtcOffset(local)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    /// <summary>"date" es todo el día (00:00 de esa fecha); "dateTime" lleva offset y se pasa a la zona local.</summary>
    private static DateTime? Momento(JsonElement punto, TimeZoneInfo zona)
    {
        if (Texto(punto, "date") is { } d && DateOnly.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
            return fecha.ToDateTime(TimeOnly.MinValue);
        if (Texto(punto, "dateTime") is { } dt && DateTimeOffset.TryParse(dt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var momento))
            return TimeZoneInfo.ConvertTime(momento, zona).DateTime;
        return null;
    }

    private static IEnumerable<JsonElement> Items(JsonElement respuesta) =>
        respuesta.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array ? items.EnumerateArray() : [];

    private static string? Texto(JsonElement e, string propiedad) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
