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

    private IRenderedComponent<CalendarioInicio> Calendario(VistaInicio vista, Action<Guid>? alAbrir = null) =>
        Render<CalendarioInicio>(p => p
            .Add(c => c.Vista, vista)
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
}
