using Acordate.Layout;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Acordate.Tests.Layout;

public class SidebarTests : BunitContext
{
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());

    public SidebarTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddSingleton(_cfg);
    }

    [Fact]
    public async Task Muestra_LasCuatroSeccionesYConfiguracion()
    {
        await _cfg.InicializarAsync();
        var cut = Render<Sidebar>();

        var titulos = cut.FindAll("a.item[data-seccion]").Select(a => a.TextContent.Trim()).ToList();
        Assert.Equal(["Inicio", "Calendario", "Recordatorios", "Notas"], titulos);
        Assert.Equal(NavItems.Principales.Select(n => n.Titulo), titulos);
        Assert.Equal("configuracion", cut.Find("[data-test=configuracion]").GetAttribute("href"));
    }

    [Fact]
    public async Task ClickEnFijar_GuardaLaPreferenciaYAgregaClaseFijada()
    {
        await _cfg.InicializarAsync();
        var cut = Render<Sidebar>();

        await cut.Find("[data-test=fijar]").ClickAsync(new());

        Assert.True(_cfg.Actual.BarraLateralFijada);
        Assert.Contains("fijada", cut.Find("nav.sidebar").ClassList);
        Assert.Contains("Desfijar", cut.Find("[data-test=fijar]").TextContent);
    }

    [Fact]
    public async Task ConPreferenciaFijadaGuardada_ArrancaFijada()
    {
        await _cfg.InicializarAsync();
        await _cfg.ActualizarAsync(c => c with { BarraLateralFijada = true });

        var cut = Render<Sidebar>();

        Assert.Contains("fijada", cut.Find("nav.sidebar").ClassList);
        Assert.Contains("Desfijar", cut.Find("[data-test=fijar]").TextContent);
    }
}
