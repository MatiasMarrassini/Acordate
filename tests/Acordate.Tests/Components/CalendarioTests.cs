using Acordate.Components.Calendario;
using Acordate.Models;
using Acordate.Services;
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

    public CalendarioTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svc = new RecordatoriosService(_repo, _cfg, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(_svc);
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
}
