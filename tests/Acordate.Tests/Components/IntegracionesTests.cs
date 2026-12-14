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
    public async Task Notificaciones_SwitchAvisarGoogle_SoloConGoogleConfigurado()
    {
        var con = Render<SeccionNotificaciones>();
        Assert.Single(con.FindAll("input[data-test=avisar-google], [data-test=avisar-google] input"));

        var otro = ContextoSinConfigurar();
        var sin = otro.Render<SeccionNotificaciones>();
        Assert.Empty(sin.FindAll("input[data-test=avisar-google], [data-test=avisar-google] input"));
        await ((IAsyncLifetime)otro).DisposeAsync();
    }

}
