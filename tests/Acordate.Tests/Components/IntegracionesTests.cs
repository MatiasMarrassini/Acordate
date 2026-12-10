using Acordate.Components.Configuracion;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Acordate.Tests.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class IntegracionesTests : MudBunitContext
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly ClienteGoogleFalso _cliente;
    private readonly GoogleCalendarService _google;
    private readonly RecordatoriosService _recordatorios;

    public IntegracionesTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _cliente = new ClienteGoogleFalso(_tiempo);
        _cliente.ListaCalendarios.Add(new CalendarioGoogle("feriados", "Feriados en Argentina", "#16a765", false));
        var repo = new RepositorioEnMemoria<Recordatorio>();
        _recordatorios = new RecordatoriosService(repo, _cfg, _tiempo);
        _google = new GoogleCalendarService(_cliente, new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo,
            new CalendarioAcordateSync(_cliente, repo, _recordatorios, _cfg, _tiempo));
        var notificador = new NotificadorFalso();
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(_google);
        Services.AddSingleton<INotificadorNavegador>(notificador);
        Services.AddSingleton(new NotificacionesService(repo, _cfg, new AlmacenEstadoAvisosEnMemoria(), notificador, _tiempo));
        Render<MudPopoverProvider>();
    }

    private static GoogleCalendarService ServicioSinConfigurar(ConfiguracionService cfg, TimeProvider t) =>
        new(new ClienteGoogleFalso(t, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, t);

    private sealed class OtroContexto : MudBunitContext;

    /// <summary>Otro contexto con Google sin Client ID: bUnit no deja registrar servicios después del primer render.</summary>
    private OtroContexto ContextoSinConfigurar()
    {
        var otro = new OtroContexto();
        var notificador = new NotificadorFalso();
        otro.Services.AddSingleton<TimeProvider>(_tiempo);
        otro.Services.AddSingleton(_cfg);
        otro.Services.AddSingleton(ServicioSinConfigurar(_cfg, _tiempo));
        otro.Services.AddSingleton<INotificadorNavegador>(notificador);
        otro.Services.AddSingleton(new NotificacionesService(new RepositorioEnMemoria<Recordatorio>(), _cfg, new AlmacenEstadoAvisosEnMemoria(), notificador, _tiempo));
        otro.Render<MudPopoverProvider>();
        return otro;
    }

    [Fact]
    public async Task Integraciones_SinClientId_ExplicaQueFalta()
    {
        var otro = ContextoSinConfigurar();
        var cut = otro.Render<SeccionIntegraciones>();
        Assert.Contains("Falta el Client ID de Google", cut.Markup);
        Assert.Empty(cut.FindAll("[data-test=conectar-google]"));
        await ((IAsyncLifetime)otro).DisposeAsync();
    }

    [Fact]
    public void Integraciones_Desconectado_ConectarMuestraCalendarios()
    {
        var cut = Render<SeccionIntegraciones>();
        cut.Find("[data-test=conectar-google]").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-test^=calendario-] input").Count));
        Assert.True(cut.Find("[data-test='calendario-principal@x'] input").HasAttribute("checked"));
        Assert.False(cut.Find("[data-test=calendario-feriados] input").HasAttribute("checked"));
    }

    [Fact]
    public void Integraciones_DestildarCalendario_LoSacaDeLaConfig()
    {
        var cut = Render<SeccionIntegraciones>();
        cut.Find("[data-test=conectar-google]").Click();
        cut.WaitForElement("[data-test='calendario-principal@x'] input").Change(false);
        cut.WaitForAssertion(() => Assert.Empty(_cfg.Actual.CalendariosGoogle));
    }

    [Fact]
    public void Integraciones_Reconectar_MuestraAviso()
    {
        _cfg.ActualizarAsync(c => c with { GoogleConectado = true }).GetAwaiter().GetResult();
        _cliente.RespuestaToken = false;
        _google.IniciarAsync().GetAwaiter().GetResult();

        var cut = Render<SeccionIntegraciones>();

        Assert.Contains("La sesión con Google venció.", cut.Markup);
        Assert.NotNull(cut.Find("[data-test=reconectar-google]"));
    }

    [Fact]
    public async Task Notificaciones_SwitchAvisarGoogle_SoloConGoogleConfigurado()
    {
        var con = Render<SeccionNotificaciones>();
        Assert.Single(con.FindAll("input[data-test=avisar-google], [data-test=avisar-google] input"));

        var otro = ContextoSinConfigurar();
        var sin = otro.Render<SeccionNotificaciones>();
        Assert.Empty(sin.FindAll("input[data-test=avisar-google], [data-test=avisar-google] input"));
        await ((IAsyncLifetime)otro).DisposeAsync();
    }

    [Fact]
    public async Task Integraciones_ConPendientes_LoDice()
    {
        await _google.ConectarAsync();
        _tiempo.Advance(TimeSpan.FromMinutes(1));
        await _recordatorios.CrearAsync(RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", _tiempo.GetLocalNow().DateTime));
        _cliente.ErrorEscritura = new ErrorGoogle(null, "sin red");
        await _google.SincronizarAsync();

        var cut = Render<SeccionIntegraciones>();

        Assert.Equal("1 cambio sin mandar todavía.", cut.Find("[data-test=pendientes-google]").TextContent.Trim());
        Assert.Contains("Tus recordatorios marcados «Enviar a Google» van al calendario «Acordate».", cut.Markup);
    }
}
