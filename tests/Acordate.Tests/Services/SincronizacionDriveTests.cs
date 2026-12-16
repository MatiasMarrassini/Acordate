using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Sync;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

/// <summary>Sincronización con Drive, tarea 4: el servicio que baja, junta, aplica y sube.</summary>
public class SincronizacionDriveTests
{
    private static readonly DateTime T1 = new(2026, 12, 13, 8, 0, 0);
    private static readonly DateTime Ahora = new(2026, 12, 13, 10, 0, 0);

    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly AlmacenSyncEnMemoria _almacen = new();
    private readonly ClienteDriveFalso _drive = new();
    private readonly RegistroBorrados _borrados;
    private readonly ConfiguracionService _cfg;
    private readonly RecordatoriosService _svcR;
    private readonly NotasService _svcN;
    private readonly SincronizacionDrive _sync;

    public SincronizacionDriveTests()
    {
        _borrados = new RegistroBorrados(_almacen, _tiempo);
        _cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria(), _tiempo, _borrados);
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svcR = new RecordatoriosService(_recordatorios, _cfg, _tiempo, _borrados);
        _svcN = new NotasService(_notas, _tiempo, _borrados);
        _sync = new SincronizacionDrive(_drive, _almacen, _recordatorios, _notas, _cfg, _svcR, _svcN, _borrados, _tiempo);
    }

    private static Recordatorio R(string titulo, DateTime? modificado = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, titulo, T1);
        r.ModificadoEn = modificado ?? T1;
        return r;
    }

    private static Nota N(string titulo) => new() { Id = Guid.NewGuid(), Titulo = titulo, CreadoEn = T1, ActualizadoEn = T1, ModificadoEn = T1 };

    private static string Archivo(IEnumerable<Recordatorio>? r = null, IEnumerable<Nota>? n = null, IEnumerable<Borrado>? b = null, int version = ArchivoSync.VersionActual) =>
        SincronizacionDrive.Serializar(new ArchivoSync(version, [.. r ?? []], [.. n ?? []], new Configuracion(), [.. b ?? []]));

    private ArchivoSync EnDrive() => SincronizacionDrive.Leer(_drive.Json!)!;

    private async Task Activa()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com" });
        await _sync.IniciarAsync();
    }

    [Fact]
    public async Task SinCuenta_NoLlamaADrive()
    {
        await _sync.IniciarAsync();
        await _sync.SincronizarAsync();

        Assert.Equal(0, _drive.Bajadas);
        Assert.Equal(EstadoDrive.Desactivada, _sync.Estado);
    }

    [Fact]
    public async Task SinClientId_EstadoSinConfigurar()
    {
        _drive.Configurado = false;
        await _sync.IniciarAsync();
        Assert.Equal(EstadoDrive.SinConfigurar, _sync.Estado);
    }

    [Fact]
    public async Task Entrar_DriveVacio_SubeLoLocal()
    {
        var r = R("Banco");
        await _recordatorios.GuardarAsync(r);
        await _sync.IniciarAsync();

        Assert.Equal(ResultadoEntrar.Listo, await _sync.EntrarAsync());

        Assert.Equal(r.Id, Assert.Single(EnDrive().Recordatorios).Id);
        Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado);
        var e = await _almacen.LeerAsync();
        Assert.True(e.Activa);
        Assert.Equal("yo@example.com", e.Cuenta);
    }

    [Fact]
    public async Task Entrar_DriveConDatos_YLocalConDatos_PideConfirmar()
    {
        await _recordatorios.GuardarAsync(R("Banco"));
        _drive.PonerArchivo(Archivo(n: [N("Compras")]));
        await _sync.IniciarAsync();

        Assert.Equal(ResultadoEntrar.HayDatosParaJuntar, await _sync.EntrarAsync());
        Assert.Equal(0, _drive.Subidas);

        await _sync.ConfirmarEntrarAsync(sumarLocal: true);

        Assert.Single(await _recordatorios.ObtenerTodosAsync());
        Assert.Single(await _notas.ObtenerTodosAsync());
        Assert.Single(EnDrive().Recordatorios);
    }

    [Fact]
    public async Task Entrar_OtraCuenta_NoTocaNada_YEmpezarConLoDeDrive()
    {
        await _almacen.GuardarAsync(new EstadoSync { Cuenta = "otro@example.com" });
        await _recordatorios.GuardarAsync(R("Banco"));
        _drive.PonerArchivo(Archivo(n: [N("Compras")]));
        await _sync.IniciarAsync();

        Assert.Equal(ResultadoEntrar.OtraCuenta, await _sync.EntrarAsync());
        Assert.Single(await _recordatorios.ObtenerTodosAsync());

        await _sync.ConfirmarEntrarAsync(sumarLocal: false);

        Assert.Empty(await _recordatorios.ObtenerTodosAsync());
        Assert.Equal("Compras", Assert.Single(await _notas.ObtenerTodosAsync()).Titulo);
        Assert.Equal("yo@example.com", (await _almacen.LeerAsync()).Cuenta);
    }

    [Fact]
    public async Task Ronda_JuntaYSubeElResultado()
    {
        await _recordatorios.GuardarAsync(R("Local"));
        _drive.PonerArchivo(Archivo(r: [R("Remoto")]));
        await Activa();

        Assert.Equal(2, (await _recordatorios.ObtenerTodosAsync()).Count);
        Assert.Equal(2, EnDrive().Recordatorios.Count);
        Assert.Equal(Ahora, _sync.UltimaSync);
    }

    [Fact]
    public async Task Conflicto412_VuelveAJuntarYSube()
    {
        _drive.PonerArchivo(Archivo());
        await Activa();
        await _recordatorios.GuardarAsync(R("Local"));
        _drive.DespuesDeBajar = () =>
        {
            _drive.PonerArchivo(Archivo(n: [N("Del otro dispositivo")]));
            return Task.CompletedTask;
        };

        await _sync.SincronizarAsync();

        Assert.Single(EnDrive().Recordatorios);
        Assert.Single(EnDrive().Notas);
        Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado);
    }

    [Fact]
    public async Task FallaAlSubir_LoLocalQuedaJuntado_YReintenta()
    {
        await _recordatorios.GuardarAsync(R("Local"));
        _drive.PonerArchivo(Archivo(n: [N("Remota")]));
        _drive.FallarProximaSubida(null);

        await Activa();

        Assert.Equal(EstadoDrive.SinConexion, _sync.Estado);
        Assert.Single(await _notas.ObtenerTodosAsync());

        await _sync.SincronizarAsync();

        Assert.Single(EnDrive().Recordatorios);
        Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado);
    }

    [Fact]
    public async Task SinRed_EstadoSinConexion()
    {
        _drive.FallaBajada = 0;
        await Activa();
        Assert.Equal(EstadoDrive.SinConexion, _sync.Estado);
    }

    [Fact]
    public async Task Token401_EstadoReconectar()
    {
        _drive.FallaBajada = 401;
        await Activa();
        Assert.Equal(EstadoDrive.Reconectar, _sync.Estado);
    }

    [Fact]
    public async Task SinTokenSilencioso_EstadoReconectar()
    {
        _drive.DaToken = false;
        await Activa();
        Assert.Equal(EstadoDrive.Reconectar, _sync.Estado);
        Assert.Equal(0, _drive.Bajadas);
    }

    [Fact]
    public async Task VersionMasNueva_NoSube_EstadoVersionNueva()
    {
        _drive.PonerArchivo(Archivo(version: ArchivoSync.VersionActual + 1));
        await Activa();
        Assert.Equal(EstadoDrive.VersionNueva, _sync.Estado);
        Assert.Equal(0, _drive.Subidas);
    }

    [Fact]
    public async Task ArchivoDanado_NoSube_EstadoError()
    {
        _drive.PonerArchivo("esto no es json");
        await Activa();
        Assert.Equal(EstadoDrive.Error, _sync.Estado);
        Assert.True(_sync.ArchivoDanado);
        Assert.Equal(0, _drive.Subidas);
    }

    [Fact]
    public async Task ReemplazarRemotoConLocal_SubeLoLocal()
    {
        await _recordatorios.GuardarAsync(R("Local"));
        _drive.PonerArchivo("esto no es json");
        await Activa();

        await _sync.ReemplazarRemotoConLocalAsync();

        Assert.False(_sync.ArchivoDanado);
        Assert.Single(EnDrive().Recordatorios);
        Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado);
    }

    [Fact]
    public async Task BorradoQueLlega_AnotaEventoGoogleABorrar()
    {
        var r = R("Banco");
        r.GoogleEventId = "e1";
        await _recordatorios.GuardarAsync(r);
        _drive.PonerArchivo(Archivo(b: [new Borrado(TipoBorrado.Recordatorio, r.Id, Ahora.AddMinutes(-5))]));

        await Activa();

        Assert.Empty(await _recordatorios.ObtenerTodosAsync());
        Assert.Contains("e1", _cfg.Actual.EventosGoogleABorrar);
    }

    [Fact]
    public async Task ImportarBackup_ReemplazaDrive_SinJuntar()
    {
        _drive.PonerArchivo(Archivo(n: [N("Vieja en Drive")]));
        await Activa();
        var backup = new BackupService(_recordatorios, _notas, _cfg, _tiempo, _almacen);
        var exportado = await new BackupService(new RepositorioEnMemoria<Recordatorio>(), new RepositorioEnMemoria<Nota>(), _cfg, _tiempo).ExportarAsync();

        Assert.True((await backup.ImportarAsync(exportado)).Exito);
        await _sync.SincronizarAsync();

        Assert.Empty(EnDrive().Notas);
    }

    [Fact]
    public async Task CambioLocal_SincronizaALos3Segundos()
    {
        _drive.PonerArchivo(Archivo());
        await Activa();
        var subidas = _drive.Subidas;

        await _svcR.GuardarAsync(R("Nuevo"));
        _tiempo.Advance(TimeSpan.FromSeconds(2));
        await Task.Yield();
        Assert.Equal(subidas, _drive.Subidas);

        _tiempo.Advance(TimeSpan.FromSeconds(1));
        await EsperarAsync(() => _drive.Subidas == subidas + 1);
    }

    [Fact]
    public async Task DosCambiosSeguidos_UnaSolaRonda()
    {
        _drive.PonerArchivo(Archivo());
        await Activa();
        var subidas = _drive.Subidas;

        await _svcR.GuardarAsync(R("Uno"));
        _tiempo.Advance(TimeSpan.FromSeconds(1));
        await _svcN.GuardarAsync(N("Dos"));
        _tiempo.Advance(TimeSpan.FromSeconds(3));
        await EsperarAsync(() => _drive.Subidas > subidas);
        await Task.Delay(50);

        Assert.Equal(subidas + 1, _drive.Subidas);
        Assert.Single(EnDrive().Recordatorios);
        Assert.Single(EnDrive().Notas);
    }

    [Fact]
    public async Task CambioDuranteLaRonda_NoSePierde()
    {
        var r = R("Original");
        await _recordatorios.GuardarAsync(r);
        _drive.PonerArchivo(Archivo(r: [R("Otro")]));
        _drive.DespuesDeBajar = async () =>
        {
            var editado = (await _recordatorios.ObtenerAsync(r.Id))!;
            editado.Titulo = "Editado mientras sincronizaba";
            editado.ModificadoEn = Ahora;
            await _recordatorios.GuardarAsync(editado);
        };

        await Activa();

        Assert.Equal("Editado mientras sincronizaba", (await _recordatorios.ObtenerAsync(r.Id))!.Titulo);
        await _sync.SincronizarAsync();
        Assert.Contains(EnDrive().Recordatorios, x => x.Titulo == "Editado mientras sincronizaba");
    }

    [Fact]
    public async Task Salir_NoBorraDatosLocales()
    {
        await _recordatorios.GuardarAsync(R("Banco"));
        await Activa();

        await _sync.SalirAsync();

        Assert.False((await _almacen.LeerAsync()).Activa);
        Assert.Single(await _recordatorios.ObtenerTodosAsync());
        Assert.True(_drive.Revocado);
        Assert.Equal(EstadoDrive.Desactivada, _sync.Estado);
    }

    private static async Task EsperarAsync(Func<bool> condicion)
    {
        for (var i = 0; i < 100 && !condicion(); i++) await Task.Delay(10);
        Assert.True(condicion());
    }

    // ---- Revisión final ----

    [Fact]
    public async Task BorradoDuranteLaRonda_NoVuelve()
    {
        var r = R("Banco");
        await _recordatorios.GuardarAsync(r);
        _drive.PonerArchivo(Archivo());
        await Activa();
        _drive.DespuesDeBajar = () => _svcR.BorrarDefinitivoAsync(r.Id);

        await _sync.SincronizarAsync();
        await _sync.SincronizarAsync();

        Assert.Empty(await _recordatorios.ObtenerTodosAsync());
        Assert.Empty(EnDrive().Recordatorios);
        Assert.Contains(EnDrive().Borrados, b => b.Id == r.Id);
    }

    [Fact]
    public async Task ImportarBackup_ConBorradosViejos_LoImportadoQueda()
    {
        var r = R("Recuperado", default);
        _drive.PonerArchivo(Archivo(b: [new Borrado(TipoBorrado.Recordatorio, r.Id, Ahora.AddDays(-1))]));
        await _almacen.GuardarAsync(new EstadoSync { Borrados = [new Borrado(TipoBorrado.Recordatorio, r.Id, Ahora.AddDays(-1))] });
        await Activa();
        var origen = new RepositorioEnMemoria<Recordatorio>();
        await origen.GuardarAsync(r);
        var exportado = await new BackupService(origen, new RepositorioEnMemoria<Nota>(), _cfg, _tiempo).ExportarAsync();

        Assert.True((await new BackupService(_recordatorios, _notas, _cfg, _tiempo, _almacen).ImportarAsync(exportado)).Exito);
        await _sync.SincronizarAsync();
        await _sync.SincronizarAsync();

        Assert.Single(await _recordatorios.ObtenerTodosAsync());
        Assert.Single(EnDrive().Recordatorios);
    }

    [Fact]
    public async Task Entrar_DispositivoVacio_BajaLaConfiguracionDeDrive()
    {
        var remota = new Configuracion { Tema = Tema.Oscuro, ModificadoEn = T1 };
        _drive.PonerArchivo(SincronizacionDrive.Serializar(new ArchivoSync(ArchivoSync.VersionActual, [R("Remoto")], [], remota, [])));
        await _cfg.ActualizarAsync(c => c with { Tema = Tema.Claro });
        await _sync.IniciarAsync();

        Assert.Equal(ResultadoEntrar.Listo, await _sync.EntrarAsync());

        Assert.Equal(Tema.Oscuro, _cfg.Actual.Tema);
        Assert.Equal(Tema.Oscuro, EnDrive().Configuracion.Tema);
        Assert.Single(await _recordatorios.ObtenerTodosAsync());
    }

    [Fact]
    public async Task Salir_ConCalendarConectado_RevocaIgual()
    {
        // La sesión de Google es una sola: salir es salir de todo.
        await _cfg.ActualizarAsync(c => c with { GoogleConectado = true });
        await Activa();

        await _sync.SalirAsync();

        Assert.True(_drive.Revocado);
    }

    [Fact]
    public async Task BorrarArchivoRemoto_SinToken_Avisa()
    {
        _drive.PonerArchivo(Archivo());
        await Activa();
        _drive.DaToken = false;

        await Assert.ThrowsAsync<ErrorDrive>(() => _sync.BorrarArchivoRemotoAsync());
        Assert.NotNull(_drive.Json);
    }

    [Fact]
    public async Task Salir_DuranteLaRonda_NoSube()
    {
        _drive.PonerArchivo(Archivo());
        await Activa();
        await _recordatorios.GuardarAsync(R("Nuevo"));
        var subidas = _drive.Subidas;
        _drive.DespuesDeBajar = () => _sync.SalirAsync();

        await _sync.SincronizarAsync();

        Assert.Equal(subidas, _drive.Subidas);
    }

    [Fact]
    public async Task BorrarArchivoRemoto_DuranteLaRonda_NoLoVuelveACrear()
    {
        _drive.PonerArchivo(Archivo());
        await Activa();
        await _recordatorios.GuardarAsync(R("Nuevo"));
        var borrar = Task.CompletedTask;
        _drive.DespuesDeBajar = () => { borrar = _sync.BorrarArchivoRemotoAsync(); return Task.CompletedTask; };

        await _sync.SincronizarAsync();
        await borrar;

        Assert.Null(_drive.Json);
    }

    [Fact]
    public async Task OlvidarDispositivo_YVolverAEntrar_NoBorraNadaEnDrive()
    {
        var etiqueta = new Etiqueta(Guid.NewGuid(), "Facultad", "azul", T1);
        var remota = new Configuracion { Tema = Tema.Oscuro, Etiquetas = [etiqueta], ModificadoEn = T1 };
        _drive.PonerArchivo(SincronizacionDrive.Serializar(new ArchivoSync(ArchivoSync.VersionActual, [R("Remoto")], [], remota, [])));
        await Activa();
        Assert.Single(_cfg.Actual.Etiquetas);

        // «Borrar todos los datos» → «Solo este dispositivo».
        await _sync.SalirAsync();
        await _sync.OlvidarDispositivoAsync();
        await _recordatorios.ReemplazarTodosAsync([]);
        await _notas.ReemplazarTodosAsync([]);
        await _cfg.RestablecerAsync();
        _tiempo.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(ResultadoEntrar.Listo, await _sync.EntrarAsync());

        Assert.Single(EnDrive().Configuracion.Etiquetas);
        Assert.Equal(Tema.Oscuro, EnDrive().Configuracion.Tema);
        Assert.Single(_cfg.Actual.Etiquetas);
        Assert.Single(EnDrive().Recordatorios);
    }

    [Fact]
    public async Task Marcas_SonEnUtc()
    {
        _tiempo.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("m3", TimeSpan.FromHours(-3), "m3", "m3"));
        var r = R("Banco");
        await _svcR.GuardarAsync(r);
        var n = N("Compras");
        await _svcN.GuardarAsync(n);
        await _svcR.BorrarDefinitivoAsync(r.Id);
        await _cfg.ActualizarAsync(c => c with { Tema = Tema.Oscuro });

        var utc = _tiempo.GetUtcNow().UtcDateTime;
        Assert.Equal(utc, (await _notas.ObtenerAsync(n.Id))!.ModificadoEn);
        Assert.Equal(utc, Assert.Single((await _almacen.LeerAsync()).Borrados).En);
        Assert.Equal(utc, _cfg.Actual.ModificadoEn);
    }

    // ---- Revisión final del inicio único ----

    [Fact]
    public async Task Entrar_SinPermisoDeDrive_LoDice()
    {
        await _sync.IniciarAsync();
        _drive.ErrorToken = new ErrorDrive(403, "sin permiso de Drive");

        Assert.Equal(ResultadoEntrar.SinPermisoDrive, await _sync.EntrarAsync());
        Assert.Equal(EstadoDrive.Desactivada, _sync.Estado);
    }

    [Fact]
    public async Task Reconectar_ConOtraCuenta_NoSincronizaYAvisa()
    {
        await Activa();
        _drive.Cuenta = "otro@example.com";
        var subidasAntes = _drive.Json;

        await _sync.ReconectarAsync();

        Assert.Equal(EstadoDrive.Reconectar, _sync.Estado);
        Assert.Contains("otra cuenta", _sync.MensajeError);
        Assert.Equal(subidasAntes, _drive.Json);
        Assert.True(_drive.Revocado);
    }

    [Fact]
    public async Task Entrar_GuardaElNombreDeLaCuenta()
    {
        await _sync.IniciarAsync();
        _drive.Nombre = "Matías Marrassini";

        await _sync.EntrarAsync();

        Assert.Equal("Matías Marrassini", _sync.NombreCuenta);
    }

    // ---- Constancia: peso del archivo y versión 1 ----

    [Fact]
    public async Task Sincronizar_GuardaElPesoDelArchivo()
    {
        await _recordatorios.GuardarAsync(R("Banco"));
        Assert.Null(_sync.BytesArchivo);

        await Activa();

        Assert.Equal(System.Text.Encoding.UTF8.GetByteCount(_drive.Json!), _sync.BytesArchivo);
    }

    [Fact]
    public async Task Sincronizar_ArchivoVersion1_SeLeeYJunta()
    {
        await _recordatorios.GuardarAsync(R("Local"));
        _drive.PonerArchivo(Archivo(r: [R("Remoto")], version: 1));

        await Activa();

        Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado);
        Assert.Equal(["Local", "Remoto"], EnDrive().Recordatorios.Select(r => r.Titulo).Order());
        Assert.Equal(ArchivoSync.VersionActual, EnDrive().Version);
    }
}
