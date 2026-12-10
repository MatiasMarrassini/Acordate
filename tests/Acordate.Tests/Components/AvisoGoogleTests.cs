using Acordate.Components;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Acordate.Tests.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Components;

public class AvisoGoogleTests : MudBunitContext
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly ClienteGoogleFalso _cliente;
    private readonly GoogleCalendarService _google;

    public AvisoGoogleTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _cfg.ActualizarAsync(c => c with { GoogleConectado = true, CalendariosGoogle = ["principal@x"] }).GetAwaiter().GetResult();
        _cliente = new ClienteGoogleFalso(_tiempo);
        _google = new GoogleCalendarService(_cliente, new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_google);
    }

    [Fact]
    public async Task Conectado_NoMuestraNada()
    {
        await _google.IniciarAsync();
        var cut = Render<AvisoGoogle>();
        Assert.Empty(cut.Markup.Trim());
    }

    [Fact]
    public async Task SinRed_MuestraElErrorYLaUltimaActualizacion()
    {
        await _google.IniciarAsync();
        _cliente.ErrorSiguiente = new ErrorGoogle(null, "sin red");
        await _google.SincronizarAsync();

        var cut = Render<AvisoGoogle>();

        var aviso = cut.Find("[data-test=aviso-google-error]");
        Assert.Contains("Sin conexión con Google", aviso.TextContent);
        Assert.Contains("10:00", aviso.TextContent);
    }

    [Fact]
    public async Task Reconectar_ApareceAlCambiarDeEstado()
    {
        await _google.IniciarAsync();
        var cut = Render<AvisoGoogle>();

        _cliente.TokenVenceEn = null;
        _cliente.RespuestaToken = false;
        await _google.SincronizarAsync();

        cut.WaitForElement("[data-test=aviso-google-reconectar]");
    }
}
