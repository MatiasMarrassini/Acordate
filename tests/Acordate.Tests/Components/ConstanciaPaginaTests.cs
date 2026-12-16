using Acordate.Components.Seguimiento;
using Acordate.Layout;
using Acordate.Models;
using Acordate.Pages;
using Acordate.Services;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class ConstanciaPaginaTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 16, 10, 0, 0);   // miércoles
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly RecordatoriosService _svc;
    protected readonly IRenderedComponent<MudDialogProvider> Dialogos;

    public ConstanciaPaginaTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svc = new RecordatoriosService(_repo, _cfg, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(_svc);
        Render<MudPopoverProvider>();
        Dialogos = Render<MudDialogProvider>();
    }

    protected Recordatorio Rutina(string titulo, DateOnly inicio, bool archivada = false, params DateOnly[] hechos)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, titulo, inicio.ToDateTime(TimeOnly.MinValue));
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        r.Fecha = inicio;
        r.Archivado = archivada;
        foreach (var d in hechos) r.DiasCompletados.Add(d);
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    private IRenderedComponent<GrillaAnio> Grilla(Recordatorio r, DayOfWeek primerDia) =>
        Render<GrillaAnio>(p => p
            .Add(c => c.Rutina, r)
            .Add(c => c.Periodo, Constancia.UltimosDoceMeses(Hoy))
            .Add(c => c.Hoy, Hoy)
            .Add(c => c.PrimerDia, primerDia));

    [Fact]
    public void Constancia_MuestraUnaTarjetaPorRutinaActiva()
    {
        Rutina("Gimnasio", new DateOnly(2026, 11, 1));
        Rutina("Leer 30 min", new DateOnly(2026, 11, 1));
        Rutina("Vieja", new DateOnly(2026, 11, 1), archivada: true);

        var cut = Render<PaginaConstancia>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-tarjeta-constancia]").Count));
    }

    [Fact]
    public void Grilla_MarcaHechoYNoHecho()
    {
        var r = Rutina("Gimnasio", new DateOnly(2026, 12, 1), hechos: new DateOnly(2026, 12, 15));

        var cut = Grilla(r, DayOfWeek.Monday);

        Assert.Contains("hecho", cut.Find("rect[data-dia='2026-12-15']").ClassList);
        Assert.Contains("no-hecho", cut.Find("rect[data-dia='2026-12-14']").ClassList);
        Assert.Contains("lunes 14 de diciembre · no se hizo", cut.Find("rect[data-dia='2026-12-14'] title").TextContent);
        Assert.Equal("Gimnasio: hecha 1 de 15 veces en los últimos 12 meses", cut.Find("svg").GetAttribute("aria-label"));
    }

    [Fact]
    public void Grilla_PrimerDiaDomingo_FilasEmpiezanEnDomingo()
    {
        var r = Rutina("Gimnasio", new DateOnly(2026, 12, 1));

        var cut = Grilla(r, DayOfWeek.Sunday);

        var domingo = cut.Find("rect[data-dia='2026-12-13']");
        var lunes = cut.Find("rect[data-dia='2026-12-14']");
        Assert.Equal(domingo.GetAttribute("x"), lunes.GetAttribute("x"));
        Assert.True(double.Parse(domingo.GetAttribute("y")!, System.Globalization.CultureInfo.InvariantCulture)
                    < double.Parse(lunes.GetAttribute("y")!, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Constancia_ElegirAnio_CambiaElPeriodo()
    {
        Rutina("Gimnasio", new DateOnly(2025, 6, 1));
        var cut = Render<PaginaConstancia>();
        cut.WaitForAssertion(() => Assert.Equal("2025", cut.Find("[data-test=periodo-1]").TextContent.Trim()));

        cut.Find("[data-test=periodo-1]").Click();

        cut.WaitForAssertion(() => Assert.EndsWith("en 2025", cut.Find("[data-tarjeta-constancia] svg").GetAttribute("aria-label")));
        Assert.Equal("true", cut.Find("[data-test=periodo-1]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Constancia_Celular_GrillaCompacta()
    {
        ((PantallaFija)Services.GetRequiredService<IPantalla>()).Cambiar(true);
        Rutina("Gimnasio", new DateOnly(2026, 11, 1));

        var cut = Render<PaginaConstancia>();

        cut.WaitForAssertion(() => Assert.Contains("compacta", cut.Find("[data-tarjeta-constancia] svg").ClassList));
    }

    [Fact]
    public void Constancia_SinRutinas_InvitaACrear()
    {
        var cut = Render<PaginaConstancia>();

        cut.WaitForAssertion(() => Assert.Equal("recordatorios", cut.Find("[data-test=crear-rutina]").GetAttribute("href")));
    }

    [Fact]
    public void NavItems_IncluyeConstanciaDespuesDeHoy()
    {
        var claves = NavItems.Principales.Select(n => n.Clave).ToList();
        Assert.Equal(claves.IndexOf("hoy") + 1, claves.IndexOf("constancia"));
        Assert.Equal("constancia", NavItems.Principales.Single(n => n.Clave == "constancia").Ruta);
    }

    // ---- Detalle ----

    [Fact]
    public void Detalle_TocarTarjeta_AbreConEstadisticas()
    {
        var r = Rutina("Gimnasio", new DateOnly(2026, 12, 1), hechos: [.. Enumerable.Range(1, 10).Select(d => new DateOnly(2026, 12, d))]);
        var cut = Render<PaginaConstancia>();
        cut.WaitForAssertion(() => cut.Find("[data-tarjeta-constancia]"));

        cut.Find("[data-tarjeta-constancia]").Click();

        Dialogos.WaitForAssertion(() => Assert.Equal("Racha actual 0 · Mejor 10", Dialogos.Find("[data-test=det-racha]").TextContent.Trim()));
        Assert.Equal("67 % cumplido", Dialogos.Find("[data-test=det-porcentaje]").TextContent.Trim());
        Assert.Equal("10 veces en el período · 10 en total", Dialogos.Find("[data-test=det-hechas]").TextContent.Trim());
        Assert.Equal("Mejor mes: diciembre 2026 (67 %)", Dialogos.Find("[data-test=det-mejor-mes]").TextContent.Trim());
        Assert.Equal("4,4 por semana", Dialogos.Find("[data-test=det-promedio]").TextContent.Trim());
        Assert.Equal(7, Dialogos.FindAll("[data-test=det-dias-semana] [data-dia-semana]").Count);
        Assert.Equal("Desde el 1 de diciembre de 2026", Dialogos.Find("[data-test=det-desde]").TextContent.Trim());
        Assert.Contains("Gimnasio", Dialogos.Find(".mud-dialog-title").TextContent);
    }

    [Fact]
    public void Detalle_SinMejorMes_NoMuestraEseRenglon()
    {
        Rutina("Leer", new DateOnly(2026, 12, 15));
        var cut = Render<PaginaConstancia>();
        cut.WaitForAssertion(() => cut.Find("[data-tarjeta-constancia]"));

        cut.Find("[data-tarjeta-constancia]").Click();

        Dialogos.WaitForAssertion(() => Dialogos.Find("[data-test=det-racha]"));
        Assert.Empty(Dialogos.FindAll("[data-test=det-mejor-mes]"));
    }

    [Fact]
    public void Detalle_EnterEnTarjeta_Abre()
    {
        Rutina("Leer", new DateOnly(2026, 12, 1));
        var cut = Render<PaginaConstancia>();
        cut.WaitForAssertion(() => cut.Find("[data-tarjeta-constancia]"));

        cut.Find("[data-tarjeta-constancia]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        Dialogos.WaitForAssertion(() => Dialogos.Find("[data-test=det-racha]"));
    }
}
