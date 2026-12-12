using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class FondosAppTests
{
    private static readonly Configuracion Base = new();

    [Fact]
    public void Fondo_SinElegir_UsaElDefault()
    {
        Assert.Equal("#4c5fd5", FondosApp.CssPara(Base, oscuro: false));
        Assert.Equal("#1d2125", FondosApp.CssPara(Base, oscuro: true));
    }

    [Fact]
    public void Fondo_ClaveDesconocida_UsaElDefault() =>
        Assert.Equal("#4c5fd5", FondosApp.CssPara(Base with { FondoClaro = "no-existe" }, oscuro: false));

    [Fact]
    public void Fondo_Elegido_DevuelveSuCss()
    {
        var c = Base with { FondoClaro = "verde" };

        Assert.Equal(FondosApp.Claros.Single(f => f.Clave == "verde").Css, FondosApp.CssPara(c, oscuro: false));
        Assert.Equal("#1d2125", FondosApp.CssPara(c, oscuro: true));
    }

    [Fact]
    public void Fondo_ConImagen_GanaLaImagen()
    {
        var c = Base with { FondoClaro = "verde", FondoImagen = "data:image/jpeg;base64,AAAA" };

        Assert.StartsWith("url(\"data:image/jpeg;base64,AAAA\")", FondosApp.CssPara(c, oscuro: false));
        Assert.StartsWith("url(\"data:image/jpeg;base64,AAAA\")", FondosApp.CssPara(c, oscuro: true));
    }

    [Theory]
    [InlineData("https://ejemplo.com/a.jpg")]
    [InlineData("data:image/jpeg;base64,AA\"); color: red")]
    public void Fondo_ImagenRara_SeIgnora(string imagen) =>
        Assert.Equal("#4c5fd5", FondosApp.CssPara(Base with { FondoImagen = imagen }, oscuro: false));

    [Fact]
    public void Paleta_NueveFondosPorModo_ConLasClavesDelDiseno()
    {
        string[] claves = ["azul", "violeta", "verde", "naranja", "gris", "noche", "azul-violeta", "verde-azul", "atardecer"];
        Assert.Equal(claves, FondosApp.Claros.Select(f => f.Clave));
        Assert.Equal(claves, FondosApp.Oscuros.Select(f => f.Clave));
    }

    [Fact]
    public void DataUrl_ChicaSeArma_PesadaNo()
    {
        Assert.Equal("data:image/jpeg;base64,AQID", FondosApp.DataUrl([1, 2, 3]));
        Assert.Null(FondosApp.DataUrl(new byte[FondosApp.MaxBytesDataUrl]));
    }

    [Fact]
    public void Estilo_PoneLaVariable() =>
        Assert.Equal("--ac-fondo-app: #4c5fd5", FondosApp.Estilo(Base, oscuro: false));
}
