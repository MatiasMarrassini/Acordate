using Acordate.Layout;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Layout;

public class BarraInferiorTests : MudBunitContext
{
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public BarraInferiorTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), _cfg, tiempo));
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), _cfg, tiempo));
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void Barra_MuestraInicioRecordatoriosNuevoNotasMas()
    {
        var cut = Render<BarraInferior>();

        var botones = cut.FindAll("nav.barra-inferior > [data-test]").Select(e => e.GetAttribute("data-test")).ToList();
        Assert.Equal(["barra-inicio", "barra-recordatorios", "barra-nuevo", "barra-notas", "barra-mas"], botones);
        Assert.Equal("recordatorios", cut.Find("[data-test=barra-recordatorios]").GetAttribute("href"));
    }

    [Fact]
    public void Nuevo_AbreLaCargaRapida()
    {
        var cut = Render<BarraInferior>();

        cut.Find("[data-test=barra-nuevo]").Click();

        _dialogos.WaitForAssertion(() => Assert.Contains("Carga rápida", _dialogos.Markup));
    }

    [Fact]
    public void Mas_ListaCalendarioHoyEtiquetasBuscarYConfiguracion()
    {
        var cut = Render<BarraInferior>();
        Assert.Empty(cut.FindAll("[data-test=hoja-mas]"));

        cut.Find("[data-test=barra-mas]").Click();

        var items = cut.FindAll("[data-test=hoja-mas] [data-test]").Select(e => e.GetAttribute("data-test")).ToList();
        Assert.Equal(["mas-calendario", "mas-etiquetas", "mas-hoy", "mas-constancia", "mas-buscar", "mas-configuracion"], items);
        Assert.Equal("true", cut.Find("[data-test=barra-mas]").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task Mas_NoMuestraPestanasOcultas()
    {
        await _cfg.ActualizarAsync(c => c with { PestanasOcultas = ["hoy", "notas"] });
        var cut = Render<BarraInferior>();

        cut.Find("[data-test=barra-mas]").Click();

        Assert.Empty(cut.FindAll("[data-test=mas-hoy]"));
        Assert.NotEmpty(cut.FindAll("[data-test=barra-notas]")); // Notas va siempre en la barra
    }

    [Fact]
    public void Mas_MarcadoCuandoLaPaginaEstaAdentro()
    {
        var cut = Render<BarraInferior>();
        Assert.DoesNotContain("activa", cut.Find("[data-test=barra-mas]").ClassName ?? "");

        Nav.NavigateTo("calendario");

        cut.WaitForAssertion(() => Assert.Contains("activa", cut.Find("[data-test=barra-mas]").ClassName));
    }

    [Fact]
    public void Mas_ElegirAlgo_CierraLaHoja()
    {
        var cut = Render<BarraInferior>();
        cut.Find("[data-test=barra-mas]").Click();

        cut.Find("[data-test=mas-calendario]").Click();

        Assert.Empty(cut.FindAll("[data-test=hoja-mas]"));
    }

    [Fact]
    public void Mas_AlCambiarDePagina_SeCierra()
    {
        var cut = Render<BarraInferior>();
        cut.Find("[data-test=barra-mas]").Click();

        Nav.NavigateTo("notas");   // el botón «atrás» del teléfono o un atajo de teclado

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-test=hoja-mas]")));
    }

    [Fact]
    public void Mas_TocarAfuera_CierraLaHoja()
    {
        var cut = Render<BarraInferior>();
        cut.Find("[data-test=barra-mas]").Click();

        cut.Find("[data-test=fondo-mas]").Click();

        Assert.Empty(cut.FindAll("[data-test=hoja-mas]"));
    }

    [Fact]
    public void Pantalla_AlCambiar_ElLayoutCambiaDeBarra()
    {
        var pantalla = (PantallaFija)Services.GetRequiredService<IPantalla>();
        var cut = Render<NavegacionApp>();
        Assert.NotEmpty(cut.FindAll("nav.sidebar"));

        cut.InvokeAsync(() => pantalla.Cambiar(true));

        cut.WaitForAssertion(() =>
        {
            Assert.NotEmpty(cut.FindAll("nav.barra-inferior"));
            Assert.Empty(cut.FindAll("nav.sidebar"));
        });
    }
}
