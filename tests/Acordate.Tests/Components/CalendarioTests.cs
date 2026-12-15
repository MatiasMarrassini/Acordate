using Acordate.Components.Calendario;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class CalendarioTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);   // miércoles
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly RecordatoriosService _svc;
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;
    private readonly RepositorioEnMemoria<EventoExterno> _cacheGoogle = new();
    private readonly ClienteGoogleFalso _clienteGoogle;
    private readonly GoogleCalendarService _google;

    public CalendarioTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svc = new RecordatoriosService(_repo, _cfg, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(_svc);
        _clienteGoogle = new ClienteGoogleFalso(_tiempo);
        _google = new GoogleCalendarService(_clienteGoogle, _cacheGoogle, _cfg, _tiempo);
        Services.AddSingleton(_google);
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private Recordatorio Guardar(string titulo, DateOnly? fecha, TimeOnly? hora = null,
        TipoRecordatorio tipo = TipoRecordatorio.General, Repeticion? rep = null)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, new DateTime(2026, 11, 1));
        r.Fecha = fecha;
        r.Hora = hora;
        if (rep is not null) r.Repeticion = rep;
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    private IReadOnlyList<Recordatorio> Activos() => _svc.ObtenerActivosAsync().GetAwaiter().GetResult();

    // ---- GrillaMes ----

    private IRenderedComponent<GrillaMes> Grilla(Action<ComponentParameterCollectionBuilder<GrillaMes>>? extra = null) =>
        Render<GrillaMes>(p =>
        {
            p.Add(c => c.Rango, AgendaCalendario.Rango(VistaCalendario.Mes, Hoy, DayOfWeek.Monday))
             .Add(c => c.Hoy, Hoy)
             .Add(c => c.PrimerDia, DayOfWeek.Monday)
             .Add(c => c.Recordatorios, Activos());
            extra?.Invoke(p);
        });

    [Fact]
    public void Grilla_ClickEnCelda_AvisaCrearEseDia()
    {
        DateOnly? creado = null;
        var cut = Grilla(p => p.Add(c => c.AlCrear, (DateOnly d) => creado = d));

        cut.Find(".celda[data-dia='2026-12-15']").Click();

        Assert.Equal(new DateOnly(2026, 12, 15), creado);
    }

    [Fact]
    public void Grilla_SinCallbackDeCrear_LaCeldaNoEsClickeable()
    {
        var cut = Grilla();

        Assert.DoesNotContain("clickeable", cut.Find(".celda[data-dia='2026-12-15']").ClassName);
    }

    [Fact]
    public void Grilla_SoltarChipEnOtroDia_AvisaMover()
    {
        var r = Guardar("Turno", Hoy, new(10, 30));
        (Guid, DateOnly)? movido = null;
        var cut = Grilla(p => p.Add(c => c.AlMover, ((Guid Id, DateOnly Dia) m) => movido = m));

        cut.Find($"[data-evento='{r.Id}']").DragStart();
        cut.Find(".celda[data-dia='2026-12-15']").Drop();

        Assert.Equal((r.Id, new DateOnly(2026, 12, 15)), movido);
    }

    [Fact]
    public void Grilla_SoltarEnElMismoDia_NoAvisa()
    {
        var r = Guardar("Turno", Hoy);
        var avisos = 0;
        var cut = Grilla(p => p.Add(c => c.AlMover, ((Guid Id, DateOnly Dia) _) => avisos++));

        cut.Find($"[data-evento='{r.Id}']").DragStart();
        cut.Find(".celda[data-dia='2026-12-09']").Drop();

        Assert.Equal(0, avisos);
    }

    [Fact]
    public void Grilla_RepetidoNoEsArrastrable()
    {
        var r = Guardar("Regar", Hoy, rep: new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Wednesday]));
        var cut = Grilla(p => p.Add(c => c.AlMover, ((Guid Id, DateOnly Dia) _) => { }));

        Assert.NotEqual("true", cut.Find($"[data-evento='{r.Id}']").GetAttribute("draggable"));
    }

    [Fact]
    public void Grilla_VerMas_AvisaElDia()
    {
        for (var i = 0; i < 5; i++) Guardar($"Evento {i}", Hoy);
        DateOnly? visto = null;
        var cut = Grilla(p => p.Add(c => c.AlVerMas, (DateOnly d) => visto = d));

        cut.Find("[data-test='ver-mas-2026-12-09']").Click();

        Assert.Equal(Hoy, visto);
    }

    // ---- VistaSemana ----

    private IRenderedComponent<VistaSemana> Semana(Action<ComponentParameterCollectionBuilder<VistaSemana>>? extra = null) =>
        Render<VistaSemana>(p =>
        {
            p.Add(c => c.Desde, new DateOnly(2026, 12, 7))
             .Add(c => c.Hoy, Hoy)
             .Add(c => c.Recordatorios, Activos());
            extra?.Invoke(p);
        });

    [Fact]
    public void Semana_EncabezadoConHoyResaltado()
    {
        var cut = Semana();

        Assert.Equal(7, cut.FindAll(".cabecera-dia").Count);
        Assert.Equal("2026-12-09", cut.Find(".cabecera-dia.hoy").GetAttribute("data-dia"));
        Assert.Contains("Lun 7", cut.FindAll(".cabecera-dia")[0].TextContent);
    }

    [Fact]
    public void Semana_EventosEnSuFranja()
    {
        var madrugada = Guardar("Vuelo", new(2026, 12, 8), new(2, 0));
        var noche = Guardar("Pastilla", new(2026, 12, 10), new(23, 45));
        var todoElDia = Guardar("Feriado", new(2026, 12, 11));

        var cut = Semana();

        Assert.Single(cut.FindAll($".franja[data-dia='2026-12-08'][data-franja='0'] [data-evento='{madrugada.Id}']"));
        Assert.Single(cut.FindAll($".franja[data-dia='2026-12-10'][data-franja='23'] [data-evento='{noche.Id}']"));
        Assert.Single(cut.FindAll($".franja[data-dia='2026-12-11'][data-franja='todo'] [data-evento='{todoElDia.Id}']"));
        Assert.Contains("23:45 Pastilla", cut.Find($"[data-evento='{noche.Id}']").TextContent);
    }

    [Fact]
    public void Semana_ClickEnFranja_AvisaCrearConHora()
    {
        var creados = new List<(DateOnly, TimeOnly?)>();
        var cut = Semana(p => p.Add(c => c.AlCrear, ((DateOnly Dia, TimeOnly? Hora) x) => creados.Add(x)));

        cut.Find(".franja[data-dia='2026-12-10'][data-franja='15']").Click();
        cut.Find(".franja[data-dia='2026-12-10'][data-franja='todo']").Click();

        Assert.Equal([(new DateOnly(2026, 12, 10), (TimeOnly?)new TimeOnly(15, 0)), (new DateOnly(2026, 12, 10), (TimeOnly?)null)], creados);
    }

    [Fact]
    public void Semana_SoltarEnOtraFranja_AvisaMover()
    {
        var r = Guardar("Turno", Hoy, new(10, 30));
        (Guid, DateOnly, int?)? movido = null;
        var cut = Semana(p => p.Add(c => c.AlMover, ((Guid Id, DateOnly Dia, int? Franja) m) => movido = m));

        cut.Find($"[data-evento='{r.Id}']").DragStart();
        cut.Find(".franja[data-dia='2026-12-11'][data-franja='15']").Drop();

        Assert.Equal((r.Id, new DateOnly(2026, 12, 11), (int?)15), movido);
    }

    [Fact]
    public void Semana_SoltarEnLaMismaFranja_NoAvisa()
    {
        var r = Guardar("Turno", Hoy, new(10, 30));
        var avisos = 0;
        var cut = Semana(p => p.Add(c => c.AlMover, ((Guid Id, DateOnly Dia, int? Franja) _) => avisos++));

        cut.Find($"[data-evento='{r.Id}']").DragStart();
        cut.Find(".franja[data-dia='2026-12-09'][data-franja='10']").Drop();

        Assert.Equal(0, avisos);
    }

    // ---- Página ----

    private IRenderedComponent<Acordate.Pages.Calendario> Pagina(string? query = null)
    {
        if (query is not null) Services.GetRequiredService<NavigationManager>().NavigateTo($"calendario{query}");
        var cut = Render<Acordate.Pages.Calendario>();
        cut.WaitForElement("[data-test=titulo]");
        return cut;
    }

    private static string Titulo(IRenderedComponent<Acordate.Pages.Calendario> cut) => cut.Find("[data-test=titulo]").TextContent.Trim();

    [Fact]
    public void Pagina_ArrancaEnMesDeHoy()
    {
        var cut = Pagina();

        Assert.Equal("Diciembre 2026", Titulo(cut));
        Assert.Equal(31, cut.FindAll("[data-test=mes-2026-12] .celda").Count);
    }

    [Fact]
    public void Pagina_SiguienteYAnterior_YHoy()
    {
        var cut = Pagina();

        cut.Find("[data-test=siguiente]").Click();
        Assert.Equal("Enero 2027", Titulo(cut));
        cut.Find("[data-test=anterior]").Click();
        cut.Find("[data-test=anterior]").Click();
        Assert.Equal("Noviembre 2026", Titulo(cut));
        cut.Find("[data-test=hoy]").Click();
        Assert.Equal("Diciembre 2026", Titulo(cut));
    }

    [Fact]
    public void Pagina_QueryVistaSemanaYDia()
    {
        var cut = Pagina("?vista=semana&dia=2026-12-30");

        Assert.Equal("28 dic 2026 – 3 ene 2027", Titulo(cut));
        Assert.Equal(7, cut.FindAll(".cabecera-dia").Count);
    }

    [Fact]
    public void Pagina_QueryDiaInvalido_CaeEnHoy()
    {
        var cut = Pagina("?vista=cualquiera&dia=cualquiera");

        Assert.Equal("Diciembre 2026", Titulo(cut));
    }

    [Fact]
    public void Pagina_MostrarRutinas()
    {
        Guardar("Basura", null, new(8, 0), TipoRecordatorio.Rutina);
        var cut = Pagina();
        Assert.Empty(cut.FindAll(".evento"));

        cut.Find("input[data-test=mostrar-rutinas], [data-test=mostrar-rutinas] input").Change(true);

        cut.WaitForAssertion(() => Assert.Equal(31, cut.FindAll("[data-test=mes-2026-12] .evento").Count));
    }

    [Fact]
    public void Pagina_SoltarEnOtroDia_Reprograma()
    {
        var r = Guardar("Turno", Hoy, new(10, 30));
        var cut = Pagina();

        cut.Find($"[data-evento='{r.Id}']").DragStart();
        cut.Find(".celda[data-dia='2026-12-15']").Drop();

        cut.WaitForAssertion(() =>
            Assert.Single(cut.FindAll($".celda[data-dia='2026-12-15'] [data-evento='{r.Id}']")));
        var guardado = _repo.ObtenerAsync(r.Id).GetAwaiter().GetResult()!;
        Assert.Equal(new DateOnly(2026, 12, 15), guardado.Fecha);
        Assert.Equal(new TimeOnly(10, 30), guardado.Hora);
    }

    [Fact]
    public void Pagina_ClickEnDiaVacio_AbreNuevoConEsaFecha()
    {
        var cut = Pagina();

        cut.Find(".celda[data-dia='2026-12-15']").Click();

        _dialogos.WaitForAssertion(() =>
            Assert.Contains(_dialogos.FindAll(".mud-dialog input"), i => i.GetAttribute("value") == "15/12/2026"));
    }

    // ---- Eventos de Google ----

    private EventoExterno Externo(string titulo, DateTime inicio, DateTime? fin = null, bool todoElDia = false)
    {
        var e = ClienteGoogleFalso.Evento("principal@x", titulo, titulo, inicio, fin, todoElDia, "#9fe1e7");
        _cacheGoogle.GuardarAsync(e).GetAwaiter().GetResult();
        return e;
    }

    private IReadOnlyList<EventoExterno> Externos() => _cacheGoogle.ObtenerTodosAsync().GetAwaiter().GetResult();

    [Fact]
    public void Grilla_Externos_SeVenConSuColorYNoSonArrastrables()
    {
        var e = Externo("Dentista", new(2026, 12, 10, 15, 30, 0));
        var cut = Grilla(p => p.Add(c => c.Externos, Externos()).Add(c => c.AlMover, _ => { }));
        var chip = cut.Find($"[data-externo='{e.Id}']");
        Assert.Contains("#9fe1e7", chip.GetAttribute("style"));
        Assert.Equal("false", chip.GetAttribute("draggable"));
    }

    [Fact]
    public void Grilla_MasCuentaRecordatoriosYExternos()
    {
        Guardar("A", new DateOnly(2026, 12, 10));
        Guardar("B", new DateOnly(2026, 12, 10));
        Externo("C", new(2026, 12, 10, 9, 0, 0));
        Externo("D", new(2026, 12, 10, 11, 0, 0));
        var cut = Grilla(p => p.Add(c => c.Externos, Externos()));
        Assert.Contains("+1 más", cut.Find(".celda[data-dia='2026-12-10']").TextContent);
    }

    [Fact]
    public void Grilla_ClickEnExterno_LlamaAlAbrirExterno_NoAlAbrir()
    {
        var e = Externo("Dentista", new(2026, 12, 10, 15, 30, 0));
        EventoExterno? abierto = null;
        var abrir = 0;
        var cut = Grilla(p => p.Add(c => c.Externos, Externos())
            .Add(c => c.AlAbrirExterno, x => abierto = x)
            .Add(c => c.AlAbrir, _ => abrir++));
        cut.Find($"[data-externo='{e.Id}']").Click();
        Assert.Equal((e.Id, 0), (abierto?.Id ?? Guid.Empty, abrir));
    }

    [Fact]
    public void Semana_ExternoConHora_EnSuFranja()
    {
        var e = Externo("Dentista", new(2026, 12, 10, 15, 30, 0));
        var cut = Semana(p => p.Add(c => c.Externos, Externos()));
        var chip = cut.Find($"[data-externo='{e.Id}']");
        Assert.Equal("15", chip.ParentElement!.GetAttribute("data-franja"));
        Assert.Contains("15:30 Dentista", chip.TextContent);
    }

    [Fact]
    public void Pagina_DetalleExterno_CrearRecordatorio_PrellenaTituloFechaYHora()
    {
        _cfg.ActualizarAsync(c => c with { CalendariosGoogle = ["principal@x"] }).GetAwaiter().GetResult();
        var e = Externo("Dentista", new(2026, 12, 10, 15, 30, 0));
        var cut = Pagina();

        cut.WaitForElement($"[data-externo='{e.Id}']").Click();
        _dialogos.WaitForElement("[data-test=crear-desde-evento]").Click();

        _dialogos.WaitForAssertion(() =>
        {
            var valores = _dialogos.FindAll(".mud-dialog input").Select(i => i.GetAttribute("value")).ToList();
            Assert.Contains("Dentista", valores);
            Assert.Contains("10/12/2026", valores);
            Assert.Contains("15:30", valores);
        });
    }

    [Fact]
    public void Pagina_SesionDeGoogleVencida_AvisaYReconectaConUnClic()
    {
        _cfg.ActualizarAsync(c => c with { GoogleConectado = true, CalendariosGoogle = ["principal@x"] }).GetAwaiter().GetResult();
        _clienteGoogle.RespuestaToken = false;
        _google.IniciarAsync().GetAwaiter().GetResult();
        var cut = Pagina();

        _clienteGoogle.RespuestaToken = true;
        cut.WaitForElement("[data-test=aviso-google-reconectar]").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(EstadoGoogle.Conectado, _google.Estado);
            Assert.Empty(cut.FindAll("[data-test=aviso-google-reconectar]"));
        });
        Assert.Equal(1, _clienteGoogle.PedidosInteractivos);
    }

    // ---- Teclado (tanda D) ----

    private static string? Enfocable(IRenderedComponent<GrillaMes> cut) =>
        cut.FindAll(".celda[tabindex='0']").Select(c => c.GetAttribute("data-dia")).Single();

    [Fact]
    public void Mes_UnSoloDiaEnfocable_EsHoy()
    {
        var cut = Grilla();

        Assert.Equal("2026-12-09", Enfocable(cut));
        Assert.All(cut.FindAll(".celda").Where(c => c.GetAttribute("data-dia") != "2026-12-09"),
            c => Assert.Equal("-1", c.GetAttribute("tabindex")));
    }

    [Fact]
    public void Mes_SinHoyALaVista_EnfocaElPrimerDia()
    {
        var cut = Render<GrillaMes>(p => p
            .Add(c => c.Rango, AgendaCalendario.Rango(VistaCalendario.Mes, new DateOnly(2027, 1, 15), DayOfWeek.Monday))
            .Add(c => c.Hoy, Hoy));

        Assert.Equal("2027-01-01", Enfocable(cut));
    }

    [Fact]
    public void Flechas_MuevenElDia()
    {
        var cut = Grilla();

        cut.Find(".celda[data-dia='2026-12-09']").KeyDown("ArrowRight");
        Assert.Equal("2026-12-10", Enfocable(cut));

        cut.Find(".celda[data-dia='2026-12-10']").KeyDown("ArrowDown");
        Assert.Equal("2026-12-17", Enfocable(cut));

        cut.Find(".celda[data-dia='2026-12-17']").KeyDown("ArrowUp");
        cut.Find(".celda[data-dia='2026-12-10']").KeyDown("ArrowLeft");
        Assert.Equal("2026-12-09", Enfocable(cut));
    }

    [Fact]
    public void Flechas_EnElBorde_NoSeSale()
    {
        var cut = Grilla();
        cut.Find(".celda[data-dia='2026-12-09']").KeyDown("ArrowDown");
        cut.Find(".celda[data-dia='2026-12-16']").KeyDown("ArrowDown");
        cut.Find(".celda[data-dia='2026-12-23']").KeyDown("ArrowDown");
        cut.Find(".celda[data-dia='2026-12-30']").KeyDown("ArrowRight");

        cut.Find(".celda[data-dia='2026-12-31']").KeyDown("ArrowRight");
        cut.Find(".celda[data-dia='2026-12-31']").KeyDown("ArrowDown");

        Assert.Equal("2026-12-31", Enfocable(cut));
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void TeclaEnDia_Crea(string tecla)
    {
        DateOnly? creado = null;
        var cut = Grilla(p => p.Add(c => c.AlCrear, (DateOnly d) => creado = d));

        cut.Find(".celda[data-dia='2026-12-09']").KeyDown(tecla);

        Assert.Equal(Hoy, creado);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void TeclaEnChip_Abre(string tecla)
    {
        var r = Guardar("Turno", new DateOnly(2026, 12, 15));
        Guid? abierto = null;
        DateOnly? creado = null;
        var cut = Grilla(p => p.Add(c => c.AlAbrir, (Guid id) => abierto = id).Add(c => c.AlCrear, (DateOnly d) => creado = d));

        var chip = cut.Find($"[data-evento='{r.Id}']");
        Assert.Equal("0", chip.GetAttribute("tabindex"));
        Assert.Equal("button", chip.GetAttribute("role"));
        chip.KeyDown(tecla);

        Assert.Equal(r.Id, abierto);
        Assert.Null(creado);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void Semana_TeclaEnChip_Abre(string tecla)
    {
        var r = Guardar("Turno", new DateOnly(2026, 12, 9), new TimeOnly(10, 0));
        Guid? abierto = null;
        var cut = Semana(p => p.Add(c => c.AlAbrir, (Guid id) => abierto = id));

        var chip = cut.Find($"[data-evento='{r.Id}']");
        Assert.Equal("0", chip.GetAttribute("tabindex"));
        chip.KeyDown(tecla);

        Assert.Equal(r.Id, abierto);
    }

    // ---- Revisión de E2 ----

    [Fact]
    public async Task Semana_Con12Horas_LasFranjasTambien()
    {
        await _cfg.ActualizarAsync(c => c with { Formato24h = false });

        var etiquetas = Semana().FindAll(".etiqueta").Select(e => e.TextContent.Trim()).ToList();

        Assert.Contains("1:00 p. m.", etiquetas);
        Assert.Contains("12–6 a. m.", etiquetas);
        Assert.DoesNotContain("13:00", etiquetas);
    }

    // ---- Revisión de la tanda E3: arrastrar uno de varios días desde un día del medio ----

    [Fact]
    public void Grilla_VariosDias_ArrastrarDesdeElMedio_CorreLoMismo()
    {
        var r = Guardar("Viaje", new DateOnly(2026, 12, 17));
        r.FechaFin = new DateOnly(2026, 12, 20);
        (Guid, DateOnly)? movido = null;
        var cut = Grilla(p => p.Add(c => c.AlMover, ((Guid Id, DateOnly Dia) m) => movido = m));

        cut.Find($".celda[data-dia='2026-12-19'] [data-evento='{r.Id}']").DragStart();
        cut.Find(".celda[data-dia='2026-12-20']").Drop();

        Assert.Equal((r.Id, new DateOnly(2026, 12, 18)), movido);
    }

    // ---- Tanda E4, punto 25 ----

    [Fact]
    public void Imprimir_LlamaAImprimirLaVista()
    {
        JSInterop.SetupVoid("print");
        var cut = Pagina();

        cut.Find("[data-test=imprimir]").Click();

        Assert.Single(JSInterop.Invocations, i => i.Identifier == "print");
    }

    // ---- Tanda F3 ----

    [Fact]
    public void Semana_DeUnSoloDia()
    {
        var cut = Semana(p => p.Add(c => c.Dias, 1));

        Assert.Equal("2026-12-07", Assert.Single(cut.FindAll(".cabecera-dia")).GetAttribute("data-dia"));
        Assert.Empty(cut.FindAll(".franja[data-dia='2026-12-08']"));
    }

    [Fact]
    public void Pagina_Mes_SigueConLosMesesSiguientes()
    {
        var cut = Pagina();

        Assert.NotNull(cut.Find("[data-test=mes-2026-12]"));
        Assert.NotNull(cut.Find("[data-test=mes-2027-01]"));
        Assert.NotNull(cut.Find("[data-test=mes-2027-02]"));
        Assert.Empty(cut.FindAll("[data-test=mes-2027-03]"));

        cut.InvokeAsync(() => cut.Instance.CargarMas());

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-test=mes-2027-04]")));
    }

    [Fact]
    public void Pagina_TocarElTitulo_ElegirUnMes_MuestraSoloEseMes()
    {
        var cut = Pagina();

        cut.Find("[data-test=titulo]").Click();
        cut.Find("[data-test=anio-siguiente]").Click();
        cut.Find("[data-test=elegir-mes-3]").Click();

        Assert.Equal("Marzo 2027", Titulo(cut));
        Assert.Single(cut.FindAll("[data-test^=mes-20]"));
        Assert.NotNull(cut.Find("[data-test=mes-2027-03]"));
        Assert.Empty(cut.FindAll("[data-test=elegir-mes-3]"));   // el selector se cerró

        cut.Find("[data-test=ver-continuo]").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-test=mes-2027-04]")));
    }

    [Fact]
    public void Pagina_Mes_ArrastrarAlMesSiguiente_Reprograma()
    {
        // Tanda F3: con los meses seguidos se puede soltar en otra grilla.
        var r = Guardar("Turno", new DateOnly(2026, 12, 30), new(10, 30));
        var cut = Pagina();

        cut.Find($"[data-evento='{r.Id}']").DragStart();
        cut.Find("[data-test=mes-2027-01] .celda[data-dia='2027-01-02']").Drop();

        cut.WaitForAssertion(() => Assert.Equal(new DateOnly(2027, 1, 2), _repo.ObtenerAsync(r.Id).GetAwaiter().GetResult()!.Fecha));
    }

    [Fact]
    public void Pagina_TituloAbreElSelectorComoDialogo()
    {
        var cut = Pagina();
        var titulo = cut.Find("[data-test=titulo]");

        Assert.Equal("dialog", titulo.GetAttribute("aria-haspopup"));
        Assert.Equal("Diciembre 2026", titulo.TextContent.Trim());   // la flechita no es parte del nombre
        titulo.Click();
        cut.Find(".titulo-con-selector").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

        Assert.Empty(cut.FindAll("[data-test=selector-mes]"));
    }

    // ---- Celular: la semana se ve de a tres días ----

    [Fact]
    public void Calendario_Celular_SemanaDeTresDias()
    {
        ((Acordate.Tests.Fakes.PantallaFija)Services.GetRequiredService<IPantalla>()).Cambiar(true);
        var cut = Pagina("?vista=semana&dia=2026-12-09");

        Assert.Equal(["2026-12-09", "2026-12-10", "2026-12-11"], cut.FindAll(".cabecera-dia").Select(e => e.GetAttribute("data-dia")).ToList());
        Assert.Equal("9 – 11 dic 2026", Titulo(cut));

        cut.Find("[data-test=siguiente]").Click();

        Assert.Equal("2026-12-12", cut.Find(".cabecera-dia").GetAttribute("data-dia"));
        Assert.Equal("12 – 14 dic 2026", Titulo(cut));
    }

    // ---- Celular: el mes compacto, con puntos ----

    [Fact]
    public void Compacta_MuestraPuntosEnVezDeTitulos()
    {
        Guardar("Dentista", Hoy);
        var cut = Grilla(p => p.Add(c => c.Compacta, true));

        var celda = cut.Find("[data-dia='2026-12-09']");
        Assert.Single(celda.QuerySelectorAll(".punto"));
        Assert.DoesNotContain("Dentista", celda.TextContent);
        Assert.Empty(cut.FindAll(".evento"));
    }

    [Fact]
    public void Compacta_ConMuchos_MuestraTresPuntosYMas()
    {
        for (var i = 0; i < 5; i++) Guardar($"Cosa {i}", Hoy);
        var cut = Grilla(p => p.Add(c => c.Compacta, true));

        var celda = cut.Find("[data-dia='2026-12-09']");
        Assert.Equal(3, celda.QuerySelectorAll(".punto").Length);
        Assert.Equal("+", celda.QuerySelector(".mas-puntos")!.TextContent.Trim());
    }

    [Fact]
    public void Compacta_EnterEnDia_VeElDia()
    {
        DateOnly? visto = null, creado = null;
        var cut = Grilla(p => p.Add(c => c.Compacta, true)
            .Add(c => c.AlVerMas, (DateOnly d) => visto = d)
            .Add(c => c.AlCrear, (DateOnly d) => creado = d));

        cut.Find("[data-dia='2026-12-15']").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(new DateOnly(2026, 12, 15), visto);
        Assert.Null(creado);
    }

    [Fact]
    public void Compacta_LaCeldaDiceCuantasCosasTiene()
    {
        Guardar("Dentista", Hoy);
        Guardar("Médico", Hoy);
        var cut = Grilla(p => p.Add(c => c.Compacta, true));

        Assert.EndsWith(", 2 cosas", cut.Find("[data-dia='2026-12-09']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Compacta_TocarDia_VeElDia()
    {
        DateOnly? visto = null, creado = null;
        var cut = Grilla(p => p.Add(c => c.Compacta, true)
            .Add(c => c.AlVerMas, (DateOnly d) => visto = d)
            .Add(c => c.AlCrear, (DateOnly d) => creado = d));

        cut.Find("[data-dia='2026-12-15']").Click();

        Assert.Equal(new DateOnly(2026, 12, 15), visto);
        Assert.Null(creado);
    }
}
