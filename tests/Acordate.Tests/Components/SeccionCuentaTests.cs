using Acordate.Components.Configuracion;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Services.Sync;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Components;

/// <summary>Sincronización con Drive, tarea 6: Configuración → Cuenta y sincronización.</summary>
public class SeccionCuentaTests : MudBunitContext
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero));
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly AlmacenSyncEnMemoria _almacen = new();
    private readonly ClienteDriveFalso _drive = new();
    private readonly ConfiguracionService _cfg;
    private readonly SincronizacionDrive _sync;
    private readonly ClienteGoogleFalso _cliente;
    private readonly GoogleCalendarService _google;

    public SeccionCuentaTests()
    {
        var borrados = new RegistroBorrados(_almacen, _tiempo);
        _cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria(), _tiempo, borrados);
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        var svcR = new RecordatoriosService(_recordatorios, _cfg, _tiempo, borrados);
        var svcN = new NotasService(_notas, _tiempo, borrados);
        _sync = new SincronizacionDrive(_drive, _almacen, _recordatorios, _notas, _cfg, svcR, svcN, borrados, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(_sync);
        Services.AddSingleton(new BackupService(_recordatorios, _notas, _cfg, _tiempo, _almacen));
        _cliente = new ClienteGoogleFalso(_tiempo);
        _cliente.ListaCalendarios.Add(new CalendarioGoogle("feriados", "Feriados en Argentina", "#16a765", false));
        _google = new GoogleCalendarService(_cliente, new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo, sync: _almacen);
        Services.AddSingleton(_google);
        Services.AddSingleton(new CuentaGoogle(_sync, _google));
    }

    private async Task Activa()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com" });
        await _sync.IniciarAsync();
    }

    private static string Archivo(Nota n) =>
        SincronizacionDrive.Serializar(new ArchivoSync(ArchivoSync.VersionActual, [], [n], new Configuracion(), []));

    private static Nota N(string titulo) => new() { Id = Guid.NewGuid(), Titulo = titulo, ModificadoEn = new DateTime(2026, 12, 13) };

    [Fact]
    public async Task SinClientId_MuestraQueNoEstaDisponible()
    {
        _drive.Configurado = false;
        await _sync.IniciarAsync();

        var cut = Render<SeccionCuenta>();

        Assert.NotNull(cut.Find("[data-test=sin-client-id]"));
        Assert.Empty(cut.FindAll("[data-test=entrar-google]"));
    }

    [Fact]
    public async Task SinCuenta_MuestraEntrar()
    {
        await _sync.IniciarAsync();
        var cut = Render<SeccionCuenta>();

        cut.Find("[data-test=entrar-google]").Click();

        cut.WaitForAssertion(() => Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado));
        cut.WaitForAssertion(() => Assert.Contains("yo@example.com", cut.Markup));
    }

    [Fact]
    public async Task ConCuenta_MuestraCuentaUltimaSyncYAcciones()
    {
        await Activa();
        var cut = Render<SeccionCuenta>();

        Assert.Contains("yo@example.com", cut.Markup);
        Assert.Contains("Hoy", cut.Find("[data-test=ultima-sync-drive]").TextContent);
        var subidas = _drive.Subidas;
        cut.Find("[data-test=sincronizar-ahora]").Click();
        cut.WaitForAssertion(() => Assert.Equal(subidas + 1, _drive.Subidas));

        cut.Find("[data-test=salir-cuenta]").Click();
        cut.WaitForAssertion(() => Assert.Equal(EstadoDrive.Desactivada, _sync.Estado));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-test=entrar-google]")));
    }

    [Fact]
    public async Task HayDatosParaJuntar_MuestraAvisoYConfirma()
    {
        await _notas.GuardarAsync(N("Local"));
        _drive.PonerArchivo(Archivo(N("Remota")));
        await _sync.IniciarAsync();
        var cut = Render<SeccionCuenta>();

        cut.Find("[data-test=entrar-google]").Click();
        cut.WaitForAssertion(() => Assert.Contains("Vamos a juntar lo que tenés en este dispositivo con lo de tu Drive", cut.Markup));
        cut.Find("[data-test=confirmar-juntar]").Click();

        cut.WaitForAssertion(() => Assert.Equal(EstadoDrive.Sincronizada, _sync.Estado));
        Assert.Equal(2, (await _notas.ObtenerTodosAsync()).Count);
    }

    [Fact]
    public async Task OtraCuenta_MuestraLasDosOpciones()
    {
        await _almacen.GuardarAsync(new EstadoSync { Cuenta = "otro@example.com" });
        await _notas.GuardarAsync(N("Local"));
        _drive.PonerArchivo(Archivo(N("Remota")));
        await _sync.IniciarAsync();
        var cut = Render<SeccionCuenta>();

        cut.Find("[data-test=entrar-google]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Este dispositivo tiene datos de otra cuenta de Google. ¿Querés sumarlos a esta cuenta o empezar solo con lo de esta cuenta?", cut.Markup));
        Assert.Equal("Sumarlos", cut.Find("[data-test=sumarlos]").TextContent.Trim());
        Assert.Equal("Empezar solo con lo de esta cuenta", cut.Find("[data-test=empezar-solo]").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-test=exportar-antes]"));

        cut.Find("[data-test=empezar-solo]").Click();
        cut.WaitForAssertion(() => Assert.Equal("Remota", Assert.Single(_notas.ObtenerTodosAsync().GetAwaiter().GetResult()).Titulo));
    }

    [Theory]
    [InlineData("sin-conexion")]
    [InlineData("reconectar")]
    [InlineData("error")]
    [InlineData("version-nueva")]
    [InlineData("danado")]
    public async Task Estados_MuestranSuTexto(string caso)
    {
        switch (caso)
        {
            case "sin-conexion": _drive.FallaBajada = 0; break;
            case "reconectar": _drive.FallaBajada = 401; break;
            case "error": _drive.FallaBajada = 500; break;
            case "version-nueva": _drive.PonerArchivo(SincronizacionDrive.Serializar(new ArchivoSync(ArchivoSync.VersionActual + 1, [], [], new Configuracion(), []))); break;
            case "danado": _drive.PonerArchivo("no es json"); break;
        }
        await Activa();

        var cut = Render<SeccionCuenta>();
        var estado = cut.Find("[data-test=estado-drive]").TextContent;

        switch (caso)
        {
            case "sin-conexion": Assert.Contains("Sin conexión", estado); break;
            case "reconectar":
                Assert.Contains("venció", estado);
                Assert.NotNull(cut.Find("[data-test=reconectar-drive]"));
                break;
            case "error": Assert.Contains("500", estado); break;
            case "version-nueva": Assert.Contains("Actualizá Acordate en este dispositivo para seguir sincronizando", estado); break;
            case "danado":
                Assert.Contains("No se pudo leer tu copia en Drive.", estado);
                Assert.Equal("Reemplazar con lo de este dispositivo", cut.Find("[data-test=reemplazar-drive]").TextContent.Trim());
                break;
        }
    }

    // ---- Inicio único: Calendar dentro de Cuenta y sincronización ----

    [Fact]
    public async Task Fuera_NoMuestraInterruptor()
    {
        await _sync.IniciarAsync();

        var cut = Render<SeccionCuenta>();

        Assert.Empty(cut.FindAll("[data-test=interruptor-calendar]"));
    }

    [Fact]
    public async Task Dentro_MuestraInterruptorCalendarApagado()
    {
        await Activa();
        await _google.IniciarAsync();

        var cut = Render<SeccionCuenta>();

        Assert.False(cut.Find("input[data-test=interruptor-calendar], [data-test=interruptor-calendar] input").HasAttribute("checked"));
        Assert.Empty(cut.FindAll("[data-test^=calendario-]"));
    }

    [Fact]
    public async Task Interruptor_Prender_MuestraCalendarios()
    {
        await Activa();
        await _google.IniciarAsync();
        var cut = Render<SeccionCuenta>();

        cut.Find("input[data-test=interruptor-calendar], [data-test=interruptor-calendar] input").Change(true);

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-test^=calendario-] input").Count));
        Assert.True(_cfg.Actual.UsarCalendarGoogle);
        Assert.True(cut.Find("[data-test='calendario-principal@x'] input").HasAttribute("checked"));
    }

    [Fact]
    public async Task Interruptor_Apagar_OcultaCalendarios()
    {
        await Activa();
        await _google.PrenderAsync();
        var cut = Render<SeccionCuenta>();
        Assert.NotEmpty(cut.FindAll("[data-test^=calendario-]"));

        cut.Find("input[data-test=interruptor-calendar], [data-test=interruptor-calendar] input").Change(false);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-test^=calendario-]")));
        Assert.False(_cfg.Actual.UsarCalendarGoogle);
    }

    [Fact]
    public async Task DestildarCalendario_LoSacaDeLaConfig()
    {
        await Activa();
        await _google.PrenderAsync();
        var cut = Render<SeccionCuenta>();

        cut.Find("[data-test='calendario-principal@x'] input").Change(false);

        cut.WaitForAssertion(() => Assert.Empty(_cfg.Actual.CalendariosGoogle));
    }

    [Fact]
    public async Task FaltaPermiso_MuestraAvisoYBoton()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        await Activa();
        _cliente.RespuestaToken = false;
        await _google.IniciarAsync();

        var cut = Render<SeccionCuenta>();

        Assert.NotNull(cut.Find("[data-test=falta-permiso-calendar]"));
        Assert.NotNull(cut.Find("[data-test=dar-permiso-calendar]"));
        Assert.True(cut.Find("input[data-test=interruptor-calendar], [data-test=interruptor-calendar] input").HasAttribute("checked"));
    }

    [Fact]
    public async Task ConPendientes_LoDice()
    {
        await Activa();
        var repo = new RepositorioEnMemoria<Recordatorio>();
        var svcR = new RecordatoriosService(repo, _cfg, _tiempo);
        var google = new GoogleCalendarService(_cliente, new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo,
            new CalendarioAcordateSync(_cliente, repo, svcR, _cfg, _tiempo), _almacen);
        await google.PrenderAsync();
        _tiempo.Advance(TimeSpan.FromMinutes(1));
        await svcR.CrearAsync(RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", _tiempo.GetLocalNow().DateTime));
        _cliente.ErrorEscritura = new ErrorGoogle(null, "sin red");
        await google.SincronizarAsync();

        Assert.Equal(1, google.Pendientes);
        Assert.Equal("1 cambio sin mandar todavía.", SeccionCuenta.TextoPendientes(google.Pendientes));
    }

    [Fact]
    public async Task Salir_FrenaCalendarTambien()
    {
        await _cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = true });
        await Activa();
        await _google.IniciarAsync();
        var cut = Render<SeccionCuenta>();

        cut.Find("[data-test=salir-cuenta]").Click();

        cut.WaitForAssertion(() => Assert.Equal(EstadoGoogle.Desconectado, _google.Estado));
        Assert.True(_cfg.Actual.UsarCalendarGoogle);
    }

    [Fact]
    public async Task EntrarSinPermisoDeDrive_MuestraAviso()
    {
        await _sync.IniciarAsync();
        _drive.ErrorToken = new ErrorDrive(403, "sin permiso de Drive");
        var cut = Render<SeccionCuenta>();

        cut.Find("[data-test=entrar-google]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Acordate necesita permiso para guardar en tu Drive", cut.Find("[data-test=sin-permiso-drive]").TextContent));
    }

    [Fact]
    public async Task Interruptor_PrenderCancelado_VuelveAApagado()
    {
        await Activa();
        await _google.IniciarAsync();
        _cliente.RespuestaToken = false;
        var cut = Render<SeccionCuenta>();

        cut.Find("input[data-test=interruptor-calendar], [data-test=interruptor-calendar] input").Change(true);

        cut.WaitForAssertion(() => Assert.False(cut.Find("input[data-test=interruptor-calendar], [data-test=interruptor-calendar] input").HasAttribute("checked")));
        Assert.False(_cfg.Actual.UsarCalendarGoogle);
    }

    // ---- Constancia: peso del archivo ----

    [Fact]
    public async Task Cuenta_MuestraPesoDespuesDeSincronizar()
    {
        await Activa();
        var cut = Render<SeccionCuenta>();

        cut.WaitForAssertion(() => Assert.Matches(@"^Tu archivo en Drive pesa \d+(,\d)? (bytes|KB)\.$", cut.Find("[data-test=peso-drive]").TextContent.Trim()));
    }

    [Fact]
    public async Task Cuenta_SinSincronizar_NoMuestraPeso()
    {
        _drive.FallaBajada = 500;
        await Activa();
        var cut = Render<SeccionCuenta>();

        Assert.Empty(cut.FindAll("[data-test=peso-drive]"));
    }

    // ---- Celular: la ventana de Google se abre en el toque mismo ----

    [Fact]
    public async Task Cuenta_EntrarConGoogle_AbreLaVentanaEnElToque()
    {
        await _sync.IniciarAsync();
        var cut = Render<SeccionCuenta>();

        cut.WaitForAssertion(() => Assert.True(cut.Find("[data-test=entrar-google]").HasAttribute("data-google-ventana")));
    }

    [Fact]
    public async Task Cuenta_NoHablaDeLaClaveDeIa()
    {
        await _sync.IniciarAsync();
        var cut = Render<SeccionCuenta>();

        Assert.DoesNotContain("clave de la IA", cut.Markup);
    }
}
