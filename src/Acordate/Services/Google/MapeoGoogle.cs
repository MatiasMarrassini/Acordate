using System.Globalization;
using System.Text.Json;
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
                c.TryGetProperty("primary", out var p) && p.ValueKind == JsonValueKind.True))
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
