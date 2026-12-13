using Acordate.Components;
using Bunit;

namespace Acordate.Tests.Components;

public class SeccionPlegableTests : MudBunitContext
{
    private IRenderedComponent<SeccionPlegable> Seccion(bool abierta = false, Action<bool>? alCambiar = null) =>
        Render<SeccionPlegable>(p => p
            .Add(x => x.Titulo, "Cuándo")
            .Add(x => x.Resumen, "Mañana · 09:00")
            .Add(x => x.Clave, "cuando")
            .Add(x => x.Abierta, abierta)
            .Add(x => x.AbiertaChanged, alCambiar ?? (_ => { }))
            .AddChildContent("<input data-test=\"adentro\" />"));

    [Fact]
    public void ArrancaCerrada_ContenidoOculto()
    {
        var cut = Seccion();
        Assert.Equal("false", cut.Find("[data-test=seccion-cuando]").GetAttribute("aria-expanded"));
        Assert.Contains("cerrada", cut.Find(".contenido").ClassList);
        Assert.NotNull(cut.Find("[data-test=adentro]"));
    }

    [Fact]
    public void ClickEnEncabezado_Abre()
    {
        bool? avisado = null;
        var cut = Seccion(alCambiar: v => avisado = v);

        cut.Find("[data-test=seccion-cuando]").Click();

        Assert.Equal("true", cut.Find("[data-test=seccion-cuando]").GetAttribute("aria-expanded"));
        Assert.DoesNotContain("cerrada", cut.Find(".contenido").ClassList);
        Assert.True(avisado);
    }

    [Fact]
    public void MuestraTituloYResumen()
    {
        var encabezado = Seccion().Find("[data-test=seccion-cuando]").TextContent;
        Assert.Contains("Cuándo", encabezado);
        Assert.Contains("Mañana · 09:00", encabezado);
    }

    [Fact]
    public void Encabezado_DiceQueContenidoControla()
    {
        var cut = Seccion();
        var id = cut.Find("[data-test=seccion-cuando]").GetAttribute("aria-controls");
        Assert.False(string.IsNullOrEmpty(id));
        Assert.Equal(id, cut.Find(".contenido").Id);
    }
}
