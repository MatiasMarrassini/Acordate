using Acordate.Components;
using Acordate.Layout;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class BuscarTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly IRenderedComponent<MudDialogProvider> _provider;

    public BuscarTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Services.AddSingleton(new NotasService(_notas, tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    private Recordatorio Guardar(string titulo, bool archivado = false)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, titulo, Ahora);
        r.Archivado = archivado;
        if (archivado) r.FinalizadoEn = Ahora;
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    private AngleSharp.Dom.IElement AbrirYEscribir(string texto)
    {
        _ = _provider.InvokeAsync(() => AbrirBusqueda.MostrarAsync(Services.GetRequiredService<IDialogService>()));
        var input = _provider.WaitForElement("input[data-test=texto-busqueda]");
        input.Input(texto);
        return _provider.Find("input[data-test=texto-busqueda]");
    }

    [Fact]
    public void Dialogo_MuestraGruposYLimite()
    {
        for (var i = 1; i <= 7; i++) Guardar($"Banco {i}");
        AbrirYEscribir("banco");

        _provider.WaitForAssertion(() => Assert.Equal(5, _provider.FindAll("[data-resultado]").Count));
        Assert.Contains("Recordatorios", _provider.Markup);
        Assert.Contains("y 2 más", _provider.Markup);
    }

    [Fact]
    public void Dialogo_EnterAbreElPrimero()
    {
        Guardar("Banco");
        var input = AbrirYEscribir("banco");
        _provider.WaitForElement("[data-resultado]");

        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        _provider.WaitForAssertion(() => Assert.Contains("Banco", _provider.Find("[data-test=ver-recordatorio] .titulo").TextContent));
    }

    [Fact]
    public void Dialogo_FlechaAbajoMarcaElSiguiente()
    {
        Guardar("Banco 1");
        Guardar("Banco 2");
        var input = AbrirYEscribir("banco");
        _provider.WaitForAssertion(() => Assert.Equal(2, _provider.FindAll("[data-resultado]").Count));

        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        _provider.WaitForAssertion(() => Assert.Contains("marcado", _provider.FindAll("[data-resultado]")[1].ClassName));
    }

    [Fact]
    public void Dialogo_Archivado_VaAlArchivoConLaBusqueda()
    {
        Guardar("Banco viejo", archivado: true);
        var input = AbrirYEscribir("banco");
        _provider.WaitForElement("[data-resultado]");

        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        var nav = Services.GetRequiredService<NavigationManager>();
        _provider.WaitForAssertion(() => Assert.EndsWith("recordatorios?vista=archivo&buscar=banco", nav.Uri));
    }

    [Fact]
    public void Sidebar_Buscar_AbreElDialogo()
    {
        Render<Sidebar>().Find("[data-test=buscar]").Click();
        _provider.WaitForElement("input[data-test=texto-busqueda]");
    }

    [Fact]
    public void Archivo_BusquedaInicial_Filtra()
    {
        Guardar("Banco viejo", archivado: true);
        Guardar("Otro", archivado: true);

        var cut = Render<Acordate.Components.Recordatorios.VistaArchivo>(p => p.Add(x => x.BusquedaInicial, "banco"));

        cut.WaitForAssertion(() => Assert.Equal("banco", cut.Find("[data-test=buscar-archivo]").GetAttribute("value")));
        Assert.DoesNotContain("Otro", cut.Markup);
    }

    [Fact]
    public void Dialogo_AlAbrir_PoneElFocoEnElTexto()
    {
        _ = _provider.InvokeAsync(() => AbrirBusqueda.MostrarAsync(Services.GetRequiredService<IDialogService>()));
        _provider.WaitForElement("input[data-test=texto-busqueda]");
        _provider.WaitForAssertion(() => VerificarFocoEn("input[data-test=texto-busqueda]"));
    }

    [Fact]
    public void Archivo_YaAbierto_CambiaLaBusqueda()
    {
        Guardar("Banco viejo", archivado: true);
        Guardar("Luz vieja", archivado: true);
        var cut = Render<Acordate.Components.Recordatorios.VistaArchivo>(p => p.Add(x => x.BusquedaInicial, "banco"));
        cut.WaitForAssertion(() => Assert.DoesNotContain("Luz vieja", cut.Markup));

        cut.Render(p => p.Add(x => x.BusquedaInicial, "luz"));

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("luz", cut.Find("[data-test=buscar-archivo]").GetAttribute("value"));
            Assert.Contains("Luz vieja", cut.Markup);
            Assert.DoesNotContain("Banco viejo", cut.Markup);
        });
    }

    /// <summary>El campo recibió FocusAsync: compara el ElementReference que se pasó con el del input.</summary>
    private void VerificarFocoEn(string selector)
    {
        var id = _provider.Find(selector).GetAttribute("blazor:elementReference");
        Assert.False(string.IsNullOrEmpty(id), "el input no tiene @ref");
        Assert.Contains(JSInterop.Invocations, i => i.Arguments.FirstOrDefault() is Microsoft.AspNetCore.Components.ElementReference r && r.Id == id);
    }
}
