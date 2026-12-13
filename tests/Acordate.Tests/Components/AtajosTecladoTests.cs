using Acordate.Components;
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

namespace Acordate.Tests.Components;

public class AtajosTecladoTests : MudBunitContext
{
    private readonly IRenderedComponent<MudDialogProvider> _provider;

    public AtajosTecladoTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), cfg, tiempo));
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private Task Presionar(string tecla)
    {
        var cut = Render<AtajosTeclado>();
        return cut.InvokeAsync(() => cut.Instance.AlPresionarAsync(new TeclaPresionada(tecla, false, false, false, false, false)));
    }

    [Fact]
    public async Task Presionar1_VaAlInicio()
    {
        Nav.NavigateTo("notas");
        _ = Presionar("1");
        await Task.Yield();
        Assert.Equal(Nav.BaseUri, Nav.Uri);
    }

    [Fact]
    public async Task Presionar5_VaAEtiquetas()
    {
        _ = Presionar("5");
        await Task.Yield();
        Assert.EndsWith("etiquetas", Nav.Uri);
    }

    [Fact]
    public async Task Presionar3_VaARecordatorios()
    {
        _ = Presionar("3");
        await Task.Yield();
        Assert.EndsWith("recordatorios", Nav.Uri);
    }

    [Fact]
    public void PresionarN_AbreLaCargaRapida()
    {
        _ = Presionar("n");
        _provider.WaitForElement("input[data-test=texto-rapido]");
    }

    [Fact]
    public void PresionarBarra_AbreLaBusqueda()
    {
        _ = Presionar("/");
        _provider.WaitForElement("input[data-test=texto-busqueda]");
    }

    [Fact]
    public void PresionarSigno_AbreLaAyuda()
    {
        _ = Presionar("?");
        _provider.WaitForAssertion(() =>
        {
            Assert.Contains("Atajos de teclado", _provider.Markup);
            Assert.Contains("Búsqueda global", _provider.Markup);
        });
    }

    [Fact]
    public void Sidebar_TooltipsMuestranLaTecla()
    {
        var barra = Render<Sidebar>();
        Assert.Equal("Buscar (/)", barra.Find("[data-test=buscar]").GetAttribute("title"));
        Assert.Equal("Nuevo (N)", barra.Find("[data-test=nuevo]").GetAttribute("title"));
        Assert.Equal("Inicio (1)", barra.Find("[data-seccion='']").GetAttribute("title"));
    }

    [Fact]
    public async Task ConUnaPestanaOculta_LosNumerosSiguenElOrdenVisible()
    {
        await Services.GetRequiredService<ConfiguracionService>().ActualizarAsync(c => c with { PestanasOcultas = ["calendario"] });

        _ = Presionar("2");
        await Task.Yield();

        Assert.EndsWith("recordatorios", Nav.Uri);
    }

    [Fact]
    public async Task NumeroSinPestana_NoHaceNada()
    {
        Nav.NavigateTo("notas");
        _ = Presionar("6");
        await Task.Yield();
        Assert.EndsWith("notas", Nav.Uri);
    }
}
