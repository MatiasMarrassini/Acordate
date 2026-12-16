using Acordate.Components;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Services.Sync;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Components;

/// <summary>Landing, tarea 4: la bienvenida la primera vez en un dispositivo.</summary>
public class BienvenidaTests : MudBunitContext
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly AlmacenSyncEnMemoria _almacen = new();
    private readonly ClienteDriveFalso _drive = new();
    private readonly ConfiguracionService _cfg;
    private int _terminadas;

    public BienvenidaTests()
    {
        var borrados = new RegistroBorrados(_almacen, _tiempo);
        _cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria(), _tiempo, borrados);
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        var svcR = new RecordatoriosService(_recordatorios, _cfg, _tiempo, borrados);
        var svcN = new NotasService(_notas, _tiempo, borrados);
        var sync = new SincronizacionDrive(_drive, _almacen, _recordatorios, _notas, _cfg, svcR, svcN, borrados, _tiempo);
        sync.IniciarAsync().GetAwaiter().GetResult();
        var google = new GoogleCalendarService(new ClienteGoogleFalso(_tiempo), new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo, sync: _almacen);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(sync);
        Services.AddSingleton(google);
        Services.AddSingleton(new CuentaGoogle(sync, google));
        Services.AddSingleton(new BienvenidaService(_cfg, _recordatorios, _notas, _almacen));
    }

    private IRenderedComponent<Bienvenida> Dibujar(PasoBienvenida paso = PasoBienvenida.Elegir) =>
        Render<Bienvenida>(p => p
            .Add(x => x.Paso, paso)
            .Add(x => x.AlTerminar, EventCallback.Factory.Create(this, () => _terminadas++)));

    [Fact]
    public void Invitado_ConNombre_CompletaYAvisa()
    {
        var cut = Dibujar();

        cut.Find("[data-test=nombre-invitado] input, input[data-test=nombre-invitado]").Input("Lucía");
        cut.Find("[data-test=seguir-invitado]").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _terminadas));
        Assert.Equal("Lucía", _cfg.Actual.NombreUsuario);
        Assert.True(_cfg.Actual.BienvenidaCompletada);
    }

    [Fact]
    public void Google_Listo_UsaElPrimerNombre()
    {
        _drive.Nombre = "Matías Marrassini";
        var cut = Dibujar();

        cut.Find("[data-test=entrar-google]").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _terminadas));
        Assert.Equal("Matías", _cfg.Actual.NombreUsuario);
        Assert.True(_cfg.Actual.BienvenidaCompletada);
    }

    [Fact]
    public void Google_Cancelado_SeQueda()
    {
        _drive.DaToken = false;
        var cut = Dibujar();

        cut.Find("[data-test=entrar-google]").Click();

        cut.WaitForAssertion(() => Assert.Contains("No se pudo entrar con Google. Probá de nuevo.", cut.Find("[data-test=error-google]").TextContent));
        Assert.Equal(0, _terminadas);
        Assert.False(_cfg.Actual.BienvenidaCompletada);
    }

    [Fact]
    public void Google_SinPermisoDrive_Avisa()
    {
        _drive.ErrorToken = new ErrorDrive(403, "sin permiso de Drive");
        var cut = Dibujar();

        cut.Find("[data-test=entrar-google]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Acordate necesita permiso para guardar en tu Drive", cut.Find("[data-test=error-google]").TextContent));
        Assert.Equal(0, _terminadas);
    }

    [Fact]
    public void PasoInvitado_MuestraElNombre()
    {
        var cut = Dibujar(PasoBienvenida.Invitado);

        Assert.NotNull(cut.Find("[data-test=nombre-invitado] input, input[data-test=nombre-invitado]"));
    }

    [Fact]
    public void Google_ConNombreEnDrive_GanaElDeDrive()
    {
        _drive.Nombre = "Matías Marrassini";
        _drive.PonerArchivo(SincronizacionDrive.Serializar(new ArchivoSync(ArchivoSync.VersionActual, [], [],
            new Configuracion { NombreUsuario = "Mati", ModificadoEn = new DateTime(2026, 12, 1) }, [])));
        var cut = Dibujar();

        cut.Find("[data-test=entrar-google]").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _terminadas));
        Assert.Equal("Mati", _cfg.Actual.NombreUsuario);
        Assert.True(_cfg.Actual.BienvenidaCompletada);
    }

    [Fact]
    public void Google_ElBotonAbreLaVentanaEnElToque()
    {
        var cut = Dibujar();

        Assert.True(cut.Find("[data-test=entrar-google]").HasAttribute("data-google-ventana"));
    }
}
