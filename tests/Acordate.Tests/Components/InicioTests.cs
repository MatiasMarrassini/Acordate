using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Components.Calendario;
using Acordate.Components.Inicio;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class InicioTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);   // miércoles
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly RecordatoriosService _svc;
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public InicioTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svc = new RecordatoriosService(_repo, _cfg, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(_tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo));
        Services.AddSingleton(_cfg);
        Services.AddSingleton(_svc);
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private Recordatorio Guardar(string titulo, DateOnly? fecha, TipoRecordatorio tipo = TipoRecordatorio.General,
        Importancia imp = Importancia.Media, TimeOnly? hora = null, Repeticion? rep = null)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, Ahora);
        r.Fecha = fecha;
        r.Importancia = imp;
        r.Hora = hora;
        if (rep is not null) r.Repeticion = rep;
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    private IRenderedComponent<GrillaMes> Calendario(VistaInicio vista, Action<Guid>? alAbrir = null) =>
        Render<GrillaMes>(p => p
            .Add(c => c.Rango, AgendaInicio.Rango(vista, Hoy, DayOfWeek.Monday))
            .Add(c => c.Hoy, Hoy)
            .Add(c => c.PrimerDia, DayOfWeek.Monday)
            .Add(c => c.Recordatorios, _repo.ObtenerTodosAsync().GetAwaiter().GetResult())
            .Add(c => c.AlAbrir, alAbrir ?? (_ => { })));

    // ---- Calendario ----

    [Fact]
    public void Calendario_DosSemanas_14CeldasYHoyResaltado()
    {
        var cut = Calendario(VistaInicio.DosSemanas);

        Assert.Equal(14, cut.FindAll(".celda").Count);
        Assert.Equal("2026-12-09", cut.Find(".celda.hoy").GetAttribute("data-dia"));
    }

    [Fact]
    public void Calendario_MesConLunes_CeldasVaciasAntesDelUno()
    {
        var cut = Calendario(VistaInicio.Mes);

        Assert.Single(cut.FindAll(".celda-vacia"));
        Assert.Equal(31, cut.FindAll(".celda").Count);
        Assert.Equal("Lun", cut.FindAll(".dia-semana")[0].TextContent.Trim());
    }

    [Fact]
    public void Calendario_MasDeTresEventos_MuestraMas()
    {
        for (var i = 0; i < 5; i++) Guardar($"Evento {i}", Hoy);

        var cut = Calendario(VistaInicio.DosSemanas);

        var celda = cut.Find(".celda.hoy");
        Assert.Equal(3, celda.QuerySelectorAll(".evento").Length);
        Assert.Contains("+2 más", celda.TextContent);
    }

    [Fact]
    public void Calendario_ClickEnEvento_AvisaElId()
    {
        var r = Guardar("Turno médico", new(2026, 12, 16));
        Guid? abierto = null;

        var cut = Calendario(VistaInicio.DosSemanas, id => abierto = id);
        cut.Find($"[data-evento='{r.Id}']").Click();

        Assert.Equal(r.Id, abierto);
    }

    // ---- Paneles ----

    private IReadOnlyList<Recordatorio> Activos() => _svc.ObtenerActivosAsync().GetAwaiter().GetResult();

    [Fact]
    public void Importante_MasDeSeis_MuestraSeisYVerTodos()
    {
        for (var i = 0; i < 8; i++) Guardar($"Cosa {i}", Hoy.AddDays(i));

        var cut = Render<PanelImportante>(p => p.Add(c => c.Recordatorios, Activos()).Add(c => c.Hoy, Hoy));

        Assert.Equal(6, cut.FindAll("[data-importante]").Count);
        Assert.Equal("recordatorios", cut.Find("[data-test=ver-todos]").GetAttribute("href"));
    }

    [Fact]
    public void Importante_Vacio_MuestraMensaje()
    {
        var cut = Render<PanelImportante>(p => p.Add(c => c.Recordatorios, Activos()).Add(c => c.Hoy, Hoy));

        Assert.Contains("Nada urgente por ahora", cut.Markup);
        Assert.Empty(cut.FindAll("[data-test=ver-todos]"));
    }

    [Fact]
    public void RutinaHoy_Tildar_GuardaHechoSoloPorHoy()
    {
        var r = Guardar("Sacar la basura", null, TipoRecordatorio.Rutina, hora: new(8, 0));
        var cut = Render<PanelRutinaHoy>(p => p.Add(c => c.Recordatorios, Activos()).Add(c => c.Hoy, Hoy));

        cut.Find($"[data-test=tildar-{r.Id}]").Click();

        cut.WaitForAssertion(() => Assert.Equal([Hoy], _repo.ObtenerAsync(r.Id).GetAwaiter().GetResult()!.DiasCompletados));
        cut.Render(p => p.Add(c => c.Recordatorios, Activos()));
        Assert.Contains("hecha", cut.Find($"[data-rutina-hoy='{r.Id}'] .rutina-titulo").ClassName);
    }

    [Fact]
    public void RutinaHoy_SemanalQueNoTocaHoy_NoAparece()
    {
        Guardar("Los jueves", null, TipoRecordatorio.Rutina, hora: new(9, 0),
                rep: new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Thursday]));

        var cut = Render<PanelRutinaHoy>(p => p.Add(c => c.Recordatorios, Activos()).Add(c => c.Hoy, Hoy));

        Assert.Empty(cut.FindAll("[data-rutina-hoy]"));
        Assert.Contains("No tenés rutinas para hoy.", cut.Markup);
    }

    // ---- Página ----

    [Fact]
    public async Task Inicio_ArrancaEnLaVistaDeLaConfiguracion()
    {
        await _cfg.ActualizarAsync(c => c with { VistaInicio = VistaInicio.Mes });

        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForAssertion(() => Assert.Equal(31, cut.FindAll(".celda").Count));
    }

    [Fact]
    public void Inicio_SelectorCambiaLaVistaSinTocarLaConfiguracion()
    {
        var cut = Render<Acordate.Pages.Inicio>();
        cut.WaitForAssertion(() => Assert.Equal(7, cut.FindAll(".cabecera-dia").Count));

        cut.Find("[data-test=ver-mes]").Click();

        Assert.Equal(31, cut.FindAll(".celda").Count);
        Assert.Equal("true", cut.Find("[data-test=ver-mes]").GetAttribute("aria-pressed"));
        Assert.Equal(VistaInicio.Semana, _cfg.Actual.VistaInicio);
    }

    [Fact]
    public void Inicio_ClickEnEvento_AbreElDetalle()
    {
        var r = Guardar("Turno médico", new(2026, 12, 11));
        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForElement($"[data-evento='{r.Id}']").Click();

        _dialogos.WaitForAssertion(() =>
            Assert.Equal("Turno médico", _dialogos.Find("[data-test=ver-recordatorio] .titulo").TextContent.Trim()));
    }

    [Fact]
    public async Task Inicio_AlCrearUnRecordatorio_AparecenSuChipYSuCardSinRecargar()
    {
        var cut = Render<Acordate.Pages.Inicio>();
        cut.WaitForAssertion(() => Assert.Equal(7, cut.FindAll(".cabecera-dia").Count));

        var nuevo = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Turno dentista", Ahora);
        nuevo.Fecha = new DateOnly(2026, 12, 11);
        await cut.InvokeAsync(() => _svc.CrearAsync(nuevo));

        cut.WaitForAssertion(() =>
        {
            Assert.Single(cut.FindAll($"[data-evento='{nuevo.Id}']"));
            Assert.Single(cut.FindAll($"[data-importante='{nuevo.Id}']"));
        });
    }

    [Fact]
    public async Task Inicio_VerMas_NavegaALaSemanaDeEseDia()
    {
        // «+N más» es de la vista Mes.
        await _cfg.ActualizarAsync(c => c with { VistaInicio = VistaInicio.Mes });
        for (var i = 0; i < 5; i++) Guardar($"Evento {i}", Hoy);
        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForElement("[data-test='ver-mas-2026-12-09']").Click();

        Assert.EndsWith("calendario?vista=semana&dia=2026-12-09", Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri);
    }

    [Fact]
    public void Inicio_AlPasarLaMedianoche_MueveHoyYRutinaDeHoy()
    {
        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 9, 23, 59, 0, TimeSpan.Zero));
        var jueves = Guardar("Los jueves", null, TipoRecordatorio.Rutina, hora: new(9, 0),
                             rep: new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Thursday]));
        var cut = Render<Acordate.Pages.Inicio>();
        cut.WaitForAssertion(() => Assert.Equal("2026-12-09", cut.Find(".cabecera-dia.hoy").GetAttribute("data-dia")));
        Assert.Empty(cut.FindAll("[data-rutina-hoy]"));

        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 10, 0, 1, 0, TimeSpan.Zero));
        _svc.AvisarCambioDeDia();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("2026-12-10", cut.Find(".cabecera-dia.hoy").GetAttribute("data-dia"));
            Assert.Single(cut.FindAll($"[data-rutina-hoy='{jueves.Id}']"));
        });
    }
    [Fact]
    public async Task Pagina_TocarUnDia_AbreUnRecordatorioNuevoEnEseDia()
    {
        var cut = Render<Acordate.Pages.Inicio>();

        cut.Find(".franja[data-dia='2026-12-11'][data-franja='todo']").Click();
        _dialogos.WaitForElement("input[data-test=titulo]").Change("Turno dentista");
        _dialogos.Find("[data-test=guardar]").Click();

        _dialogos.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().GetAwaiter().GetResult()));
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal("Turno dentista", r.Titulo);
        Assert.Equal(new DateOnly(2026, 12, 11), r.Fecha);
    }

    // ---- Tanda F3 ----

    [Fact]
    public async Task Inicio_Semana_TocarUnaHora_CreaEnEseDiaYHora()
    {
        var cut = Render<Acordate.Pages.Inicio>();

        cut.Find(".franja[data-dia='2026-12-10'][data-franja='15']").Click();
        _dialogos.WaitForElement("input[data-test=titulo]").Change("Clase de inglés");
        _dialogos.Find("[data-test=guardar]").Click();

        _dialogos.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().GetAwaiter().GetResult()));
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(new DateOnly(2026, 12, 10), r.Fecha);
        Assert.Equal(new TimeOnly(15, 0), r.Hora);
    }

    [Fact]
    public void Inicio_NoTieneLaVistaDeDosSemanas()
    {
        var cut = Render<Acordate.Pages.Inicio>();

        Assert.Empty(cut.FindAll("[data-test=ver-dos-semanas]"));
        Assert.NotNull(cut.Find("[data-test=ver-semana]"));
    }

    [Fact]
    public async Task Inicio_ConfiguracionVieja_DosSemanas_MuestraLaSemana()
    {
        await _cfg.ActualizarAsync(c => c with { VistaInicio = VistaInicio.DosSemanas });

        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForAssertion(() => Assert.Equal(7, cut.FindAll(".cabecera-dia").Count));
    }

    // ---- Celular: la semana se ve de a tres días ----

    private Acordate.Tests.Fakes.PantallaFija Pantalla => (Acordate.Tests.Fakes.PantallaFija)Services.GetRequiredService<IPantalla>();

    private static IReadOnlyList<string?> Dias(IRenderedComponent<Acordate.Pages.Inicio> cut) =>
        cut.FindAll(".cabecera-dia").Select(e => e.GetAttribute("data-dia")).ToList();

    [Fact]
    public void Inicio_Celular_MuestraTresDiasDesdeHoy()
    {
        Pantalla.Cambiar(true);
        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForAssertion(() => Assert.Equal(["2026-12-09", "2026-12-10", "2026-12-11"], Dias(cut)));
    }

    [Fact]
    public void Inicio_Celular_SiguientesYAnteriores_MuevenTresDias()
    {
        Pantalla.Cambiar(true);
        var cut = Render<Acordate.Pages.Inicio>();
        cut.WaitForAssertion(() => Assert.Equal(3, Dias(cut).Count));

        cut.Find("[data-test=dias-siguientes]").Click();
        Assert.Equal("2026-12-12", Dias(cut)[0]);

        cut.Find("[data-test=dias-anteriores]").Click();
        cut.Find("[data-test=dias-anteriores]").Click();
        Assert.Equal("2026-12-06", Dias(cut)[0]);
    }

    [Fact]
    public void Inicio_AlCambiarDePantalla_VuelveAHoy()
    {
        Pantalla.Cambiar(true);
        var cut = Render<Acordate.Pages.Inicio>();
        cut.WaitForAssertion(() => Assert.Equal(3, Dias(cut).Count));
        cut.Find("[data-test=dias-siguientes]").Click();

        cut.InvokeAsync(() => Pantalla.Cambiar(false));
        cut.InvokeAsync(() => Pantalla.Cambiar(true));

        cut.WaitForAssertion(() => Assert.Equal("2026-12-09", Dias(cut)[0]));
    }

    [Fact]
    public void Inicio_Compu_SiguenSieteDiasSinFlechas()
    {
        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForAssertion(() => Assert.Equal(7, Dias(cut).Count));
        Assert.Empty(cut.FindAll("[data-test=dias-siguientes]"));
    }

    // ---- Constancia: cuadro de rachas ----

    private Recordatorio RutinaDiaria(string titulo, bool enInicio)
    {
        var r = Guardar(titulo, new DateOnly(2026, 12, 1), TipoRecordatorio.Rutina, rep: new Repeticion(FrecuenciaRepeticion.Diaria));
        r.RachaEnInicio = enInicio;
        r.DiasCompletados.Add(Hoy.AddDays(-1));
        r.DiasCompletados.Add(Hoy.AddDays(-2));
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    [Fact]
    public void Inicio_SinRachasMarcadas_NoMuestraElCuadro()
    {
        RutinaDiaria("Gimnasio", enInicio: false);

        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-rutina-hoy]")));
        Assert.Empty(cut.FindAll("[data-test=panel-rachas]"));
    }

    [Fact]
    public void Inicio_RachaMarcada_MuestraFilaConSieteDias()
    {
        var r = RutinaDiaria("Gimnasio", enInicio: true);
        RutinaDiaria("Leer", enInicio: false);

        var cut = Render<Acordate.Pages.Inicio>();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-racha-inicio]")));
        var fila = cut.Find($"[data-racha-inicio='{r.Id}']");
        Assert.Contains("Gimnasio", fila.TextContent);
        Assert.Contains("🔥 2", fila.TextContent);
        Assert.Equal(7, fila.QuerySelectorAll(".punto").Length);
        Assert.Equal("constancia", cut.Find("[data-test=panel-rachas] h2 a").GetAttribute("href"));
    }

    [Fact]
    public void Inicio_TocarFilaRacha_AbreDetalle()
    {
        var r = RutinaDiaria("Gimnasio", enInicio: true);
        var cut = Render<Acordate.Pages.Inicio>();
        cut.WaitForAssertion(() => cut.Find($"[data-racha-inicio='{r.Id}']"));

        cut.Find($"[data-racha-inicio='{r.Id}']").Click();

        _dialogos.WaitForAssertion(() => Assert.Equal("Racha actual 2 · Mejor 2", _dialogos.Find("[data-test=det-racha]").TextContent.Trim()));
    }

    [Fact]
    public void RutinaHoy_TildarNoAbreElRecordatorio()
    {
        var r = Guardar("Sacar la basura", null, TipoRecordatorio.Rutina, hora: new(8, 0));
        var abierto = false;
        var cut = Render<PanelRutinaHoy>(p => p.Add(c => c.Recordatorios, Activos()).Add(c => c.Hoy, Hoy)
            .Add(c => c.AlAbrir, (Guid _) => abierto = true));

        var check = cut.Find($"[data-test=tildar-{r.Id}]");
        Assert.Equal("checkbox", check.GetAttribute("role"));
        check.Click();

        Assert.False(abierto);
    }
}
