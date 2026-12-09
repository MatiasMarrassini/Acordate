using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class GoogleCalendarServiceTests
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly RepositorioEnMemoria<EventoExterno> _cache = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly ClienteGoogleFalso _cliente;
    private readonly GoogleCalendarService _svc;

    public GoogleCalendarServiceTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _cliente = new ClienteGoogleFalso(_tiempo);
        _cliente.ListaCalendarios.Add(new CalendarioGoogle("feriados", "Feriados", "#16a765", false));
        _cliente.EventosPorCalendario["principal@x"] = [ClienteGoogleFalso.Evento("principal@x", "a", "Dentista", new(2026, 12, 10, 15, 0, 0))];
        _cliente.EventosPorCalendario["feriados"] = [ClienteGoogleFalso.Evento("feriados", "n", "Navidad", new(2026, 12, 25), new(2026, 12, 26), true)];
        _svc = new GoogleCalendarService(_cliente, _cache, _cfg, _tiempo);
    }

    private IReadOnlyList<EventoExterno> Cache() => _cache.ObtenerTodosAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task Iniciar_SinClientId_SinConfigurar()
    {
        _cliente.Configurado = false;
        await _svc.IniciarAsync();
        Assert.Equal(EstadoGoogle.SinConfigurar, _svc.Estado);
    }

    [Fact]
    public async Task Conectar_EligeElPrincipalYTraeSusEventos()
    {
        await _svc.ConectarAsync();
        Assert.Equal(EstadoGoogle.Conectado, _svc.Estado);
        Assert.Equal(["principal@x"], _cfg.Actual.CalendariosGoogle);
        Assert.True(_cfg.Actual.GoogleConectado);
        Assert.Equal(["Dentista"], Cache().Select(e => e.Titulo));
        Assert.Equal(2, _svc.Calendarios.Count);
    }

    [Fact]
    public async Task Sincronizar_ReemplazaLosDelCalendario()
    {
        await _svc.ConectarAsync();
        _cliente.EventosPorCalendario["principal@x"] = [ClienteGoogleFalso.Evento("principal@x", "b", "Turno", new(2026, 12, 11, 9, 0, 0))];
        await _svc.SincronizarAsync();
        Assert.Equal(["Turno"], Cache().Select(e => e.Titulo));
    }

    [Fact]
    public async Task Destildar_SacaSusEventosDelCache()
    {
        await _svc.ConectarAsync();
        await _svc.ElegirCalendarioAsync("feriados", true);
        Assert.Equal(2, Cache().Count);

        await _svc.ElegirCalendarioAsync("feriados", false);

        Assert.Equal(["Dentista"], Cache().Select(e => e.Titulo));
        Assert.Equal(["principal@x"], _cfg.Actual.CalendariosGoogle);
    }

    [Fact]
    public async Task Desconectar_BorraCacheYConservaElegidos()
    {
        await _svc.ConectarAsync();
        await _svc.DesconectarAsync();
        Assert.Empty(Cache());
        Assert.Equal(EstadoGoogle.Desconectado, _svc.Estado);
        Assert.Equal(["principal@x"], _cfg.Actual.CalendariosGoogle);
        Assert.False(_cfg.Actual.GoogleConectado);
        Assert.True(_cliente.Revocado);
    }

    [Fact]
    public async Task Error500_ConservaCacheYQuedaEnError()
    {
        await _svc.ConectarAsync();
        _cliente.ErrorSiguiente = new ErrorGoogle(500, "x");
        await _svc.SincronizarAsync();
        Assert.Equal(["Dentista"], Cache().Select(e => e.Titulo));
        Assert.Equal((EstadoGoogle.Error, "Google respondió 500"), (_svc.Estado, _svc.MensajeError));
    }

    [Fact]
    public async Task SinRed_MensajeSinConexion()
    {
        await _svc.ConectarAsync();
        _cliente.ErrorSiguiente = new ErrorGoogle(null, "red");
        await _svc.SincronizarAsync();
        Assert.Equal((EstadoGoogle.Error, "Sin conexión con Google"), (_svc.Estado, _svc.MensajeError));
    }

    [Fact]
    public async Task Error401_RenuevaEnSilencioYReintentaUnaVez()
    {
        await _svc.ConectarAsync();
        var silenciososAntes = _cliente.PedidosSilenciosos;
        _cliente.ErrorSiguiente = new ErrorGoogle(401, "vencido");
        await _svc.SincronizarAsync();
        Assert.Equal(1, _cliente.PedidosSilenciosos - silenciososAntes);
        Assert.Equal(EstadoGoogle.Conectado, _svc.Estado);
    }

    [Fact]
    public async Task TokenPorVencer_RenovacionFalla_QuedaReconectarSinVentanas()
    {
        await _svc.ConectarAsync();
        var interactivosAntes = _cliente.PedidosInteractivos;
        _cliente.TokenVenceEn = _tiempo.GetLocalNow().DateTime.AddMinutes(1);
        _cliente.RespuestaToken = false;

        await _svc.SincronizarAsync();

        Assert.Equal(EstadoGoogle.Reconectar, _svc.Estado);
        Assert.Equal(interactivosAntes, _cliente.PedidosInteractivos);
        Assert.Equal(["Dentista"], Cache().Select(e => e.Titulo));
    }

    [Fact]
    public async Task SincronizarSiToca_RespetaElIntervalo()
    {
        await _svc.ConectarAsync();
        var llamadas = _cliente.LlamadasEventos;

        _tiempo.Advance(TimeSpan.FromMinutes(4));
        await _svc.SincronizarSiTocaAsync();
        Assert.Equal(llamadas, _cliente.LlamadasEventos);

        _tiempo.Advance(TimeSpan.FromMinutes(1));
        await _svc.SincronizarSiTocaAsync();
        Assert.Equal(llamadas + 1, _cliente.LlamadasEventos);
    }

    [Fact]
    public void Ventana_DesdeElPrimeroDelMesAnteriorHastaSeisMeses() =>
        Assert.Equal((new DateTime(2025, 12, 1), new DateTime(2026, 7, 15)), GoogleCalendarService.Ventana(new DateOnly(2026, 1, 15)));
}
