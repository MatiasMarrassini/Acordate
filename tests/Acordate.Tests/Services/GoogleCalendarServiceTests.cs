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
        Assert.False(_cliente.Revocado);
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

    // ---- Revisión final ----

    [Fact]
    public async Task Desconectar_DuranteUnaSync_NoVuelveAConectar()
    {
        await _svc.ConectarAsync();
        _cliente.Pausa = new TaskCompletionSource();
        var sync = _svc.SincronizarAsync();

        await _svc.DesconectarAsync();
        _cliente.Pausa.SetResult();
        await sync;

        Assert.Equal(EstadoGoogle.Desconectado, _svc.Estado);
        Assert.Empty(Cache());
    }

    [Fact]
    public async Task Iniciar_SinRed_QuedaEnErrorYSeRecuperaSolo()
    {
        await _cfg.ActualizarAsync(c => c with { GoogleConectado = true, CalendariosGoogle = ["principal@x"] });
        _cliente.ErrorToken = new ErrorGoogle(null, "sin red");

        await _svc.IniciarAsync();
        Assert.Equal(EstadoGoogle.Error, _svc.Estado);
        Assert.Equal("Sin conexión con Google", _svc.MensajeError);

        _cliente.ErrorToken = null;
        _tiempo.Advance(GoogleCalendarService.Intervalo);
        await _svc.SincronizarSiTocaAsync();

        Assert.Equal(EstadoGoogle.Conectado, _svc.Estado);
        Assert.Equal(["Dentista"], Cache().Select(e => e.Titulo));
    }

    [Fact]
    public async Task Sincronizar_EscribeElCacheDeUnaSolaVez()
    {
        var cache = new RepositorioContador<EventoExterno>();
        var svc = new GoogleCalendarService(_cliente, cache, _cfg, _tiempo);
        await svc.ConectarAsync();
        await svc.SincronizarAsync();

        Assert.Equal(0, cache.EscriturasSueltas);
        Assert.Equal(["Dentista"], (await cache.ObtenerTodosAsync()).Select(e => e.Titulo));
    }

    // ---- Fase 6b ----

    [Fact]
    public async Task Calendarios_NoMuestraElDeAcordate()
    {
        await _cfg.ActualizarAsync(c => c with { CalendarioAcordateId = "cal-a" });
        _cliente.ListaCalendarios.Add(new CalendarioGoogle("cal-a", "Mi Acordate", null, false, EsPropietario: true));
        _cliente.ListaCalendarios.Add(new CalendarioGoogle("cal-b", "Acordate", null, false, EsPropietario: true));

        await _svc.ConectarAsync();

        Assert.DoesNotContain(_svc.Calendarios, c => c.Id is "cal-a" or "cal-b");
    }

    [Fact]
    public async Task GuardarUnCambio_SincronizaALos3Segundos()
    {
        await _svc.ConectarAsync();
        var antes = _cliente.LlamadasEventos;

        _svc.SolicitarSincronizacion();
        _tiempo.Advance(TimeSpan.FromSeconds(2));
        _svc.SolicitarSincronizacion();
        _tiempo.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(antes, _cliente.LlamadasEventos);

        _tiempo.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(antes + 1, _cliente.LlamadasEventos);
        _tiempo.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(antes + 1, _cliente.LlamadasEventos);
    }

    [Fact]
    public async Task Sincronizar_ErrorAlMandar_QuedaEnErrorYConPendientes()
    {
        var repo = new RepositorioEnMemoria<Recordatorio>();
        var recordatorios = new RecordatoriosService(repo, _cfg, _tiempo);
        var propio = new CalendarioAcordateSync(_cliente, repo, recordatorios, _cfg, _tiempo);
        var svc = new GoogleCalendarService(_cliente, _cache, _cfg, _tiempo, propio);
        await svc.ConectarAsync();

        _tiempo.Advance(TimeSpan.FromMinutes(1));
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", _tiempo.GetLocalNow().DateTime);
        await recordatorios.CrearAsync(r);
        _cliente.ErrorEscritura = new ErrorGoogle(null, "sin red");
        await svc.SincronizarAsync();

        Assert.Equal(EstadoGoogle.Error, svc.Estado);
        Assert.Equal(1, svc.Pendientes);
    }

    [Fact]
    public async Task Pendientes_YaEstanAlAvisarElCambio()
    {
        var repo = new RepositorioEnMemoria<Recordatorio>();
        var recordatorios = new RecordatoriosService(repo, _cfg, _tiempo);
        var svc = new GoogleCalendarService(_cliente, _cache, _cfg, _tiempo, new CalendarioAcordateSync(_cliente, repo, recordatorios, _cfg, _tiempo));
        await svc.ConectarAsync();
        _tiempo.Advance(TimeSpan.FromMinutes(1));
        await recordatorios.CrearAsync(RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", _tiempo.GetLocalNow().DateTime));
        var vistos = new List<int>();
        svc.Cambio += () => vistos.Add(svc.Pendientes);

        _cliente.ErrorEscritura = new ErrorGoogle(null, "sin red");
        await svc.SincronizarAsync();
        Assert.Equal(1, vistos[^1]);

        await svc.SincronizarAsync();
        Assert.Equal(0, vistos[^1]);
    }

    [Fact]
    public async Task Error403_DiceQueFaltaPermiso()
    {
        await _svc.ConectarAsync();
        _cliente.ErrorSiguiente = new ErrorGoogle(403, "Forbidden");
        await _svc.SincronizarAsync();
        Assert.Equal(EstadoGoogle.Error, _svc.Estado);
        Assert.Equal("Google no dio permiso para escribir en tu calendario. Desconectá y volvé a conectar aceptando todos los permisos.", _svc.MensajeError);
    }

    // ---- Tanda E1, punto 5: lo que se guarda mientras se sincroniza no espera 5 minutos ----

    private async Task<(GoogleCalendarService Svc, RecordatoriosService Recordatorios, Recordatorio R)> ConEscrituraLentaAsync()
    {
        var repo = new RepositorioEnMemoria<Recordatorio>();
        var recordatorios = new RecordatoriosService(repo, _cfg, _tiempo);
        var svc = new GoogleCalendarService(_cliente, _cache, _cfg, _tiempo, new CalendarioAcordateSync(_cliente, repo, recordatorios, _cfg, _tiempo));
        await svc.ConectarAsync();
        _tiempo.Advance(TimeSpan.FromMinutes(1));
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", _tiempo.GetLocalNow().DateTime);
        await recordatorios.CrearAsync(r);
        _cliente.PausaEscritura = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return (svc, recordatorios, r);
    }

    [Fact]
    public async Task CambioDuranteLaSincronizacion_SeMandaALos3Segundos()
    {
        var (svc, recordatorios, r) = await ConEscrituraLentaAsync();
        var sync = svc.SincronizarAsync();

        _tiempo.Advance(TimeSpan.FromSeconds(1));
        var editado = (await recordatorios.ObtenerAsync(r.Id))!;
        editado.Titulo = "Banco Nación";
        await recordatorios.GuardarAsync(editado);
        svc.SolicitarSincronizacion();
        _cliente.PausaEscritura!.SetResult();
        await sync;
        _cliente.PausaEscritura = null;
        Assert.Equal(1, svc.Pendientes);

        var antes = _cliente.LlamadasEventos;
        _tiempo.Advance(TimeSpan.FromSeconds(3));
        await Task.Delay(50);
        Assert.Equal(antes + 1, _cliente.LlamadasEventos);
    }

    [Fact]
    public async Task PedidoDuranteLaSincronizacion_SinPendientes_NoVuelveASincronizar()
    {
        var (svc, _, _) = await ConEscrituraLentaAsync();
        var sync = svc.SincronizarAsync();

        svc.SolicitarSincronizacion(); // como el aviso que dispara la propia sincronización al guardar
        _cliente.PausaEscritura!.SetResult();
        await sync;
        Assert.Equal(0, svc.Pendientes);

        var antes = _cliente.LlamadasEventos;
        _tiempo.Advance(TimeSpan.FromSeconds(10));
        await Task.Delay(50);
        Assert.Equal(antes, _cliente.LlamadasEventos);
    }

    // ---- Revisión final de Drive: el permiso de Google es uno solo para Calendar y Drive ----

    [Fact]
    public async Task Desconectar_ConDriveActivo_NoRevocaElPermiso()
    {
        var sync = new AlmacenSyncEnMemoria();
        await sync.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com" });
        var svc = new GoogleCalendarService(_cliente, _cache, _cfg, _tiempo, sync: sync);
        await svc.ConectarAsync();

        await svc.DesconectarAsync();

        Assert.False(_cliente.Revocado);
        Assert.Equal(EstadoGoogle.Desconectado, svc.Estado);
    }
    // ---- Inicio único: la preferencia de Calendar viaja con la cuenta ----

    private async Task<GoogleCalendarService> ConSesion(bool activa)
    {
        var sync = new AlmacenSyncEnMemoria();
        await sync.GuardarAsync(new EstadoSync { Activa = activa, Cuenta = "yo@example.com" });
        return new GoogleCalendarService(_cliente, _cache, _cfg, _tiempo, sync: sync);
    }

    [Fact]
    public async Task IniciarAsync_PreferenciaPrendida_SesionActiva_Arranca()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        var svc = await ConSesion(activa: true);

        await svc.IniciarAsync();

        Assert.Equal(EstadoGoogle.Conectado, svc.Estado);
        Assert.True(_cfg.Actual.GoogleConectado);
        Assert.Equal(0, _cliente.PedidosInteractivos);
    }

    [Fact]
    public async Task IniciarAsync_PreferenciaPrendida_SinSesion_NoArranca()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        var svc = await ConSesion(activa: false);

        await svc.IniciarAsync();

        Assert.Equal(EstadoGoogle.Desconectado, svc.Estado);
        Assert.Equal(0, _cliente.PedidosSilenciosos + _cliente.PedidosInteractivos);
    }

    [Fact]
    public async Task IniciarAsync_PreferenciaPrendida_SinPermiso_FaltaPermiso()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        _cliente.RespuestaToken = false;
        var svc = await ConSesion(activa: true);

        await svc.IniciarAsync();

        Assert.Equal(EstadoGoogle.Reconectar, svc.Estado);
        Assert.True(svc.FaltaPermiso);
    }

    [Fact]
    public async Task IniciarAsync_PreferenciaApagada_NoArranca()
    {
        var svc = await ConSesion(activa: true);

        await svc.IniciarAsync();

        Assert.Equal(EstadoGoogle.Desconectado, svc.Estado);
        Assert.False(svc.FaltaPermiso);
    }

    [Fact]
    public async Task IniciarAsync_Legado_GoogleConectadoConSesion_PrendePreferencia()
    {
        await _cfg.ActualizarAsync(c => c with { GoogleConectado = true });
        var svc = await ConSesion(activa: true);

        await svc.IniciarAsync();

        Assert.True(_cfg.Actual.UsarCalendarGoogle);
        Assert.Equal(EstadoGoogle.Conectado, svc.Estado);
    }

    [Fact]
    public async Task PrenderAsync_GuardaLaPreferencia()
    {
        var svc = await ConSesion(activa: true);

        await svc.PrenderAsync();

        Assert.True(_cfg.Actual.UsarCalendarGoogle);
        Assert.Equal(EstadoGoogle.Conectado, svc.Estado);
        Assert.Equal(1, _cliente.PedidosInteractivos);
    }

    [Fact]
    public async Task PrenderAsync_Cancelado_NoGuardaLaPreferencia()
    {
        _cliente.RespuestaToken = false;
        var svc = await ConSesion(activa: true);

        await svc.PrenderAsync();

        Assert.False(_cfg.Actual.UsarCalendarGoogle);
        Assert.Equal(EstadoGoogle.Desconectado, svc.Estado);
    }

    [Fact]
    public async Task ApagarAsync_GuardaPreferenciaYConservaCalendarioAcordate()
    {
        var svc = await ConSesion(activa: true);
        await svc.PrenderAsync();
        await _cfg.ActualizarAsync(c => c with { CalendarioAcordateId = "acordate@group" });

        await svc.ApagarAsync();

        Assert.False(_cfg.Actual.UsarCalendarGoogle);
        Assert.False(_cfg.Actual.GoogleConectado);
        Assert.Equal("acordate@group", _cfg.Actual.CalendarioAcordateId);
        Assert.False(_cliente.Revocado);
        Assert.Empty(Cache());
    }

    [Fact]
    public async Task DetenerEnDispositivoAsync_NoTocaLaPreferencia()
    {
        var svc = await ConSesion(activa: true);
        await svc.PrenderAsync();

        await svc.DetenerEnDispositivoAsync();

        Assert.True(_cfg.Actual.UsarCalendarGoogle);
        Assert.False(_cfg.Actual.GoogleConectado);
        Assert.Equal(EstadoGoogle.Desconectado, svc.Estado);
        Assert.Empty(Cache());
    }

    [Fact]
    public async Task PreferenciaLlegaPorSync_Arranca()
    {
        var svc = await ConSesion(activa: true);
        await svc.IniciarAsync();
        Assert.Equal(EstadoGoogle.Desconectado, svc.Estado);

        await _cfg.ReemplazarDesdeSyncAsync(c => c with { UsarCalendarGoogle = true });

        for (var i = 0; i < 50 && svc.Estado != EstadoGoogle.Conectado; i++) await Task.Delay(10);
        Assert.Equal(EstadoGoogle.Conectado, svc.Estado);
        Assert.Equal(0, _cliente.PedidosInteractivos);
    }

    [Fact]
    public async Task PreferenciaApagadaPorSync_Frena()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        var svc = await ConSesion(activa: true);
        await svc.IniciarAsync();
        Assert.Equal(EstadoGoogle.Conectado, svc.Estado);

        await _cfg.ReemplazarDesdeSyncAsync(c => c with { UsarCalendarGoogle = false });

        for (var i = 0; i < 50 && svc.Estado != EstadoGoogle.Desconectado; i++) await Task.Delay(10);
        Assert.Equal(EstadoGoogle.Desconectado, svc.Estado);
        Assert.Empty(Cache());
        Assert.False(_cliente.Revocado);
    }

    // ---- Revisión final del inicio único ----

    [Fact]
    public async Task Legado_MigraUnaSolaVez_NoReprendeLoApagadoEnOtroDispositivo()
    {
        var almacenCfg = new AlmacenConfiguracionEnMemoria();
        var cfg1 = new ConfiguracionService(almacenCfg);
        await cfg1.InicializarAsync();
        await cfg1.ActualizarAsync(c => c with { GoogleConectado = true });
        var sync = new AlmacenSyncEnMemoria();
        await sync.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com" });
        await new GoogleCalendarService(_cliente, _cache, cfg1, _tiempo, sync: sync).IniciarAsync();
        Assert.True(cfg1.Actual.UsarCalendarGoogle);

        // Otra vez abierto: mientras estaba cerrado, otro dispositivo apagó Calendar (llega por Drive antes que Calendar arranque).
        var cfg2 = new ConfiguracionService(almacenCfg);
        await cfg2.InicializarAsync();
        await cfg2.ReemplazarDesdeSyncAsync(c => c with { UsarCalendarGoogle = false });
        Assert.True(cfg2.Actual.GoogleConectado);
        var svc2 = new GoogleCalendarService(_cliente, _cache, cfg2, _tiempo, sync: sync);

        await svc2.IniciarAsync();

        Assert.False(cfg2.Actual.UsarCalendarGoogle);
        Assert.Equal(EstadoGoogle.Desconectado, svc2.Estado);
    }

    [Fact]
    public async Task IniciarAsync_DosVecesALaVez_TraeLosCalendarios()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        var svc = await ConSesion(activa: true);
        var pausa = new TaskCompletionSource();
        _cliente.Pausa = pausa;

        var a = svc.IniciarAsync();
        var b = svc.IniciarAsync();
        pausa.SetResult();
        await Task.WhenAll(a, b);

        Assert.Equal(EstadoGoogle.Conectado, svc.Estado);
        Assert.Equal(2, svc.Calendarios.Count);
        Assert.Equal(["Dentista"], Cache().Select(e => e.Titulo));
    }
}

public sealed class RepositorioContador<T> : IRepositorio<T> where T : IEntidad
{
    private readonly RepositorioEnMemoria<T> _interno = new();
    public int EscriturasSueltas { get; private set; }

    public Task<IReadOnlyList<T>> ObtenerTodosAsync() => _interno.ObtenerTodosAsync();
    public Task<T?> ObtenerAsync(Guid id) => _interno.ObtenerAsync(id);
    public Task GuardarAsync(T entidad) { EscriturasSueltas++; return _interno.GuardarAsync(entidad); }
    public Task BorrarAsync(Guid id) { EscriturasSueltas++; return _interno.BorrarAsync(id); }
    public Task ReemplazarTodosAsync(IEnumerable<T> entidades) => _interno.ReemplazarTodosAsync(entidades);
}
