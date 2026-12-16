using Acordate.Components;
using Acordate.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace Acordate.Tests.Components;

/// <summary>Versión nueva publicada: la app avisa y se actualiza solo cuando el usuario toca «Actualizar».</summary>
public class AvisoVersionTests : MudBunitContext
{
    private readonly VersionApp _version;
    private readonly BunitJSModuleInterop _modulo;

    public AvisoVersionTests()
    {
        _modulo = JSInterop.SetupModule("./js/acordate-version.js");
        _modulo.SetupVoid("vigilar", _ => true).SetVoidResult();
        _modulo.SetupVoid("actualizar").SetVoidResult();
        _version = new VersionApp(JSInterop.JSRuntime);
        Services.AddSingleton(_version);
    }

    [Fact]
    public void SinVersionNueva_NoMuestraNada()
    {
        var cut = Render<AvisoVersion>();

        Assert.Empty(cut.FindAll("[data-test=aviso-version]"));
    }

    [Fact]
    public void VersionNueva_MuestraElAviso()
    {
        var cut = Render<AvisoVersion>();

        _version.NuevaVersion();

        cut.WaitForAssertion(() => Assert.Contains("versión nueva", cut.Find("[data-test=aviso-version]").TextContent));
    }

    [Fact]
    public void Actualizar_PideCambiarDeVersion()
    {
        var cut = Render<AvisoVersion>();
        _version.NuevaVersion();
        cut.WaitForElement("[data-test=actualizar-version]");

        cut.Find("[data-test=actualizar-version]").Click();

        Assert.Single(_modulo.Invocations, i => i.Identifier == "actualizar");
    }

    [Fact]
    public async Task Iniciar_EmpiezaAVigilar()
    {
        await _version.IniciarAsync();

        Assert.Single(_modulo.Invocations, i => i.Identifier == "vigilar");
    }
}
