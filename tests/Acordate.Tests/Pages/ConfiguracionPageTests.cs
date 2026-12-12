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
    public void MuestraLasSieteCategoriasEnOrden()
    {
        var cut = Render<ConfiguracionPage>();

        var claves = cut.FindAll("[data-test^=cat-]").Select(e => e.GetAttribute("data-test")).ToList();

        Assert.Equal(["cat-general", "cat-pestanas", "cat-diseno", "cat-etiquetas", "cat-notificaciones", "cat-integraciones", "cat-datos"], claves);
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

    // ---- Etiquetas ----

    private EtiquetasService Etiquetas => Services.GetRequiredService<EtiquetasService>();

    private IRenderedComponent<ConfiguracionPage> AbrirEtiquetas()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-etiquetas]").Click();
        return cut;
    }

    [Fact]
    public void Etiquetas_SinEtiquetas_Explica()
    {
        var cut = AbrirEtiquetas();

        Assert.Contains("Todavía no tenés etiquetas", cut.Markup);
    }

    [Fact]
    public async Task Etiquetas_CambiarColor()
    {
        var facu = await Etiquetas.ObtenerOCrearAsync("Facultad");
        var cut = AbrirEtiquetas();

        cut.Find("[data-test=color-Facultad-azul]").Click();

        Assert.Equal("azul", Etiquetas.Obtener(facu!.Id)!.Color);
    }

    [Fact]
    public async Task Etiquetas_Renombrar()
    {
        var facu = await Etiquetas.ObtenerOCrearAsync("Facultad");
        var cut = AbrirEtiquetas();

        cut.Find("input[data-test=nombre-Facultad]").Change("Facu");

        Assert.Equal("Facu", Etiquetas.Obtener(facu!.Id)!.Nombre);
    }

    [Fact]
    public async Task Etiquetas_RenombrarRepetido_MuestraError()
    {
        await Etiquetas.ObtenerOCrearAsync("Facultad");
        var casa = await Etiquetas.ObtenerOCrearAsync("Casa");
        var cut = AbrirEtiquetas();

        cut.Find("input[data-test=nombre-Casa]").Change("facultad");

        Assert.Equal("Casa", Etiquetas.Obtener(casa!.Id)!.Nombre);
        Assert.Contains("Ya hay una etiqueta", cut.Find("[data-test=error-etiqueta]").TextContent);
        Assert.Equal("Casa", cut.Find("input[data-test=nombre-Casa]").GetAttribute("value"));
    }

    [Fact]
    public async Task Etiquetas_Borrar_PideConfirmacion()
    {
        var dialogos = Render<MudDialogProvider>();
        var facu = await Etiquetas.ObtenerOCrearAsync("Facultad");
        var cut = AbrirEtiquetas();

        cut.Find("[data-test=borrar-Facultad]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Borrar la etiqueta", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Cancelar").Click();
        Assert.NotNull(Etiquetas.Obtener(facu!.Id));

        cut.Find("[data-test=borrar-Facultad]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Borrar la etiqueta", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Borrar").Click();

        cut.WaitForAssertion(() => Assert.Null(Etiquetas.Obtener(facu.Id)));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-test=borrar-Facultad]")));
    }

    // ---- Fondo (tanda D) ----

    [Theory]
    [InlineData("claro")]
    [InlineData("oscuro")]
    public void ElegirFondo_SeGuardaPorModo(string modo)
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();
        Assert.Equal(9, cut.FindAll($"[data-test^=fondo-{modo}-]").Count);

        cut.Find($"[data-test=fondo-{modo}-atardecer]").Click();

        Assert.Equal("atardecer", modo == "claro" ? _cfg.Actual.FondoClaro : _cfg.Actual.FondoOscuro);
        Assert.Null(modo == "claro" ? _cfg.Actual.FondoOscuro : _cfg.Actual.FondoClaro);
        Assert.Equal("true", cut.Find($"[data-test=fondo-{modo}-atardecer]").GetAttribute("aria-checked"));
    }

    [Fact]
    public async Task QuitarImagen_LaBorra()
    {
        await _cfg.ActualizarAsync(c => c with { FondoImagen = "data:image/jpeg;base64,AAAA" });
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find("[data-test=quitar-imagen]").Click();

        Assert.Null(_cfg.Actual.FondoImagen);
        Assert.Empty(cut.FindAll("[data-test=quitar-imagen]"));
    }

    [Fact]
    public void Diseno_YaNoPrometeFondos()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        Assert.DoesNotContain("Más adelante vas a poder elegir fondos", cut.Markup);
    }

    // El selector de imagen tiene que poder alcanzarse con Tab: nada de display:none.
    [Fact]
    public void ImagenPropia_SeAlcanzaConTeclado()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        var input = cut.Find("input[type=file]");
        Assert.DoesNotContain("oculto", input.GetAttribute("class") ?? "");
        Assert.Contains("solo-lectores", input.GetAttribute("class") ?? "");
    }
}
