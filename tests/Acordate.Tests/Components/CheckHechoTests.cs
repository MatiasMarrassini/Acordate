using Acordate.Components;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Acordate.Tests.Components;

/// <summary>El check redondo de «hecho» (rutinas, checklist, To do).</summary>
public class CheckHechoTests : MudBunitContext
{
    [Fact]
    public void SinHacer_NoEstaMarcado()
    {
        var cut = Render<CheckHecho>(p => p.Add(x => x.Hecho, false).Add(x => x.Etiqueta, "Hecha"));

        var b = cut.Find("[role=checkbox]");
        Assert.Equal("false", b.GetAttribute("aria-checked"));
        Assert.DoesNotContain("hecho", b.ClassList);
    }

    [Fact]
    public void Hecho_EstaMarcado()
    {
        var cut = Render<CheckHecho>(p => p.Add(x => x.Hecho, true).Add(x => x.Etiqueta, "Hecha"));

        var b = cut.Find("[role=checkbox]");
        Assert.Equal("true", b.GetAttribute("aria-checked"));
        Assert.Contains("hecho", b.ClassList);
        Assert.Equal("Hecha", b.GetAttribute("aria-label"));
    }

    [Fact]
    public void Click_PideElContrario()
    {
        bool? recibido = null;
        var cut = Render<CheckHecho>(p => p.Add(x => x.Hecho, false).Add(x => x.Etiqueta, "Hecha")
            .Add(x => x.HechoChanged, EventCallback.Factory.Create<bool>(this, v => recibido = v)));

        cut.Find("[role=checkbox]").Click();

        Assert.True(recibido);
    }
}
