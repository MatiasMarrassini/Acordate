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

    private IRenderedComponent<MudBlazor.MudDialogProvider> Dialogos()
    {
        Render<MudBlazor.MudPopoverProvider>();
        return Render<MudBlazor.MudDialogProvider>();
    }

    [Fact]
    public async Task Agregar_AbreElDialogoCompletoYCreaEnEsaColumna()
    {
        var dialogos = Dialogos();
        var cut = Render<Tablero>();

        cut.Find("[data-test=agregar-EnCurso]").Click();
        dialogos.WaitForElement("input[data-test=titulo]").Change("Llamar al banco");
        dialogos.Find("[data-test=guardar]").Click();

        dialogos.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().GetAwaiter().GetResult()));
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal("Llamar al banco", r.Titulo);
        Assert.Equal(EstadoTablero.EnCurso, r.Estado);
        Assert.Equal(TipoRecordatorio.General, r.Tipo);
    }

    [Fact]
    public async Task Agregar_ConFiltro_ElDialogoLlevaElTag()
    {
        var facu = await Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad");
        var dialogos = Dialogos();
        var cut = Render<Tablero>(p => p.Add(x => x.Filtro, FiltroRecordatorios.Ninguno with { Tags = new FiltroTags([facu!.Id]) }));

        cut.Find("[data-test=agregar-Pendiente]").Click();
        dialogos.WaitForElement("input[data-test=titulo]").Change("Leer apunte");
        dialogos.Find("[data-test=guardar]").Click();

        dialogos.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().GetAwaiter().GetResult()));
        Assert.Equal([facu.Id], Assert.Single(await _repo.ObtenerTodosAsync()).Etiquetas);
    }

    [Fact]
    public void CardVencida_EnFinalizado_NoSeMarcaEnRojo()
    {
        var r = Card("Pagar la luz", EstadoTablero.Finalizado, 0, TipoRecordatorio.Importante);
        r.Fecha = new DateOnly(2026, 12, 8);

        var cut = Render<Tablero>();

        Assert.Equal("Ayer", cut.Find($"[data-columna={EstadoTablero.Finalizado}] .chip-fecha").TextContent.Trim());
        Assert.Empty(cut.FindAll(".chip-fecha.vencida"));
    }

    // ---- Tanda F4: estados vacíos ----

    [Fact]
    public void SinRecordatorios_ExplicaComoEmpezar()
    {
        var cut = Render<Tablero>();

        cut.WaitForAssertion(() => Assert.Contains("El tablero está vacío", cut.Find("[data-test=tablero-vacio]").TextContent));
    }

    [Fact]
    public void ConFiltroSinCoincidencias_LoDice()
    {
        Card("Banco", EstadoTablero.Pendiente, 0);
        var cut = Render<Tablero>(p => p.Add(t => t.Filtro, FiltroRecordatorios.Ninguno with { Fecha = FiltroFecha.SinFecha, Importancias = [Importancia.Urgente] }));

        cut.WaitForAssertion(() => Assert.Contains("Ninguna tarjeta del tablero coincide con los filtros", cut.Find("[data-test=tablero-vacio]").TextContent));
    }

    [Fact]
    public void ConRecordatorios_NoMuestraElAviso()
    {
        Card("Banco", EstadoTablero.Pendiente, 0);
        var cut = Render<Tablero>();

        cut.WaitForAssertion(() => Assert.Contains("Banco", cut.Markup));
        Assert.Empty(cut.FindAll("[data-test=tablero-vacio]"));
    }
}
