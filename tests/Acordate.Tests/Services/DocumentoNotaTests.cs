using System.Text.Json.Nodes;
using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class DocumentoNotaTests
{
    private static Nota Vieja(string cuerpo) => new() { Id = Guid.NewGuid(), Cuerpo = cuerpo };
    private static Nota ConFormato(string formato, string cuerpo = "") => new() { Id = Guid.NewGuid(), Cuerpo = cuerpo, Formato = formato };
    private static (TipoLinea, string) Corta(LineaNota l) => (l.Tipo, l.Texto);

    // ---- Notas viejas (sin formato) ----

    [Fact]
    public void Leer_NotaVieja_GuionesSonVinetas() =>
        Assert.Equal([(TipoLinea.Vineta, "Uncharted"), (TipoLinea.Vineta, "La La Land"), (TipoLinea.Vineta, "Regalo"), (TipoLinea.Texto, "Ida - vuelta")],
            DocumentoNota.Leer(Vieja("- Uncharted\n-La La Land\n   - Regalo \nIda - vuelta")).Select(Corta));

    [Fact]
    public void Leer_NotaVieja_CrLfYLineasVacias() =>
        Assert.Equal([(TipoLinea.Texto, "Ideas"), (TipoLinea.Texto, ""), (TipoLinea.Vineta, "Libro")],
            DocumentoNota.Leer(Vieja("Ideas\r\n\r\n- Libro")).Select(Corta));

    [Fact]
    public void Leer_FormatoRoto_UsaCuerpo() =>
        Assert.Equal([(TipoLinea.Vineta, "Pan")], DocumentoNota.Leer(ConFormato("{no es json", "- Pan")).Select(Corta));

    // ---- Delta de Quill ----

    private const string Delta = """
        {"ops":[
          {"insert":"Compras"},{"insert":"\n","attributes":{"header":1}},
          {"insert":"Semana"},{"insert":"\n","attributes":{"header":2}},
          {"insert":"Hola "},{"insert":"mundo","attributes":{"bold":true,"italic":true}},{"insert":" "},
          {"insert":"viejo","attributes":{"strike":true}},{"insert":" "},{"insert":"ojo","attributes":{"underline":true}},{"insert":"\n"},
          {"insert":"Uno"},{"insert":"\n","attributes":{"list":"ordered"}},
          {"insert":"Leche"},{"insert":"\n","attributes":{"list":"checked"}},
          {"insert":"Pan"},{"insert":"\n","attributes":{"list":"unchecked"}},
          {"insert":{"image":"x.png"}},{"insert":"Fin"},{"insert":"\n","attributes":{"list":"bullet"}}
        ]}
        """;

    [Fact]
    public void Leer_DeltaConFormatos()
    {
        var lineas = DocumentoNota.Leer(ConFormato(Delta));

        Assert.Equal([(TipoLinea.Titulo, "Compras"), (TipoLinea.Subtitulo, "Semana"), (TipoLinea.Texto, "Hola mundo viejo ojo"),
                      (TipoLinea.Numerada, "Uno"), (TipoLinea.Tildable, "Leche"), (TipoLinea.Tildable, "Pan"), (TipoLinea.Vineta, "Fin")],
            lineas.Select(Corta));
        Assert.Equal(new Tramo("mundo", Negrita: true, Cursiva: true), lineas[2].Tramos[1]);
        Assert.Equal(new Tramo("viejo", Tachado: true), lineas[2].Tramos[3]);
        Assert.Equal(new Tramo("ojo", Subrayado: true), lineas[2].Tramos[5]);
        Assert.True(lineas[4].Tildada);
        Assert.False(lineas[5].Tildada);
    }

    [Fact]
    public void Leer_EnlaceInseguro_QuedaComoTexto()
    {
        const string d = """{"ops":[{"insert":"malo","attributes":{"link":"javascript:alert(1)","color":"red"}},{"insert":" "},{"insert":"bueno","attributes":{"link":"https://x.com"}},{"insert":" "},{"insert":"mail","attributes":{"link":"mailto:a@b.c"}},{"insert":"\n"}]}""";

        var tramos = DocumentoNota.Leer(ConFormato(d))[0].Tramos;

        Assert.Equal(new Tramo("malo"), tramos[0]);
        Assert.Equal("https://x.com", tramos[2].Enlace);
        Assert.Equal("mailto:a@b.c", tramos[4].Enlace);
    }

    [Fact]
    public void DesdeTextoPlano_GuionesPasanALista()
    {
        var formato = DocumentoNota.DesdeTextoPlano("Ideas\n\n- Libro\n-Viaje");

        Assert.Equal([(TipoLinea.Texto, "Ideas"), (TipoLinea.Texto, ""), (TipoLinea.Vineta, "Libro"), (TipoLinea.Vineta, "Viaje")],
            DocumentoNota.Leer(ConFormato(formato)).Select(Corta));
        Assert.NotNull(JsonNode.Parse(formato)!["ops"]);
    }

    [Fact]
    public void TextoPlano_SinSaltoFinal() =>
        Assert.Equal("Compras\nSemana\nHola mundo viejo ojo\nUno\nLeche\nPan\nFin", DocumentoNota.TextoPlano(Delta));

    [Fact]
    public void AlternarTilde_SoloLaLineaPedida()
    {
        var formato = DocumentoNota.AlternarTilde(Delta, 5);   // «Pan»: sin tildar → tildada

        var lineas = DocumentoNota.Leer(ConFormato(formato));
        Assert.True(lineas[4].Tildada);
        Assert.True(lineas[5].Tildada);
        Assert.Equal(DocumentoNota.TextoPlano(Delta), DocumentoNota.TextoPlano(formato));
        Assert.True(DocumentoNota.Leer(ConFormato(DocumentoNota.AlternarTilde(Delta, 4)))[4].Tildada is false);
        Assert.Equal(DocumentoNota.Leer(ConFormato(Delta)).Select(Corta), DocumentoNota.Leer(ConFormato(DocumentoNota.AlternarTilde(Delta, 0))).Select(Corta));
        Assert.Equal(DocumentoNota.Leer(ConFormato(Delta)).Select(Corta), DocumentoNota.Leer(ConFormato(DocumentoNota.AlternarTilde(Delta, 99))).Select(Corta));
    }

    // ---- Revisión final: documentos con forma rara (backup editado a mano o roto) ----

    [Theory]
    [InlineData("123")]
    [InlineData("[]")]
    [InlineData("""{"ops":[1, null, {"insert":"Pan","attributes":"x"}, {"insert":"\n","attributes":[1]}]}""")]
    [InlineData("""{"ops":{"insert":"x"}}""")]
    public void Leer_FormaRara_NoRompe(string formato)
    {
        var lineas = DocumentoNota.Leer(ConFormato(formato, "- Pan"));
        Assert.All(lineas, l => Assert.Contains("Pan", l.Texto));
        Assert.Equal(formato, DocumentoNota.AlternarTilde(formato, 0));
        _ = DocumentoNota.TextoPlano(formato);
    }

    [Theory]
    [InlineData("google.com", "https://google.com")]
    [InlineData("www.x.com/a?b=1", "https://www.x.com/a?b=1")]
    [InlineData("HTTP://X.COM", "HTTP://X.COM")]
    [InlineData("tel:123", null)]
    public void Leer_EnlaceSinEsquema_SeVuelveHttps(string link, string? esperado)
    {
        var d = "{\"ops\":[{\"insert\":\"sitio\",\"attributes\":{\"link\":\"" + link + "\"}},{\"insert\":\"\\n\"}]}";
        Assert.Equal(esperado, DocumentoNota.Leer(ConFormato(d))[0].Tramos[0].Enlace);
    }

    // ---- Tanda E4, punto 24: color, imágenes y descripciones ----

    [Fact]
    public void Color_DeLaPaleta_SeLee_OtroSeIgnora()
    {
        var rojo = DocumentoNota.ColoresTexto[0];
        var f = "{\"ops\":[{\"insert\":\"rojo\",\"attributes\":{\"color\":\"" + rojo.ToUpperInvariant() + "\"}},{\"insert\":\"raro\",\"attributes\":{\"color\":\"url(x)\"}},{\"insert\":\"\\n\"}]}";

        var tramos = DocumentoNota.Leer(ConFormato(f)).Single().Tramos;

        Assert.Equal(rojo, tramos[0].Color);
        Assert.Null(tramos[1].Color);
    }

    [Fact]
    public void Imagen_SoloDataImage_YNoEntraEnElTextoPlano()
    {
        const string f = """{"ops":[{"insert":"Antes\n"},{"insert":{"image":"data:image/jpeg;base64,AAAA"}},{"insert":{"image":"javascript:alert(1)"}},{"insert":"\nDespués\n"}]}""";

        var lineas = DocumentoNota.Leer(ConFormato(f));

        Assert.Equal("data:image/jpeg;base64,AAAA", Assert.Single(lineas.SelectMany(l => l.Tramos), t => t.Imagen is not null).Imagen);
        Assert.Equal("Antes\n\nDespués", DocumentoNota.TextoPlano(f));
    }

    [Fact]
    public void Descripcion_SinFormato_SeLeeComoTexto() =>
        Assert.Equal([(TipoLinea.Texto, "Llevar DNI"), (TipoLinea.Vineta, "foto")],
            DocumentoNota.LeerFormato(null, "Llevar DNI\n- foto").Select(Corta));

    [Fact]
    public void Descripcion_ConFormato_UsaElFormato() =>
        Assert.True(DocumentoNota.LeerFormato("""{"ops":[{"insert":"DNI","attributes":{"bold":true}},{"insert":"\n"}]}""", "DNI").Single().Tramos[0].Negrita);

    // ---- Revisión de la tanda E4 ----

    [Fact]
    public void TieneContenido_ConSoloUnaImagen() =>
        Assert.True(DocumentoNota.TieneImagen("""{"ops":[{"insert":{"image":"data:image/jpeg;base64,AAAA"}},{"insert":"\n"}]}"""));

    [Fact]
    public void TieneContenido_SinImagen() =>
        Assert.False(DocumentoNota.TieneImagen("""{"ops":[{"insert":"\n"}]}"""));
}
