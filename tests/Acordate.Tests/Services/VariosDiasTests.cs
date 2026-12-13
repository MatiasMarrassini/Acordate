using System.Text.Json;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;

namespace Acordate.Tests.Services;

/// <summary>Tanda E3, punto 19: recordatorios de todo el día que duran varios días.</summary>
public class VariosDiasTests
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private static readonly TimeZoneInfo BuenosAires = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    private static Recordatorio Viaje()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Viaje", Ahora);
        r.Fecha = new DateOnly(2026, 12, 17);
        r.FechaFin = new DateOnly(2026, 12, 20);
        r.Notificar = true;
        return r;
    }

    [Fact]
    public void OcurreEnCadaDiaDelRango()
    {
        var r = Viaje();
        Assert.False(Recurrencia.OcurreEn(r, new DateOnly(2026, 12, 16)));
        Assert.True(Recurrencia.OcurreEn(r, new DateOnly(2026, 12, 17)));
        Assert.True(Recurrencia.OcurreEn(r, new DateOnly(2026, 12, 20)));
        Assert.False(Recurrencia.OcurreEn(r, new DateOnly(2026, 12, 21)));
    }

    [Fact]
    public void ConHora_NoEsDeVariosDias()
    {
        var r = Viaje();
        r.Hora = new TimeOnly(9, 0);
        Assert.False(Recurrencia.OcurreEn(r, new DateOnly(2026, 12, 18)));
    }

    [Fact]
    public void SeVeEnCadaDia_EnElCalendario()
    {
        var dias = AgendaInicio.EventosPorDia([Viaje()], new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 18));
        Assert.Equal([new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 18)], dias.Keys.Order());
    }

    [Fact]
    public void AvisaSoloElPrimerDia()
    {
        var avisos = CalculadorAvisos.Calcular([Viaje()], new DateTime(2026, 12, 16), new DateTime(2026, 12, 21), new Configuracion(), new HashSet<string>());
        Assert.Equal(new DateOnly(2026, 12, 17), Assert.Single(avisos).Ocurrencia);
    }

    [Fact]
    public void Texto_MuestraElRango() =>
        Assert.Equal("17 dic – 20 dic", PresentacionRecordatorio.TextoFecha(new DateOnly(2026, 12, 17), null, new DateOnly(2026, 12, 9), fechaFin: new DateOnly(2026, 12, 20)));

    [Fact]
    public void AGoogle_VaComoTodoElDiaConFinExclusivo()
    {
        var r = Viaje();
        r.EnviarAGoogle = true;
        var deseado = MapeoRecordatorio.Deseado(r)!;
        Assert.Equal(new DateOnly(2026, 12, 20), deseado.FechaFin);

        var cuerpo = MapeoGoogle.Cuerpo(deseado, "America/Argentina/Buenos_Aires");

        Assert.Equal("2026-12-17", cuerpo["start"]!["date"]!.GetValue<string>());
        Assert.Equal("2026-12-21", cuerpo["end"]!["date"]!.GetValue<string>());
    }

    [Fact]
    public void DesdeGoogle_ElFinVuelve()
    {
        var e = MapeoGoogle.Remoto(JsonDocument.Parse("""
            {"id":"ev1","etag":"e2","summary":"Viaje","updated":"2026-12-10T12:00:00Z",
             "start":{"date":"2026-12-17"},"end":{"date":"2026-12-22"}}
            """).RootElement, BuenosAires);
        Assert.Equal(new DateOnly(2026, 12, 21), e.FechaFin);

        var r = Viaje();
        r.GoogleEventId = "ev1";
        r.UltimaSync = Ahora;
        r.ActualizadoEn = Ahora.AddHours(-1);
        ConciliadorGoogle.Aplicar(r, e, Ahora.AddDays(1));

        Assert.Equal(new DateOnly(2026, 12, 21), r.FechaFin);
    }

    [Fact]
    public void DesdeGoogle_UnSoloDia_SinFin()
    {
        var e = MapeoGoogle.Remoto(JsonDocument.Parse("""
            {"id":"ev1","etag":"e2","summary":"X","start":{"date":"2026-12-17"},"end":{"date":"2026-12-18"}}
            """).RootElement, BuenosAires);
        Assert.Null(e.FechaFin);
    }

    [Fact]
    public async Task Reprogramar_CorreElFinConservandoLosDias()
    {
        var cfg = new ConfiguracionService(new Acordate.Storage.AlmacenConfiguracionEnMemoria());
        await cfg.InicializarAsync();
        var repo = new Acordate.Storage.RepositorioEnMemoria<Recordatorio>();
        var svc = new RecordatoriosService(repo, cfg, new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero)));
        var r = Viaje();
        await repo.GuardarAsync(r);

        await svc.ReprogramarAsync(r.Id, new DateOnly(2026, 12, 24), null);

        Assert.Equal(new DateOnly(2026, 12, 27), (await repo.ObtenerAsync(r.Id))!.FechaFin);
    }
}
