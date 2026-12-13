using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Components;

public class TableroTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();

    private readonly ConfiguracionService _cfg;

    public TableroTests()
    {
        var cfg = _cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
    }

    private Recordatorio Card(string titulo, EstadoTablero estado, int orden, TipoRecordatorio tipo = TipoRecordatorio.General)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, Ahora);
        r.Estado = estado;
        r.Orden = orden;
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    private static List<string> Titulos(IRenderedComponent<Tablero> cut, EstadoTablero col) =>
        cut.FindAll($"[data-columna={col}] .card-titulo").Select(e => e.TextContent.Trim()).ToList();

    [Fact]
    public void MuestraTresColumnasConSusCards()
    {
        Card("a", EstadoTablero.Pendiente, 0);
        Card("b", EstadoTablero.Pendiente, 1);
        Card("c", EstadoTablero.EnCurso, 0);

        var cut = Render<Tablero>();

        Assert.Equal(["Pendiente", "En curso", "Finalizado"], cut.FindAll(".columna h2").Select(e => e.TextContent.Trim()));
        Assert.Equal(["2", "1", "0"], cut.FindAll(".columna .contador").Select(e => e.TextContent.Trim()));
        Assert.Equal(["a", "b"], Titulos(cut, EstadoTablero.Pendiente));
    }

    [Fact]
    public void NoMuestraRutinas()
    {
        Card("Sacar la basura", EstadoTablero.Pendiente, 0, TipoRecordatorio.Rutina);

        var cut = Render<Tablero>();

        Assert.Empty(cut.FindAll(".card-titulo"));
    }

    [Fact]
    public async Task AltaRapida_EnterCreaLaCardEnEsaColumna()
    {
        var cut = Render<Tablero>();

        cut.Find("[data-test=agregar-EnCurso]").Click();
        var input = cut.Find("input[data-test=alta-EnCurso]");
        input.Input("Llamar al banco");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        var guardado = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal("Llamar al banco", guardado.Titulo);
        Assert.Equal(EstadoTablero.EnCurso, guardado.Estado);
        cut.WaitForAssertion(() => Assert.Equal(["Llamar al banco"], Titulos(cut, EstadoTablero.EnCurso)));
        Assert.NotNull(cut.Find("input[data-test=alta-EnCurso]"));   // queda abierto para la siguiente
    }

    [Fact]
    public void SoltarSobreOtraCard_InsertaAntes()
    {
        Card("a", EstadoTablero.Pendiente, 0);
        var b = Card("b", EstadoTablero.Pendiente, 1);
        var c = Card("c", EstadoTablero.EnCurso, 0);
        var cut = Render<Tablero>();

        cut.Find($"[data-id='{c.Id}']").DragStart();
        cut.Find($"[data-id='{b.Id}']").Drop();

        cut.WaitForAssertion(() => Assert.Equal(["a", "c", "b"], Titulos(cut, EstadoTablero.Pendiente)));
    }

    [Fact]
    public void SoltarSobreSiMisma_NoCambiaElOrden()
    {
        var a = Card("a", EstadoTablero.Pendiente, 0);
        Card("b", EstadoTablero.Pendiente, 1);
        Card("c", EstadoTablero.Pendiente, 2);
        var cut = Render<Tablero>();

        cut.Find($"[data-id='{a.Id}']").DragStart();
        cut.Find($"[data-id='{a.Id}']").Drop();

        Assert.Equal(["a", "b", "c"], Titulos(cut, EstadoTablero.Pendiente));
        Assert.Equal(0, a.Orden);
    }

    [Fact]
    public void SoltarEnColumnaVacia_LaMueveAlFinal()
    {
        var a = Card("a", EstadoTablero.Pendiente, 0);
        var cut = Render<Tablero>();

        cut.Find($"[data-id='{a.Id}']").DragStart();
        cut.Find("[data-columna=Finalizado]").Drop();

        cut.WaitForAssertion(() => Assert.Equal(["a"], Titulos(cut, EstadoTablero.Finalizado)));
        Assert.Equal(EstadoTablero.Finalizado, a.Estado);
    }

    [Fact]
    public void CardVencida_TieneChipRojo()
    {
        var r = Card("Comida perro", EstadoTablero.Pendiente, 0, TipoRecordatorio.Importante);
        r.Fecha = new DateOnly(2026, 12, 8);

        var cut = Render<Tablero>();

        Assert.Equal("Ayer", cut.Find(".chip-fecha.vencida").TextContent.Trim());
    }

    [Fact]
    public async Task Agregar_EntiendeFechaYHora()
    {
        var cut = Render<Tablero>();
        cut.Find("[data-test=agregar-Pendiente]").Click();
        var input = cut.Find("input[data-test=alta-Pendiente]");
        input.Input("viernes 18 llamar al banco");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(("Llamar al banco", EstadoTablero.Pendiente, (DateOnly?)new DateOnly(2026, 12, 11), (TimeOnly?)new TimeOnly(18, 0)),
            (r.Titulo, r.Estado, r.Fecha, r.Hora));
    }

    [Fact]
    public async Task Agregar_ConTag_LoAsigna()
    {
        var cut = Render<Tablero>();
        cut.Find("[data-test=agregar-Pendiente]").Click();
        var input = cut.Find("input[data-test=alta-Pendiente]");
        input.Input("llamar al banco #casa");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        var etiqueta = Assert.Single(_cfg.Actual.Etiquetas);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal("Llamar al banco", r.Titulo);
        Assert.Equal([etiqueta.Id], r.Etiquetas);
    }

    [Fact]
    public async Task Agregar_ConFiltro_LePoneElTag()
    {
        var facu = await Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad");
        var cut = Render<Tablero>(p => p.Add(x => x.Filtro, new FiltroTags([facu!.Id])));
        cut.Find("[data-test=agregar-Pendiente]").Click();
        var input = cut.Find("input[data-test=alta-Pendiente]");
        input.Input("leer apunte");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal([facu.Id], Assert.Single(await _repo.ObtenerTodosAsync()).Etiquetas);
        cut.WaitForAssertion(() => Assert.Contains("Leer apunte", cut.Markup));
    }
}
