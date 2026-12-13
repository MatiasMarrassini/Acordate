using Acordate.Components.Recordatorios;
using Acordate.Layout;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class CargaRapidaTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly IRenderedComponent<MudDialogProvider> _provider;
    private readonly IRenderedComponent<MudPopoverProvider> _popovers;
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly ConfiguracionService _cfg;

    public CargaRapidaTests()
    {
        var cfg = _cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Services.AddSingleton(new NotasService(_notas, tiempo));
        _popovers = Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    private void Abrir()
    {
        _ = _provider.InvokeAsync(() => AbrirCargaRapida.NuevaAsync(Services.GetRequiredService<IDialogService>()));
        _provider.WaitForElement("input[data-test=texto-rapido]");
    }

    [Fact]
    public void Dialogo_MuestraLoEntendido()
    {
        Abrir();
        _provider.Find("input[data-test=texto-rapido]").Input("mañana 9 banco");

        var previa = _provider.Find("[data-test=vista-previa]").TextContent;
        Assert.Contains("Banco", previa);
        Assert.Contains("Mañana", previa);
        Assert.Contains("09:00", previa);
    }

    [Fact]
    public async Task Dialogo_Enter_Crea()
    {
        Abrir();
        var input = _provider.Find("input[data-test=texto-rapido]");
        input.Input("mañana 9 banco");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(("Banco", (DateOnly?)new DateOnly(2026, 12, 10)), (r.Titulo, r.Fecha));
        _provider.WaitForAssertion(() => Assert.Empty(_provider.FindAll("input[data-test=texto-rapido]")));
    }

    [Fact]
    public async Task Dialogo_TituloVacio_NoCrea()
    {
        Abrir();
        var input = _provider.Find("input[data-test=texto-rapido]");
        input.Input("mañana 9");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Empty(await _repo.ObtenerTodosAsync());
        Assert.Contains("Falta el título", _provider.Find("[data-test=vista-previa]").TextContent);
    }

    [Fact]
    public void Sidebar_Nuevo_AbreCargaRapida()
    {
        var barra = Render<Sidebar>();
        barra.Find("[data-test=nuevo]").Click();
        _provider.WaitForElement("input[data-test=texto-rapido]");
    }

    [Fact]
    public void Dialogo_AlAbrir_PoneElFocoEnElTexto()
    {
        Abrir();
        _provider.WaitForAssertion(() => VerificarFocoEn("input[data-test=texto-rapido]"));
    }

    private void MasOpciones(string texto, string opcion)
    {
        Abrir();
        _provider.Find("input[data-test=texto-rapido]").Input(texto);
        _provider.Find("[data-test=mas-opciones] button").Click();
        _popovers.WaitForElement($"[data-test={opcion}]").Click();
    }

    [Fact]
    public async Task MasOpciones_Recordatorio_AbreElDialogoConLoEntendido()
    {
        MasOpciones("mañana 9 banco", "mas-recordatorio");
        _provider.WaitForAssertion(() => Assert.Equal("Banco", _provider.Find("input[data-test=titulo]").GetAttribute("value")));

        _provider.Find("[data-test=guardar]").Click();

        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        var r = (await _repo.ObtenerTodosAsync())[0];
        Assert.Equal(((DateOnly?)new DateOnly(2026, 12, 10), (TimeOnly?)new TimeOnly(9, 0)), (r.Fecha, r.Hora));
    }

    [Fact]
    public async Task MasOpciones_EventoDeCalendario_SinFecha_EsImportanteParaHoy()
    {
        MasOpciones("comprar yerba", "mas-evento");
        _provider.WaitForAssertion(() => Assert.Equal("Comprar yerba", _provider.Find("input[data-test=titulo]").GetAttribute("value")));

        _provider.Find("[data-test=guardar]").Click();

        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        var r = (await _repo.ObtenerTodosAsync())[0];
        Assert.Equal((TipoRecordatorio.Importante, (DateOnly?)new DateOnly(2026, 12, 9)), (r.Tipo, r.Fecha));
    }

    [Fact]
    public void MasOpciones_Nota_AbreLaNotaConElTexto()
    {
        MasOpciones("ideas de regalos", "mas-nota");
        _provider.WaitForAssertion(() =>
            Assert.Equal("ideas de regalos", _provider.Find("input[data-test=titulo-nota]").GetAttribute("value")));
    }

    /// <summary>El campo recibió FocusAsync: compara el ElementReference que se pasó con el del input.</summary>
    private void VerificarFocoEn(string selector)
    {
        var id = _provider.Find(selector).GetAttribute("blazor:elementReference");
        Assert.False(string.IsNullOrEmpty(id), "el input no tiene @ref");
        Assert.Contains(JSInterop.Invocations, i => i.Arguments.FirstOrDefault() is Microsoft.AspNetCore.Components.ElementReference r && r.Id == id);
    }

    // ---- Tags ----

    [Fact]
    public async Task CargaRapida_ConTag_CreaYLoAsigna()
    {
        Abrir();
        var input = _provider.Find("input[data-test=texto-rapido]");
        input.Input("#facultad examen mañana");
        Assert.Contains("facultad", _provider.Find("[data-test=vista-previa]").TextContent);

        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        var etiqueta = Assert.Single(_cfg.Actual.Etiquetas);
        Assert.Equal("facultad", etiqueta.Nombre);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal("Examen", r.Titulo);
        Assert.Equal([etiqueta.Id], r.Etiquetas);
    }

    [Fact]
    public async Task CargaRapida_TagExistente_NoCreaOtro()
    {
        var etiquetas = Services.GetRequiredService<EtiquetasService>();
        var facultad = await etiquetas.ObtenerOCrearAsync("Facultad");
        Abrir();
        var input = _provider.Find("input[data-test=texto-rapido]");
        input.Input("#FACULTAD examen");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Single(_cfg.Actual.Etiquetas);
        Assert.Equal([facultad!.Id], Assert.Single(await _repo.ObtenerTodosAsync()).Etiquetas);
    }

    [Fact]
    public async Task CargaRapida_MasOpciones_PasaLosTags()
    {
        MasOpciones("#facultad examen mañana", "mas-recordatorio");
        _provider.WaitForAssertion(() => Assert.Equal("Examen", _provider.Find("input[data-test=titulo]").GetAttribute("value")));

        _provider.Find("[data-test=guardar]").Click();

        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        var etiqueta = Assert.Single(_cfg.Actual.Etiquetas);
        Assert.Equal([etiqueta.Id], (await _repo.ObtenerTodosAsync())[0].Etiquetas);
    }

    [Fact]
    public void Dialogo_Rango_MuestraDesdeYHasta()
    {
        Abrir();
        _provider.Find("input[data-test=texto-rapido]").Input("mañana de 18 a 20 reunión");
        Assert.Contains("18:00 – 20:00", _provider.Find("[data-test=vista-previa]").TextContent);
    }

    // ---- Tanda E4, punto 23 ----

    [Fact]
    public async Task MasOpciones_DesdePlantilla()
    {
        await _cfg.ActualizarAsync(c => c with { Plantillas = [new Plantilla { Nombre = "Gym", Titulo = "Gimnasio", Tipo = TipoRecordatorio.General }] });

        MasOpciones("", "plantilla-Gym");

        _provider.WaitForAssertion(() => Assert.Equal("Gimnasio", _provider.Find("input[data-test=titulo]").GetAttribute("value")));
    }
}
