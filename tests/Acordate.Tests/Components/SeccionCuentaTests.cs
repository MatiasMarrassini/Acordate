using Acordate.Components.Configuracion;
using Acordate.Models;
using Acordate.Services;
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
}
