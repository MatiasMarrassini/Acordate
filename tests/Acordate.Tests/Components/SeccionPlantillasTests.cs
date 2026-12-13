using Acordate.Components.Configuracion;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Acordate.Tests.Components;

/// <summary>Tanda E4, punto 23: Configuración → Plantillas.</summary>
public class SeccionPlantillasTests : MudBunitContext
{
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());

    public SeccionPlantillasTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _cfg.ActualizarAsync(c => c with { Plantillas = [new Plantilla { Nombre = "Gym", Titulo = "Gimnasio" }] }).GetAwaiter().GetResult();
        Services.AddSingleton(_cfg);
        Render<MudPopoverProvider>();
    }

    [Fact]
    public void SinPlantillas_LoDice()
    {
        _cfg.ActualizarAsync(c => c with { Plantillas = [] }).GetAwaiter().GetResult();
        var cut = Render<SeccionPlantillas>();
        Assert.Contains("Todavía no tenés plantillas", cut.Markup);
    }

    [Fact]
    public void Renombrar()
    {
        var cut = Render<SeccionPlantillas>();

        cut.Find("[data-test=nombre-plantilla-Gym]").Change("Gimnasio lunes");

        Assert.Equal("Gimnasio lunes", Assert.Single(_cfg.Actual.Plantillas).Nombre);
    }

    [Fact]
    public void RenombrarVacio_NoCambia()
    {
        var cut = Render<SeccionPlantillas>();

        cut.Find("[data-test=nombre-plantilla-Gym]").Change("   ");

        Assert.Equal("Gym", Assert.Single(_cfg.Actual.Plantillas).Nombre);
    }

    [Fact]
    public void Borrar()
    {
        var cut = Render<SeccionPlantillas>();

        cut.Find("[data-test=borrar-plantilla-Gym]").Click();

        Assert.Empty(_cfg.Actual.Plantillas);
    }
}
