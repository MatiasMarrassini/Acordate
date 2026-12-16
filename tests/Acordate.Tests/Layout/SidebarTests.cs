using Acordate.Layout;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Acordate.Tests.Layout;

public class SidebarTests : MudBunitContext
{
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());

    public SidebarTests()
    {
        Services.AddSingleton(_cfg);
    }

    [Fact]
    public async Task Muestra_LasCuatroSeccionesYConfiguracion()
    {
        await _cfg.InicializarAsync();
        var cut = Render<Sidebar>();

        var titulos = cut.FindAll("a.item[data-seccion]").Select(a => a.TextContent.Trim()).ToList();
        Assert.Equal(["Inicio", "Calendario", "Recordatorios", "Notas", "Etiquetas", "Hoy", "Constancia"], titulos);
        Assert.Equal(NavItems.Principales.Select(n => n.Titulo), titulos);
        Assert.Equal("configuracion", cut.Find("[data-test=configuracion]").GetAttribute("href"));
    }

    // Cómo se ve la barra se elige en Configuración → Diseño: la barra ya no tiene su propio alfiler (Matías).
    [Fact]
    public async Task NoTieneBotonDeFijar()
    {
        await _cfg.InicializarAsync();
        var cut = Render<Sidebar>();

        Assert.Empty(cut.FindAll("[data-test=fijar]"));
    }

    [Fact]
    public async Task ConPreferenciaFijadaGuardada_ArrancaFijada()
    {
        await _cfg.InicializarAsync();
        await _cfg.ActualizarAsync(c => c with { BarraLateralFijada = true });

        var cut = Render<Sidebar>();

        Assert.Contains("fijada", cut.Find("nav.sidebar").ClassList);
    }

    [Fact]
    public async Task Logo_LlevaAlInicio()
    {
        await _cfg.InicializarAsync();
        var cut = Render<Sidebar>();

        var logo = cut.Find("a[data-test=logo]");
        Assert.Equal("", logo.GetAttribute("href"));
        Assert.Contains("Acordate", logo.TextContent);
    }

    [Fact]
    public async Task ConPreferenciaMinimizada_ArrancaMinimizada()
    {
        await _cfg.InicializarAsync();
        await _cfg.ActualizarAsync(c => c with { BarraLateralMinimizada = true });

        var cut = Render<Sidebar>();

        Assert.Contains("minimizada", cut.Find("nav.sidebar").ClassList);
        Assert.DoesNotContain("fijada", cut.Find("nav.sidebar").ClassList);
        // Sin texto visible, cada ícono dice qué es al pasar el mouse.
        Assert.Equal("Configuración", cut.Find("[data-test=configuracion]").GetAttribute("title"));
    }

    [Fact]
    public async Task Pestanas_OcultasYReordenadas()
    {
        await _cfg.InicializarAsync();
        await _cfg.ActualizarAsync(c => c with { PestanasOcultas = ["calendario"], OrdenPestanas = ["notas"] });
        var cut = Render<Sidebar>();

        var titulos = cut.FindAll("a.item[data-seccion]").Select(a => a.TextContent.Trim()).ToList();

        Assert.Equal(["Inicio", "Notas", "Recordatorios", "Etiquetas", "Hoy", "Constancia"], titulos);
        Assert.Equal("Notas (2)", cut.Find("[data-seccion=notas]").GetAttribute("title"));
    }
}
