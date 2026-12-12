using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using ConfiguracionPage = Acordate.Pages.Configuracion;

namespace Acordate.Tests.Pages;

public class ConfiguracionPageTests : MudBunitContext
{
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());

    public ConfiguracionPageTests()
    {
        Services.AddSingleton(_cfg);
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        Render<MudPopoverProvider>();
    }

    [Fact]
    public void MuestraLasSeisCategoriasEnOrden()
    {
        var cut = Render<ConfiguracionPage>();

        var claves = cut.FindAll("[data-test^=cat-]").Select(e => e.GetAttribute("data-test")).ToList();

        Assert.Equal(["cat-general", "cat-pestanas", "cat-diseno", "cat-notificaciones", "cat-integraciones", "cat-datos"], claves);
    }

    [Fact]
    public void ArrancaEnGeneral()
    {
        var cut = Render<ConfiguracionPage>();

        Assert.NotNull(cut.Find("input[data-test=nombre]"));
    }

    [Fact]
    public void CambiarNombre_SeGuardaAlInstante()
    {
        var cut = Render<ConfiguracionPage>();

        cut.Find("input[data-test=nombre]").Change("Matías");

        Assert.Equal("Matías", _cfg.Actual.NombreUsuario);
    }

    [Fact]
    public void ElegirTemaOscuro_SeGuarda()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find("[data-test=tema-oscuro]").Click();

        Assert.Equal(Tema.Oscuro, _cfg.Actual.Tema);
    }

    [Fact]
    public void DiasHastaArchivar_RechazaCeroYMantieneElValorAnterior()
    {
        var cut = Render<ConfiguracionPage>();

        cut.Find("input[data-test=dias-archivar]").Change("0");

        Assert.Equal(7, _cfg.Actual.DiasHastaArchivar);
    }

    [Theory]
    [InlineData("barra-minimizada", false, true)]
    [InlineData("barra-fijada", true, false)]
    [InlineData("barra-al-pasar", false, false)]
    public async Task ElegirModoDeBarra_SeGuarda(string opcion, bool fijada, bool minimizada)
    {
        await _cfg.ActualizarAsync(c => c with { BarraLateralFijada = !fijada, BarraLateralMinimizada = !minimizada });
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find($"[data-test={opcion}]").Click();

        Assert.Equal((fijada, minimizada), (_cfg.Actual.BarraLateralFijada, _cfg.Actual.BarraLateralMinimizada));
    }
}
