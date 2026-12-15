using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Services.Sync;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class CuentaGoogleTests
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 14, 13, 0, 0, TimeSpan.Zero));
    private readonly AlmacenSyncEnMemoria _almacen = new();
    private readonly ClienteDriveFalso _drive = new();
    private readonly ClienteGoogleFalso _google;
    private readonly ConfiguracionService _cfg;
    private readonly SincronizacionDrive _sync;
    private readonly GoogleCalendarService _calendar;
    private readonly CuentaGoogle _cuenta;

    public CuentaGoogleTests()
    {
        var borrados = new RegistroBorrados(_almacen, _tiempo);
        _cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria(), _tiempo, borrados);
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        var recordatorios = new RepositorioEnMemoria<Recordatorio>();
        var notas = new RepositorioEnMemoria<Nota>();
        _sync = new SincronizacionDrive(_drive, _almacen, recordatorios, notas, _cfg,
            new RecordatoriosService(recordatorios, _cfg, _tiempo, borrados), new NotasService(notas, _tiempo, borrados), borrados, _tiempo);
        _google = new ClienteGoogleFalso(_tiempo);
        _calendar = new GoogleCalendarService(_google, new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo, sync: _almacen);
        _cuenta = new CuentaGoogle(_sync, _calendar);
    }

    [Fact]
    public async Task EntrarAsync_ConPreferenciaPrendida_ArrancaCalendar()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });

        Assert.Equal(ResultadoEntrar.Listo, await _cuenta.EntrarAsync());

        Assert.Equal(EstadoGoogle.Conectado, _calendar.Estado);
    }

    [Fact]
    public async Task EntrarAsync_Cancelado_NoArrancaCalendar()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        _drive.DaToken = false;

        Assert.Equal(ResultadoEntrar.Cancelado, await _cuenta.EntrarAsync());

        Assert.NotEqual(EstadoGoogle.Conectado, _calendar.Estado);
        Assert.Equal(0, _google.PedidosSilenciosos + _google.PedidosInteractivos);
    }

    [Fact]
    public async Task SalirAsync_FrenaCalendarYDrive()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        await _cuenta.EntrarAsync();

        await _cuenta.SalirAsync();

        Assert.Equal(EstadoGoogle.Desconectado, _calendar.Estado);
        Assert.Equal(EstadoDrive.Desactivada, _sync.Estado);
        Assert.True(_cfg.Actual.UsarCalendarGoogle);
        Assert.True(_drive.Revocado);
    }

    [Fact]
    public async Task ReconectarAsync_TraeCalendarDeVuelta()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        await _cuenta.EntrarAsync();
        _google.RespuestaToken = false;
        await _calendar.IniciarAsync();
        Assert.Equal(EstadoGoogle.Reconectar, _calendar.Estado);
        _google.RespuestaToken = true;

        await _cuenta.ReconectarAsync();

        Assert.Equal(EstadoGoogle.Conectado, _calendar.Estado);
    }

    [Fact]
    public async Task AlRenovarseLaSesion_DriveYCalendarVuelvenSolos()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        await _cuenta.EntrarAsync();
        _drive.DaToken = false;
        _google.RespuestaToken = false;
        await _sync.SincronizarAsync();
        await _calendar.IniciarAsync();
        Assert.Equal(EstadoDrive.Reconectar, _sync.Estado);
        Assert.Equal(EstadoGoogle.Reconectar, _calendar.Estado);
        _drive.DaToken = true;
        _google.RespuestaToken = true;

        await _cuenta.AlRenovarseLaSesionAsync();

        Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado);
        Assert.Equal(EstadoGoogle.Conectado, _calendar.Estado);
    }
}
