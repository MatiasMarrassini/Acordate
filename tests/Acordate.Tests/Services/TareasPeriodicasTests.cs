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

    public TareasPeriodicasTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _notificaciones = new NotificacionesService(_repo, _cfg, _almacen, new NotificadorFalso(), _tiempo);
        _tareas = new TareasPeriodicas(new RecordatoriosService(_repo, _cfg, _tiempo), _notificaciones, _tiempo);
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
}
