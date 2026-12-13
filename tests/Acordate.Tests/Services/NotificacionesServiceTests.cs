using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

/// <summary>Notificador de navegador falso: registra lo que se mostró.</summary>
public sealed class NotificadorFalso : INotificadorNavegador
{
    public PermisoNotificaciones Permiso { get; set; } = PermisoNotificaciones.Concedido;
    public PermisoNotificaciones PermisoTrasPedir { get; set; } = PermisoNotificaciones.Concedido;
    public int PedidosDePermiso { get; private set; }
    public List<(string Titulo, string Cuerpo, string Tag, string Destino)> Mostradas { get; } = [];
    /// <summary>Los tags de las notificaciones que se mostraron con los botones para posponer (tanda E3).</summary>
    public List<string> Posponibles { get; } = [];
    public Dictionary<string, string> DatosPosponer { get; } = [];

    public Task<PermisoNotificaciones> PermisoAsync() => Task.FromResult(Permiso);

    public Task<PermisoNotificaciones> PedirPermisoAsync()
    {
        PedidosDePermiso++;
        Permiso = PermisoTrasPedir;
        return Task.FromResult(Permiso);
    }

    public Task MostrarAsync(string titulo, string cuerpo, string tag, string destino) => MostrarAsync(titulo, cuerpo, tag, destino, null);

    public Task MostrarAsync(string titulo, string cuerpo, string tag, string destino, string? datosPosponer)
    {
        Mostradas.Add((titulo, cuerpo, tag, destino));
        if (datosPosponer is not null) { Posponibles.Add(tag); DatosPosponer[tag] = datosPosponer; }
        return Task.CompletedTask;
    }
}

public class NotificacionesServiceTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 9);

    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly AlmacenEstadoAvisosEnMemoria _almacen = new();
    private readonly NotificadorFalso _notificador = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));

    public NotificacionesServiceTests() => _cfg.InicializarAsync().GetAwaiter().GetResult();

    private NotificacionesService Nuevo() => new(_repo, _cfg, _almacen, _notificador, _tiempo);

    private void IrA(int hora, int minuto, int segundo = 0) =>
        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 9, hora, minuto, segundo, TimeSpan.Zero));

    private async Task<Recordatorio> Importante(string titulo, int hora, int minuto)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, titulo, new DateTime(2026, 12, 1));
        r.Fecha = Hoy;
        r.Hora = new TimeOnly(hora, minuto);
        await _repo.GuardarAsync(r);
        return r;
    }

    [Fact]
    public async Task PrimerChequeo_NoAvisaNadaHistorico()
    {
        await Importante("Viejo", 7, 0);
        var svc = Nuevo();

        await svc.ChequearAsync();

        Assert.Empty(_notificador.Mostradas);
        Assert.Empty(svc.EnPantalla);
        Assert.NotNull((await _almacen.CargarAsync()).UltimoChequeo);
    }

    [Fact]
    public async Task AvisoAlDia_MandaUnaNotificacionConTituloYTag()
    {
        IrA(10, 29);
        var svc = Nuevo();
        await svc.ChequearAsync();
        var r = await Importante("Comida perro", 10, 30);

        IrA(10, 30, 30);
        await svc.ChequearAsync();

        var n = Assert.Single(_notificador.Mostradas);
        Assert.Equal("🟠 Acordate: Comida perro", n.Titulo);
        Assert.Equal("Hoy · 10:30", n.Cuerpo);
        Assert.Equal($"{r.Id}:2026-12-09", n.Tag);
        Assert.Equal($"recordatorios?abrir={r.Id}", n.Destino);
    }

    [Fact]
    public async Task AppCerradaHoras_MandaUnSoloResumenConLosAtrasados()
    {
        var svc = Nuevo();
        await svc.ChequearAsync();   // 08:00
        await Importante("Comida perro", 9, 0);
        await Importante("Llamar al banco", 10, 0);
        await Importante("Turno médico", 11, 0);

        IrA(15, 0);
        await svc.ChequearAsync();

        var n = Assert.Single(_notificador.Mostradas);
        Assert.Equal("resumen", n.Tag);
        Assert.Equal("Acordate: te perdiste 3 avisos", n.Titulo);
        Assert.Equal("Comida perro, Llamar al banco, Turno médico", n.Cuerpo);
        Assert.Equal("recordatorios", n.Destino);
        Assert.Equal(3, svc.EnPantalla.Count);
    }

    [Fact]
    public async Task TrasRecargar_NoRepiteLosYaAvisados()
    {
        await Nuevo().ChequearAsync();   // 08:00
        await Importante("Comida perro", 9, 0);
        IrA(15, 0);
        await Nuevo().ChequearAsync();
        Assert.Single(_notificador.Mostradas);

        IrA(15, 1);
        await Nuevo().ChequearAsync();

        Assert.Single(_notificador.Mostradas);
    }

    [Fact]
    public async Task PermisoDenegado_NoLlamaAlNavegadorPeroMuestraEnPantalla()
    {
        _notificador.Permiso = PermisoNotificaciones.Denegado;
        IrA(10, 29);
        var svc = Nuevo();
        await svc.ChequearAsync();
        await Importante("Comida perro", 10, 30);

        IrA(10, 31);
        await svc.ChequearAsync();

        Assert.Empty(_notificador.Mostradas);
        Assert.Equal("Comida perro", Assert.Single(svc.EnPantalla).Titulo);
    }

    [Fact]
    public async Task Resumen_ConMasDeTres_DiceYKMas()
    {
        var svc = Nuevo();
        await svc.ChequearAsync();   // 08:00
        foreach (var (t, h) in new[] { ("a", 9), ("b", 10), ("c", 11), ("d", 12), ("e", 13) })
            await Importante(t, h, 0);

        IrA(15, 0);
        await svc.ChequearAsync();

        var n = Assert.Single(_notificador.Mostradas);
        Assert.Equal("Acordate: te perdiste 5 avisos", n.Titulo);
        Assert.Equal("a, b, c y 2 más", n.Cuerpo);
    }

    [Fact]
    public async Task Descartar_SacaDeEnPantalla()
    {
        var svc = Nuevo();
        await svc.ChequearAsync();
        await Importante("a", 9, 0);
        await Importante("b", 10, 0);
        IrA(15, 0);
        await svc.ChequearAsync();

        svc.Descartar(svc.EnPantalla[0].Clave);
        Assert.Equal("b", Assert.Single(svc.EnPantalla).Titulo);

        svc.DescartarTodos();
        Assert.Empty(svc.EnPantalla);
    }

    [Fact]
    public void Marca_PorImportancia()
    {
        Assert.Equal("🟢", PresentacionRecordatorio.Marca(Importancia.Baja));
        Assert.Equal("🟡", PresentacionRecordatorio.Marca(Importancia.Media));
        Assert.Equal("🟠", PresentacionRecordatorio.Marca(Importancia.Alta));
        Assert.Equal("🔴", PresentacionRecordatorio.Marca(Importancia.Urgente));
    }

    // ---- Eventos de Google ----

    private async Task<NotificacionesService> ConEventoDeGoogleAsync()
    {
        var cache = new RepositorioEnMemoria<EventoExterno>();
        await cache.GuardarAsync(ClienteGoogleFalso.Evento("principal@x", "d", "Dentista", new DateTime(2026, 12, 9, 15, 0, 0)));
        await _cfg.ActualizarAsync(c => c with { CalendariosGoogle = ["principal@x"] });
        var google = new GoogleCalendarService(new ClienteGoogleFalso(_tiempo), cache, _cfg, _tiempo);
        return new NotificacionesService(_repo, _cfg, _almacen, _notificador, _tiempo, google);
    }

    [Fact]
    public async Task Chequear_EventoGoogle_SinOpcion_NoAvisa()
    {
        IrA(14, 45);
        var svc = await ConEventoDeGoogleAsync();
        await svc.ChequearAsync();

        IrA(14, 51);
        await svc.ChequearAsync();

        Assert.Empty(_notificador.Mostradas);
    }

    [Fact]
    public async Task Chequear_EventoGoogle_ConOpcion_AvisaConTituloYSinAbrir()
    {
        await _cfg.ActualizarAsync(c => c with { AvisarEventosGoogle = true });
        IrA(14, 45);
        var svc = await ConEventoDeGoogleAsync();
        await svc.ChequearAsync();

        IrA(14, 51);
        await svc.ChequearAsync();

        var n = Assert.Single(_notificador.Mostradas);
        Assert.Equal("📅 Acordate: Dentista", n.Titulo);
        Assert.Equal("calendario?dia=2026-12-09", n.Destino); // tanda E1, punto 4: abre el Calendario en ese día
    }

    // ---- Posponer desde la notificación de Windows (tanda E3, punto 18) ----

    [Fact]
    public async Task CadaAviso_SeMuestraConLosBotonesDePosponer_ElResumenNo()
    {
        var r = await Importante("Banco", 8, 30);
        var svc = Nuevo();
        IrA(8, 0);
        await svc.ChequearAsync();
        IrA(8, 31);
        await svc.ChequearAsync();

        Assert.Equal([svc.EnPantalla[0].Clave], _notificador.Posponibles);
    }

    [Fact]
    public async Task DesdeLaNotificacion_PosponerUnaHora()
    {
        var (svc, _) = await AvisoMostradoAsync();

        await svc.PosponerDesdeNotificacionAsync(svc.EnPantalla[0].Clave, 60);

        Assert.Empty(svc.EnPantalla);
        IrA(9, 30);
        await svc.ChequearAsync();
        Assert.Empty(_notificador.Mostradas);
        IrA(9, 32);
        await svc.ChequearAsync();
        Assert.Single(_notificador.Mostradas);
    }

    [Fact]
    public async Task DesdeLaNotificacion_DespuesDeRecargar_IgualPospone()
    {
        var (svc, _) = await AvisoMostradoAsync();
        var datos = _notificador.DatosPosponer.Single().Value;
        var clave = svc.EnPantalla[0].Clave;
        // Recargar la app: el panel arranca vacío.
        var otro = Nuevo();

        await otro.PosponerDesdeNotificacionAsync(clave, 10, datos);

        IrA(8, 42);
        await otro.ChequearAsync();
        Assert.Single(_notificador.Mostradas);
    }

    [Fact]
    public async Task DesdeLaNotificacion_MinutosRaros_NoHaceNada()
    {
        var (svc, _) = await AvisoMostradoAsync();

        await svc.PosponerDesdeNotificacionAsync(svc.EnPantalla[0].Clave, 7);

        Assert.Single(svc.EnPantalla);
    }

    // ---- Posponer (tanda A) ----

    /// <summary>Un aviso del Banco a las 8:30 ya mostrado; devuelve el servicio y el recordatorio.</summary>
    private async Task<(NotificacionesService Svc, Recordatorio R)> AvisoMostradoAsync()
    {
        var r = await Importante("Banco", 8, 30);
        var svc = Nuevo();
        IrA(8, 0);
        await svc.ChequearAsync();
        IrA(8, 31);
        await svc.ChequearAsync();
        Assert.Single(svc.EnPantalla);
        _notificador.Mostradas.Clear();
        return (svc, r);
    }

    [Fact]
    public async Task Posponer10Minutos_VuelveAAvisar()
    {
        var (svc, _) = await AvisoMostradoAsync();

        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);
        Assert.Empty(svc.EnPantalla);

        IrA(8, 40);
        await svc.ChequearAsync();
        Assert.Empty(_notificador.Mostradas);

        IrA(8, 41);
        await svc.ChequearAsync();
        Assert.Contains("Banco", Assert.Single(_notificador.Mostradas).Titulo);
        Assert.Single(svc.EnPantalla);
    }

    [Fact]
    public async Task OlvidarPospuestos_BorraLosPospuestosYLoQueHayEnPantalla()
    {
        var (svc, _) = await AvisoMostradoAsync();
        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);

        await svc.OlvidarPospuestosAsync();

        Assert.Empty((await _almacen.CargarAsync()).Pospuestos);
        Assert.Empty(svc.EnPantalla);
        IrA(8, 41);
        await svc.ChequearAsync();
        Assert.Empty(_notificador.Mostradas);
    }

    [Fact]
    public async Task PosponerManana_UsaLaHoraDeTodoElDia()
    {
        var (svc, _) = await AvisoMostradoAsync();
        IrA(20, 0);

        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Manana);

        Assert.Equal(new DateTime(2026, 12, 10, 9, 0, 0), Assert.Single((await _almacen.CargarAsync()).Pospuestos).Momento);
    }

    [Fact]
    public async Task Posponer_NoCambiaElRecordatorio()
    {
        var (svc, r) = await AvisoMostradoAsync();

        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Hora1);

        var guardado = await _repo.ObtenerAsync(r.Id);
        Assert.Equal(((DateOnly?)Hoy, (TimeOnly?)new TimeOnly(8, 30)), (guardado!.Fecha, guardado.Hora));
    }

    [Fact]
    public async Task Pospuesto_SobreviveARecargar()
    {
        var (svc, _) = await AvisoMostradoAsync();
        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);

        var otro = Nuevo();
        IrA(8, 42);
        await otro.ChequearAsync();

        Assert.Contains("Banco", Assert.Single(_notificador.Mostradas).Titulo);
    }

    [Fact]
    public async Task Pospuesto_RecordatorioFinalizado_NoAvisa()
    {
        var (svc, r) = await AvisoMostradoAsync();
        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);
        r.Estado = EstadoTablero.Finalizado;
        await _repo.GuardarAsync(r);

        IrA(8, 45);
        await svc.ChequearAsync();

        Assert.Empty(_notificador.Mostradas);
        Assert.Empty((await _almacen.CargarAsync()).Pospuestos);
    }

    [Fact]
    public async Task Pospuesto_RecordatorioBorrado_NoAvisa()
    {
        var (svc, r) = await AvisoMostradoAsync();
        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);
        await _repo.BorrarAsync(r.Id);

        IrA(8, 45);
        await svc.ChequearAsync();

        Assert.Empty(_notificador.Mostradas);
    }

    [Fact]
    public async Task Pospuesto_VencidoConLaAppCerrada_VaAlResumen()
    {
        var (svc, _) = await AvisoMostradoAsync();
        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);

        IrA(11, 31);
        await svc.ChequearAsync();

        Assert.Equal("Acordate: te perdiste 1 aviso", Assert.Single(_notificador.Mostradas).Titulo);
    }

    [Fact]
    public async Task PosponerDosVeces_AvisaDosVeces()
    {
        var (svc, _) = await AvisoMostradoAsync();
        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);
        IrA(8, 41);
        await svc.ChequearAsync();

        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Minutos10);
        IrA(8, 52);
        await svc.ChequearAsync();

        Assert.Equal(2, _notificador.Mostradas.Count);
        Assert.Single(svc.EnPantalla);
    }

    [Fact]
    public async Task PosponerEventoDeGoogle_VuelveAAvisar()
    {
        await _cfg.ActualizarAsync(c => c with { AvisarEventosGoogle = true });
        IrA(14, 45);
        var svc = await ConEventoDeGoogleAsync();
        await svc.ChequearAsync();
        IrA(14, 51);
        await svc.ChequearAsync();
        _notificador.Mostradas.Clear();

        await svc.PosponerAsync(svc.EnPantalla[0].Clave, Posponer.Hora1);
        IrA(15, 52);
        await svc.ChequearAsync();

        Assert.Equal("📅 Acordate: Dentista", Assert.Single(_notificador.Mostradas).Titulo);
    }

    [Fact]
    public async Task Posponer_ClaveDesconocida_NoHaceNada()
    {
        var (svc, _) = await AvisoMostradoAsync();
        await svc.PosponerAsync("no-existe", Posponer.Minutos10);
        Assert.Single(svc.EnPantalla);
        Assert.Empty((await _almacen.CargarAsync()).Pospuestos);
    }

    [Fact]
    public async Task Pospuesto_RutinaHechaEseDia_NoAvisa()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Pastilla", new DateTime(2026, 12, 1));
        r.Hora = new TimeOnly(8, 30);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        await _repo.GuardarAsync(r);
        var svc = Nuevo();
        IrA(8, 0);
        await svc.ChequearAsync();
        IrA(8, 31);
        await svc.ChequearAsync();
        _notificador.Mostradas.Clear();

        await svc.PosponerAsync(Assert.Single(svc.EnPantalla).Clave, Posponer.Minutos10);
        r.DiasCompletados.Add(Hoy);
        await _repo.GuardarAsync(r);
        IrA(8, 42);
        await svc.ChequearAsync();

        Assert.Empty(_notificador.Mostradas);
    }

    [Fact]
    public async Task Posponer_DuranteUnChequeo_NoSePierde()
    {
        var almacen = new AlmacenEstadoAvisosQueCopia();
        var notificador = new NotificadorQueFrena();
        var svc = new NotificacionesService(_repo, _cfg, almacen, notificador, _tiempo);
        await Importante("Banco", 8, 30);
        await Importante("Luz", 8, 40);
        IrA(8, 0);
        await svc.ChequearAsync();
        IrA(8, 31);
        await svc.ChequearAsync();
        var banco = Assert.Single(svc.EnPantalla).Clave;

        notificador.Frenar();
        IrA(8, 41);
        var chequeo = svc.ChequearAsync();          // queda frenado mostrando «Luz»
        await notificador.Frenado;
        var posponer = svc.PosponerAsync(banco, Posponer.Minutos10);
        notificador.Soltar();
        await Task.WhenAll(chequeo, posponer);

        Assert.Single((await almacen.CargarAsync()).Pospuestos);
    }
}

/// <summary>Como IndexedDB: cada carga devuelve una copia nueva, así se ven las escrituras que se pisan.</summary>
public sealed class AlmacenEstadoAvisosQueCopia : IAlmacenEstadoAvisos
{
    private string? _json;

    public Task<EstadoAvisos> CargarAsync() =>
        Task.FromResult(_json is null ? new EstadoAvisos() : System.Text.Json.JsonSerializer.Deserialize<EstadoAvisos>(_json)!);

    public Task GuardarAsync(EstadoAvisos estado)
    {
        _json = System.Text.Json.JsonSerializer.Serialize(estado);
        return Task.CompletedTask;
    }
}

/// <summary>Notificador que se puede frenar en el próximo MostrarAsync.</summary>
public sealed class NotificadorQueFrena : INotificadorNavegador
{
    private TaskCompletionSource? _frenado;
    private TaskCompletionSource? _soltar;

    public Task Frenado => _frenado!.Task;

    public void Frenar()
    {
        _frenado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _soltar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void Soltar() => _soltar!.TrySetResult();

    public Task<PermisoNotificaciones> PermisoAsync() => Task.FromResult(PermisoNotificaciones.Concedido);

    public Task<PermisoNotificaciones> PedirPermisoAsync() => Task.FromResult(PermisoNotificaciones.Concedido);

    public async Task MostrarAsync(string titulo, string cuerpo, string tag, string destino)
    {
        if (_soltar is { } soltar)
        {
            _frenado!.TrySetResult();
            await soltar.Task;
        }
    }
}
