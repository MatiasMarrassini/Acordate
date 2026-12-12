using Acordate.Components.Notas;
using Acordate.Models;
using Bunit;

namespace Acordate.Tests.Components;

public class TarjetaNotaTests : MudBunitContext
{
    private const string Delta = """
        {"ops":[
          {"insert":"Compras"},{"insert":"\n","attributes":{"header":1}},
          {"insert":"Semana"},{"insert":"\n","attributes":{"header":2}},
          {"insert":"fuerte","attributes":{"bold":true}},{"insert":" "},{"insert":"suave","attributes":{"italic":true}},{"insert":" "},
          {"insert":"bajo","attributes":{"underline":true}},{"insert":" "},{"insert":"viejo","attributes":{"strike":true}},{"insert":" "},
          {"insert":"sitio","attributes":{"link":"https://x.com"}},{"insert":" "},{"insert":"malo","attributes":{"link":"javascript:alert(1)"}},{"insert":"\n"},
          {"insert":"Leche"},{"insert":"\n","attributes":{"list":"checked"}},
          {"insert":"Pan"},{"insert":"\n","attributes":{"list":"unchecked"}},
          {"insert":"Uno"},{"insert":"\n","attributes":{"list":"ordered"}}
        ]}
        """;

    private IRenderedComponent<TarjetaNota> Tarjeta(Action? alAbrir = null, Action<int>? alTildar = null) =>
        Render<TarjetaNota>(p => p
            .Add(x => x.Nota, new Nota { Id = Guid.NewGuid(), Titulo = "T", Formato = Delta, Cuerpo = "" })
            .Add(x => x.AlAbrir, alAbrir ?? (() => { }))
            .Add(x => x.AlTildar, alTildar ?? (_ => { })));

    [Fact]
    public void Tarjeta_DibujaFormatos()
    {
        var cut = Tarjeta();

        Assert.Equal("Compras", cut.Find(".linea-titulo").TextContent);
        Assert.Equal("Semana", cut.Find(".linea-subtitulo").TextContent);
        Assert.Equal("fuerte", cut.Find("strong").TextContent);
        Assert.Equal("suave", cut.Find("em").TextContent);
        Assert.Equal("bajo", cut.Find("u").TextContent);
        Assert.Equal("viejo", cut.Find("s").TextContent);
        var enlace = Assert.Single(cut.FindAll("a"));
        Assert.Equal("https://x.com", enlace.GetAttribute("href"));
        Assert.Equal("_blank", enlace.GetAttribute("target"));
        Assert.Contains("noopener", enlace.GetAttribute("rel"));
        Assert.Contains("malo", cut.Markup);
        Assert.Equal("true", cut.Find("[data-test=tilde-3]").GetAttribute("aria-checked"));
        Assert.Equal("false", cut.Find("[data-test=tilde-4]").GetAttribute("aria-checked"));
        Assert.Equal("Uno", cut.Find(".numerada").TextContent.Trim());
    }

    [Fact]
    public void Tarjeta_TildarNoAbreLaNota()
    {
        var abierta = false;
        int? tildada = null;
        var cut = Tarjeta(() => abierta = true, l => tildada = l);

        cut.Find("[data-test=tilde-4]").Click();

        Assert.Equal(4, tildada);
        Assert.False(abierta);
    }

    [Fact]
    public void Tarjeta_NotaVieja_SeVeComoAntes()
    {
        var cut = Render<TarjetaNota>(p => p.Add(x => x.Nota, new Nota { Id = Guid.NewGuid(), Cuerpo = "Ideas\n\n- Libro" }));

        Assert.Equal("Libro", cut.Find(".vineta").TextContent.Trim());
        Assert.Single(cut.FindAll(".vacia"));
    }
}
