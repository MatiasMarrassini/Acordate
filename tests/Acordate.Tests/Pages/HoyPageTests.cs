using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;
using HoyPage = Acordate.Pages.Hoy;

namespace Acordate.Tests.Pages;

public class HoyPageTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly AlmacenTodoControlado _almacenTodo = new(new AlmacenTodoEnMemoria());

    public HoyPageTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Services.AddSingleton(new TodoHoyService(_almacenTodo, new CanalTodoFalso(),
            new NotasService(new RepositorioEnMemoria<Nota>(), tiempo), tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Render<MudPopoverProvider>();
        Render<MudDialogProvider>();
    }

    private void Guardar(string titulo, int dia, int? hora = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, titulo, Ahora);
        r.Fecha = new DateOnly(2026, 12, dia);
        r.Hora = hora is { } h ? new TimeOnly(h, 0) : null;
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
    }

    [Fact]
    public void MuestraCadaSeccion()
    {
        Guardar("Banco", 8);
        Guardar("Dentista", 9, 18);
        Guardar("Cumple", 9);
        Guardar("Viaje", 11);

        var cut = Render<HoyPage>();

        cut.WaitForAssertion(() => Assert.Contains("Banco", cut.Find("[data-test=hoy-atrasados]").TextContent));
        // Tanda F3: el día dividido por horas, con «Todo el día» arriba.
        Assert.Contains("Dentista", cut.Find(".franja[data-dia='2026-12-09'][data-franja='18']").TextContent);
        Assert.Contains("Cumple", cut.Find(".franja[data-dia='2026-12-09'][data-franja='todo']").TextContent);
        Assert.Single(cut.FindAll(".cabecera-dia"));
        // Lo que viene más adelante va solo en «Lo importante», no en el día.
        Assert.DoesNotContain("Viaje", cut.Find("[data-test=hoy-dia]").TextContent);
    }

    [Fact]
    public void SinNada_LoDice()
    {
        var cut = Render<HoyPage>();
        Assert.Contains("No tenés nada para hoy", cut.Markup);
    }

    [Fact]
    public void RepetidoAtrasado_SoloApareceEnAtrasado()
    {
        // Tanda F3: lo que se repite y quedó atrasado va en «Atrasado», no también en la grilla del día.
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Regar", Ahora);
        r.Fecha = new DateOnly(2026, 12, 8);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        _repo.GuardarAsync(r).GetAwaiter().GetResult();

        var cut = Render<HoyPage>();

        cut.WaitForAssertion(() => Assert.Contains("Regar", cut.Find("[data-test=hoy-atrasados]").TextContent));
        Assert.DoesNotContain("Regar", cut.Find("[data-test=hoy-dia]").TextContent);
    }

    [Fact]
    public void MuestraLaColumnaDerecha()
    {
        var cut = Render<HoyPage>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-test=panel-todo]")));
        Assert.NotEmpty(cut.FindAll("[data-test=panel-importante]"));
    }

    [Fact]
    public void Importante_SeparaHoyYSiguientes()
    {
        Guardar("Dentista", 9, 18);
        Guardar("Viaje", 12);

        var cut = Render<HoyPage>();

        cut.WaitForAssertion(() => Assert.Contains("Dentista", cut.Find("[data-test=importante-hoy]").TextContent));
        Assert.DoesNotContain("Viaje", cut.Find("[data-test=importante-hoy]").TextContent);
        Assert.Contains("Viaje", cut.Find("[data-test=importante-siguientes]").TextContent);
        Assert.DoesNotContain("Dentista", cut.Find("[data-test=importante-siguientes]").TextContent);
    }

    [Fact]
    public void Importante_SinNadaHoy_IgualMuestraHoy()
    {
        Guardar("Viaje", 12);

        var cut = Render<HoyPage>();

        cut.WaitForAssertion(() => Assert.Contains("Viaje", cut.Find("[data-test=importante-siguientes]").TextContent));
        Assert.Contains("Nada importante para hoy", cut.Find("[data-test=importante-hoy]").TextContent);
    }

    [Fact]
    public void SiFallaElToDo_LoDemasSeVeIgual()
    {
        _almacenTodo.Fallar = true;
        Guardar("Banco", 8);

        var cut = Render<HoyPage>();

        cut.WaitForAssertion(() => Assert.Contains("Banco", cut.Find("[data-test=hoy-atrasados]").TextContent));
    }
}
