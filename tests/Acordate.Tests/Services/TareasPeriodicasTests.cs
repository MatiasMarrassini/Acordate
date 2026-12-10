using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class TareasPeriodicasTests
{
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly AlmacenEstadoAvisosEnMemoria _almacen = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly NotificacionesService _notificaciones;
    private readonly TareasPeriodicas _tareas;
    private readonly RecordatoriosService _recordatorios;

    public TareasPeriodicasTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _notificaciones = new NotificacionesService(_repo, _cfg, _almacen, new NotificadorFalso(), _tiempo);
        _recordatorios = new RecordatoriosService(_repo, _cfg, _tiempo);
        var google = new GoogleCalendarService(new ClienteGoogleFalso(_tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo);
        _tareas = new TareasPeriodicas(_recordatorios, _notificaciones, google, _tiempo);
    }

    [Fact]
    public async Task Tick_ArchivaVencidosYChequeaAvisos()
    {
        var viejo = RecordatorioFactory.Crear(TipoRecordatorio.General, "viejo", new DateTime(2026, 11, 1));
        viejo.Estado = EstadoTablero.Finalizado;
        viejo.FinalizadoEn = new DateTime(2026, 11, 2);
        await _repo.GuardarAsync(viejo);

        await _tareas.TickAsync();

        Assert.True((await _repo.ObtenerAsync(viejo.Id))!.Archivado);
        Assert.Equal(new DateTime(2026, 12, 9, 10, 0, 0), (await _almacen.CargarAsync()).UltimoChequeo);
    }

    [Fact]
    public async Task Tick_AlCambiarElDia_AvisaParaRefrescarLasVistas()
    {
        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 9, 23, 59, 0, TimeSpan.Zero));
        await _tareas.TickAsync();
        var cambios = 0;
        _recordatorios.Cambio += () => cambios++;

        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 9, 23, 59, 50, TimeSpan.Zero));
        await _tareas.TickAsync();
        Assert.Equal(0, cambios);

        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 10, 0, 0, 30, TimeSpan.Zero));
        await _tareas.TickAsync();
        Assert.Equal(1, cambios);
    }

    [Fact]
    public void Iniciar_CorreCadaSesentaSegundos()
    {
        var chequeos = 0;
        _notificaciones.Cambio += () => chequeos++;

        _tareas.Iniciar();
        _tiempo.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(1, chequeos);

        _tiempo.Advance(TimeSpan.FromSeconds(1));
        _tiempo.Advance(TimeSpan.FromSeconds(60));

        Assert.Equal(3, chequeos);
    }

    [Fact]
    public async Task Tick_UnaSyncLentaDeGoogle_NoFrenaElReloj()
    {
        var cliente = new ClienteGoogleFalso(_tiempo);
        var google = new GoogleCalendarService(cliente, new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo);
        await google.ConectarAsync();
        _tiempo.Advance(GoogleCalendarService.Intervalo);
        cliente.Pausa = new TaskCompletionSource();
        var tareas = new TareasPeriodicas(_recordatorios, _notificaciones, google, _tiempo);

        var tick = tareas.TickAsync();

        Assert.True(tick.IsCompleted);
        cliente.Pausa.SetResult();
        await tick;
    }
}
