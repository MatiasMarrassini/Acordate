using Acordate.Components.Etiquetas;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;

namespace Acordate.Tests.Components;

public class SelectorEtiquetasTests : MudBunitContext
{
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly EtiquetasService _svc;
    private IReadOnlyList<Guid>? _resultado;

    public SelectorEtiquetasTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), _cfg, tiempo));
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        _svc = Services.GetRequiredService<EtiquetasService>();
    }

    private IRenderedComponent<SelectorEtiquetas> Render(params Guid[] puestas) =>
        Render<SelectorEtiquetas>(p => p
            .Add(x => x.Seleccionadas, puestas)
            .Add(x => x.SeleccionadasChanged, l => _resultado = l));

    private static void Escribir(IRenderedComponent<SelectorEtiquetas> cut, string texto)
    {
        cut.Find("[data-test=agregar-etiqueta]").Click();
        cut.Find("input[data-test=nueva-etiqueta]").Input(texto);
    }

    [Fact]
    public async Task Agregar_Existente()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");
        var cut = Render();

        Escribir(cut, "fac");
        cut.Find("[data-test=sugerencia-etiqueta]").Click();

        Assert.Equal([facu!.Id], _resultado);
        Assert.Single(_svc.Todas);
    }

    [Fact]
    public async Task Agregar_Nueva_LaCrea()
    {
        var cut = Render();

        Escribir(cut, "Casa");
        cut.Find("input[data-test=nueva-etiqueta]").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        var casa = Assert.Single(_svc.Todas);
        Assert.Equal("Casa", casa.Nombre);
        Assert.Equal([casa.Id], _resultado);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Enter_NombreExistente_UsaElMismo()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");
        var cut = Render();

        Escribir(cut, "FACULTAD");
        cut.Find("input[data-test=nueva-etiqueta]").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal([facu!.Id], _resultado);
        Assert.Single(_svc.Todas);
    }

    [Fact]
    public async Task Quitar()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");
        var casa = await _svc.ObtenerOCrearAsync("Casa");
        var cut = Render(facu!.Id, casa!.Id);

        cut.Find("[data-test=quitar-Facultad]").Click();

        Assert.Equal([casa.Id], _resultado);
    }

    [Fact]
    public async Task Sugiere_SinLasYaPuestas()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");
        await _svc.ObtenerOCrearAsync("Casa");
        var cut = Render(facu!.Id);

        cut.Find("[data-test=agregar-etiqueta]").Click();

        Assert.Equal(["Casa"], cut.FindAll("[data-test=sugerencia-etiqueta]").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Escape_CierraElCampo()
    {
        var cut = Render();
        Escribir(cut, "algo");

        cut.Find("input[data-test=nueva-etiqueta]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Empty(cut.FindAll("input[data-test=nueva-etiqueta]"));
        Assert.Null(_resultado);
        Assert.Empty(_svc.Todas);
    }

    [Fact]
    public async Task Chip_MuestraElColor()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");
        var cut = Render(facu!.Id);

        Assert.Contains($"--ac-tag-{facu.Color}", cut.Find("[data-test=chip-Facultad]").GetAttribute("style"));
    }

    [Fact]
    public async Task Enter_ConTextoParcial_UsaLaPrimeraSugerencia()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");
        var cut = Render();

        Escribir(cut, "fac");
        cut.Find("input[data-test=nueva-etiqueta]").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal([facu!.Id], _resultado);
        Assert.Single(_svc.Todas);
    }

    [Fact]
    public async Task Crear_NombreParecidoAUnoExistente()
    {
        await _svc.ObtenerOCrearAsync("Facultad");
        var cut = Render();

        Escribir(cut, "fac");
        cut.Find("[data-test=crear-etiqueta]").Click();

        var fac = _svc.Buscar("fac");
        Assert.NotNull(fac);
        Assert.Equal([fac!.Id], _resultado);
        Assert.Equal(2, _svc.Todas.Count);
    }

    [Fact]
    public async Task NombreExacto_NoOfreceCrear()
    {
        await _svc.ObtenerOCrearAsync("Facultad");
        var cut = Render();

        Escribir(cut, "facultad");

        Assert.Empty(cut.FindAll("[data-test=crear-etiqueta]"));
    }

    // MudBlazor cierra el diálogo con Escape antes de que Blazor lo vea: el campo lo atrapa en el navegador.
    [Fact]
    public void AlAbrir_AtrapaEscapeEnElNavegador()
    {
        var modulo = JSInterop.SetupModule("./js/acordate-etiquetas.js");
        modulo.Mode = JSRuntimeMode.Loose;
        var cut = Render();

        cut.Find("[data-test=agregar-etiqueta]").Click();

        cut.WaitForAssertion(() => Assert.Single(modulo.Invocations["atraparEscape"]));
    }

    [Fact]
    public void EscapeDesdeElNavegador_CierraElCampo()
    {
        var cut = Render();
        Escribir(cut, "algo");

        cut.InvokeAsync(() => cut.Instance.AlEscape());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("input[data-test=nueva-etiqueta]")));
    }

    [Fact]
    public void Escape_DevuelveElFocoAlBoton()
    {
        var cut = Render();
        Escribir(cut, "algo");

        cut.InvokeAsync(() => cut.Instance.AlEscape());

        // Uno al abrir el campo y otro al volver al botón: así un segundo Escape cierra el diálogo.
        cut.WaitForAssertion(() => JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2));
    }

    // ---- Tanda E2, punto 9: que se note que se pueden poner varias ----

    [Fact]
    public void DespuesDeAgregar_ElCampoSigueAbiertoYVacio()
    {
        var cut = Render();

        Escribir(cut, "Casa");
        cut.Find("input[data-test=nueva-etiqueta]").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("", cut.Find("input[data-test=nueva-etiqueta]").GetAttribute("value"));
    }

    [Fact]
    public async Task ConAlgunaPuesta_ElBotonDiceOtra()
    {
        var facu = await _svc.ObtenerOCrearAsync("Facultad");

        Assert.Equal("+ Etiqueta", Render().Find("[data-test=agregar-etiqueta]").TextContent.Trim());
        Assert.Equal("+ Otra", Render(facu!.Id).Find("[data-test=agregar-etiqueta]").TextContent.Trim());
    }

    // ---- Revisión de E2 ----

    [Fact]
    public async Task Filtro_EscapeRecienAbierto_LoCierra()
    {
        await _svc.ObtenerOCrearAsync("Facultad");
        var cut = Render<FiltroEtiquetas>();
        cut.Find("[data-test=abrir-filtro-etiquetas]").Click();

        cut.Find("[data-test=abrir-filtro-etiquetas]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Empty(cut.FindAll("[data-test=panel-filtro-etiquetas]"));
    }
}
