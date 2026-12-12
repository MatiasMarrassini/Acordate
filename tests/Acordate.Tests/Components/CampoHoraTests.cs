using Acordate.Components;
using Bunit;

namespace Acordate.Tests.Components;

public class CampoHoraTests : MudBunitContext
{
    private TimeOnly? _recibido;
    private int _cambios;

    private IRenderedComponent<CampoHora> Render(TimeOnly? valor = null) =>
        Render<CampoHora>(p => p
            .Add(x => x.Valor, valor)
            .Add(x => x.Etiqueta, "Hora")
            .Add(x => x.DataTest, "hora")
            .Add(x => x.ValorChanged, (TimeOnly? t) => { _recibido = t; _cambios++; }));

    [Fact]
    public void Escribir2359_YSalir_Devuelve2359()
    {
        var cut = Render();

        cut.Find("input[data-test=hora]").Change("2359");

        Assert.Equal(new TimeOnly(23, 59), _recibido);
        Assert.Equal("23:59", cut.Find("input[data-test=hora]").GetAttribute("value"));
    }

    [Fact]
    public void Imposible_NoCambiaElValor()
    {
        var cut = Render(new TimeOnly(18, 0));

        cut.Find("input[data-test=hora]").Change("2575");

        Assert.Equal(0, _cambios);
        Assert.Contains("Hora no válida", cut.Markup);
    }

    [Fact]
    public void Vacio_DevuelveNull()
    {
        var cut = Render(new TimeOnly(18, 0));

        cut.Find("input[data-test=hora]").Change("");

        Assert.Equal(1, _cambios);
        Assert.Null(_recibido);
    }

    [Fact]
    public void Valor_SeMuestraFormateado()
    {
        var cut = Render(new TimeOnly(7, 5));

        Assert.Equal("07:05", cut.Find("input[data-test=hora]").GetAttribute("value"));
    }

    [Fact]
    public void ValorQueCambiaDesdeAfuera_ActualizaElTexto()
    {
        var cut = Render(new TimeOnly(7, 5));

        cut.Render(p => p.Add(x => x.Valor, new TimeOnly(9, 0)));

        Assert.Equal("09:00", cut.Find("input[data-test=hora]").GetAttribute("value"));
    }

    // El reloj no se cierra al elegir la hora: hay que poder elegir los minutos. Se cierra con «Listo».
    [Fact]
    public void Reloj_ElegirNoLoCierra_ListoSi()
    {
        var cut = Render(new TimeOnly(18, 30));
        cut.Find("[data-test=hora-reloj]").Click();
        var picker = cut.FindComponent<MudBlazor.MudTimePicker>();

        cut.InvokeAsync(() => picker.Instance.TimeChanged.InvokeAsync(new TimeSpan(14, 30, 0)));

        Assert.Equal(new TimeOnly(14, 30), _recibido);
        Assert.NotEmpty(cut.FindComponents<MudBlazor.MudTimePicker>());
        cut.Find("[data-test=hora-listo]").Click();
        Assert.Empty(cut.FindComponents<MudBlazor.MudTimePicker>());
    }

    [Fact]
    public void Imposible_AvisaQueEsInvalida()
    {
        bool? invalida = null;
        var cut = Render<CampoHora>(p => p
            .Add(x => x.DataTest, "hora")
            .Add(x => x.InvalidaChanged, (bool b) => invalida = b));

        cut.Find("input[data-test=hora]").Change("2575");
        Assert.True(invalida);

        cut.Find("input[data-test=hora]").Change("2145");
        Assert.False(invalida);
    }
}
