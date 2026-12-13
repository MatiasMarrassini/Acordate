using System.Text.Json;
using Acordate.Models;
using Acordate.Services.Google;

namespace Acordate.Tests.Services;

public class MapeoGoogleTests
{
    private static readonly TimeZoneInfo BuenosAires = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement;

    private static IReadOnlyList<EventoExterno> Eventos(string items) =>
        MapeoGoogle.Eventos(J($$"""{ "items": [ {{items}} ] }"""), "cal1", "#9fe1e7", BuenosAires);

    [Fact]
    public void Eventos_ConHora_ConvierteAHoraLocal()
    {
        var e = Assert.Single(Eventos("""
            { "id": "abc", "status": "confirmed", "summary": "Dentista", "updated": "2026-12-01T10:00:00.000Z",
              "start": { "dateTime": "2026-12-10T15:00:00Z" }, "end": { "dateTime": "2026-12-10T16:00:00Z" } }
            """));
        Assert.Equal(new DateTime(2026, 12, 10, 12, 0, 0), e.Inicio);
        Assert.Equal(new DateTime(2026, 12, 10, 13, 0, 0), e.Fin);
        Assert.False(e.TodoElDia);
        Assert.Equal(new DateTime(2026, 12, 1, 7, 0, 0), e.ActualizadoEn);
    }

    [Fact]
    public void Eventos_TodoElDia_FinExclusivo()
    {
        var e = Assert.Single(Eventos("""
            { "id": "n", "summary": "Navidad", "start": { "date": "2026-12-24" }, "end": { "date": "2026-12-26" } }
            """));
        Assert.True(e.TodoElDia);
        Assert.Equal((new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25)), (e.PrimerDia, e.UltimoDia));
    }

    [Fact]
    public void Eventos_Cancelado_SeDescarta() =>
        Assert.Empty(Eventos("""
            { "id": "x", "status": "cancelled", "summary": "Nada", "start": { "date": "2026-12-24" }, "end": { "date": "2026-12-25" } }
            """));

    [Fact]
    public void Eventos_SinTitulo_UsaSinTitulo() =>
        Assert.Equal("(Sin título)", Assert.Single(Eventos("""
            { "id": "x", "start": { "date": "2026-12-24" }, "end": { "date": "2026-12-25" } }
            """)).Titulo);

    [Fact]
    public void Eventos_UsaColorDelCalendarioYIdDeterminista()
    {
        var e = Assert.Single(Eventos("""
            { "id": "abc", "summary": "x", "htmlLink": "https://calendar.google.com/x", "location": "Consultorio",
              "start": { "date": "2026-12-24" }, "end": { "date": "2026-12-25" } }
            """));
        Assert.Equal("#9fe1e7", e.Color);
        Assert.Equal(EventoExterno.IdPara("cal1", "abc"), e.Id);
        Assert.Equal(("abc", "cal1", "Consultorio", "https://calendar.google.com/x"), (e.GoogleId, e.CalendarioId, e.Ubicacion, e.Enlace));
    }

    [Fact]
    public void Calendarios_PrincipalPrimeroLuegoPorNombre_YSummaryOverride()
    {
        var cals = MapeoGoogle.Calendarios(J("""
            { "items": [
                { "id": "f", "summary": "Feriados en Argentina", "backgroundColor": "#16a765" },
                { "id": "c", "summary": "Club", "summaryOverride": "Cumpleaños", "backgroundColor": "#9fe1e7" },
                { "id": "yo@x", "summary": "yo@x", "backgroundColor": "#4986e7", "primary": true }
            ] }
            """));
        Assert.Equal(["yo@x", "c", "f"], cals.Select(c => c.Id));
        Assert.Equal(new CalendarioGoogle("c", "Cumpleaños", "#9fe1e7", false), cals[1]);
        Assert.True(cals[0].Principal);
    }

    [Fact]
    public void SiguientePagina_DevuelveTokenONull()
    {
        Assert.Equal("t2", MapeoGoogle.SiguientePagina(J("""{ "items": [], "nextPageToken": "t2" }""")));
        Assert.Null(MapeoGoogle.SiguientePagina(J("""{ "items": [] }""")));
    }

    // ---- Fase 6b: escribir ----

    private static readonly Guid IdRecordatorio = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void Cuerpo_ConHora_DateTimeDe30MinutosYSinAvisos()
    {
        var c = MapeoGoogle.Cuerpo(new EventoGoogleDeseado(IdRecordatorio, "Banco", null, new(2026, 12, 10), new(15, 30), null), "America/Argentina/Buenos_Aires");
        Assert.Equal("Banco", (string?)c["summary"]);
        Assert.Equal("2026-12-10T15:30:00-03:00", (string?)c["start"]!["dateTime"]);
        Assert.Equal("2026-12-10T16:00:00-03:00", (string?)c["end"]!["dateTime"]);
        Assert.Equal("America/Argentina/Buenos_Aires", (string?)c["start"]!["timeZone"]);
        Assert.False((bool)c["reminders"]!["useDefault"]!);
        Assert.Empty(c["reminders"]!["overrides"]!.AsArray());
        Assert.Null(c["recurrence"]);
    }

    [Fact]
    public void Cuerpo_TodoElDia_FinExclusivo()
    {
        var c = MapeoGoogle.Cuerpo(new EventoGoogleDeseado(IdRecordatorio, "Banco", null, new(2026, 12, 10), null, null), "America/Argentina/Buenos_Aires");
        Assert.Equal(("2026-12-10", "2026-12-11"), ((string?)c["start"]!["date"], (string?)c["end"]!["date"]));
        Assert.Null(c["start"]!["dateTime"]);
    }

    [Fact]
    public void Cuerpo_Rutina_ConRecurrenceYAcordateId()
    {
        var c = MapeoGoogle.Cuerpo(new EventoGoogleDeseado(IdRecordatorio, "Basura", "Bolsa verde", new(2026, 12, 14), null, "RRULE:FREQ=DAILY"), "America/Argentina/Buenos_Aires");
        Assert.Equal("RRULE:FREQ=DAILY", (string?)c["recurrence"]![0]);
        Assert.Equal(IdRecordatorio.ToString(), (string?)c["extendedProperties"]!["private"]!["acordateId"]);
        Assert.Equal("Bolsa verde", (string?)c["description"]);
    }

    [Fact]
    public void Remoto_LeeEtagCanceladoSerieYAcordateId()
    {
        var e = MapeoGoogle.Remoto(J($$"""
            { "id": "ev1", "etag": "\"e9\"", "status": "cancelled", "summary": "Basura", "recurrence": ["RRULE:FREQ=DAILY"],
              "updated": "2026-12-09T14:00:00.000Z", "start": { "dateTime": "2026-12-10T15:30:00-03:00" }, "end": { "dateTime": "2026-12-10T16:00:00-03:00" },
              "extendedProperties": { "private": { "acordateId": "{{IdRecordatorio}}" } } }
            """), BuenosAires);
        Assert.Equal(("ev1", "\"e9\"", true, true, false), (e.Id, e.Etag, e.Cancelado, e.EsSerie, e.EsOcurrencia));
        Assert.Equal(new DateTime(2026, 12, 9, 11, 0, 0), e.Actualizado);
        Assert.Equal((DateOnly?)new DateOnly(2026, 12, 10), e.Fecha);
        Assert.Equal((TimeOnly?)new TimeOnly(15, 30), e.Hora);
        Assert.Equal(IdRecordatorio, e.AcordateId);
    }

    [Fact]
    public void Cuerpo_ConHoraFin_TerminaAEsaHora()
    {
        var c = MapeoGoogle.Cuerpo(new EventoGoogleDeseado(IdRecordatorio, "Fiesta", null, new(2026, 12, 17), new(18, 0), null, new(20, 0)), "America/Argentina/Buenos_Aires");
        Assert.Equal("2026-12-17T18:00:00-03:00", (string?)c["start"]!["dateTime"]);
        Assert.Equal("2026-12-17T20:00:00-03:00", (string?)c["end"]!["dateTime"]);
    }

    [Fact]
    public void Remoto_ConFin_LeeHoraFin()
    {
        var e = MapeoGoogle.Remoto(J("""
            { "id": "ev1", "etag": "e", "summary": "Fiesta", "updated": "2026-12-09T14:00:00.000Z",
              "start": { "dateTime": "2026-12-17T18:00:00-03:00" }, "end": { "dateTime": "2026-12-17T20:00:00-03:00" } }
            """), BuenosAires);
        Assert.Equal((TimeOnly?)new TimeOnly(20, 0), e.HoraFin);
    }

    [Fact]
    public void Remoto_FinA30Minutos_SinHoraFin()
    {
        var e = MapeoGoogle.Remoto(J("""
            { "id": "ev1", "etag": "e", "summary": "Banco", "updated": "2026-12-09T14:00:00.000Z",
              "start": { "dateTime": "2026-12-17T18:00:00-03:00" }, "end": { "dateTime": "2026-12-17T18:30:00-03:00" } }
            """), BuenosAires);
        Assert.Null(e.HoraFin);
    }

    [Fact]
    public void Remoto_FinOtroDia_SinHoraFin()
    {
        var e = MapeoGoogle.Remoto(J("""
            { "id": "ev1", "etag": "e", "summary": "Viaje", "updated": "2026-12-09T14:00:00.000Z",
              "start": { "dateTime": "2026-12-17T18:00:00-03:00" }, "end": { "dateTime": "2026-12-18T10:00:00-03:00" } }
            """), BuenosAires);
        Assert.Null(e.HoraFin);
    }

    // ---- Sincronización con Drive, tarea 5: el mismo recordatorio no se duplica en Google ----

    [Fact]
    public void IdEventoGoogle_EsElGuidEnHexadecimal()
    {
        var id = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");
        Assert.Equal("0f8fad5bd9cb469fa16570867728950e", MapeoRecordatorio.IdEventoGoogle(id));
    }

    [Fact]
    public void CuerpoNuevo_LlevaElIdDerivado_YQuedaConfirmado()
    {
        var e = new EventoGoogleDeseado(Guid.NewGuid(), "Banco", null, new DateOnly(2026, 12, 10), null, null);

        var cuerpo = MapeoGoogle.CuerpoNuevo(e, "America/Argentina/Buenos_Aires");

        Assert.Equal(MapeoRecordatorio.IdEventoGoogle(e.AcordateId), (string?)cuerpo["id"]);
        Assert.Equal("confirmed", (string?)cuerpo["status"]);
        Assert.Equal("confirmed", (string?)MapeoGoogle.Cuerpo(e, "America/Argentina/Buenos_Aires")["status"]);
    }
}
