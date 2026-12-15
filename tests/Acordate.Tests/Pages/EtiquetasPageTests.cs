using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;
using EtiquetasPage = Acordate.Pages.Etiquetas;

namespace Acordate.Tests.Pages;

public class EtiquetasPageTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly EtiquetasService _svc;

    public EtiquetasPageTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_recordatorios, cfg, tiempo));
        Services.AddSingleton(new NotasService(_notas, tiempo));
        _svc = Services.GetRequiredService<EtiquetasService>();
        Render<MudPopoverProvider>();
        Render<MudDialogProvider>();
    }

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private Etiqueta Tag(string nombre) => _svc.ObtenerOCrearAsync(nombre).GetAwaiter().GetResult()!;

    private void Recordatorio(string titulo, Guid? etiqueta, bool archivado = false)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, titulo, Ahora);
        r.Fecha = new DateOnly(2026, 12, 11);
        r.Archivado = archivado;
        if (etiqueta is { } id) r.Etiquetas = [id];
        _recordatorios.GuardarAsync(r).GetAwaiter().GetResult();
    }

    private void Nota(string titulo, Guid? etiqueta) =>
        _notas.GuardarAsync(new Nota { Id = Guid.NewGuid(), Titulo = titulo, Etiquetas = etiqueta is { } id ? [id] : [] }).GetAwaiter().GetResult();

    [Fact]
    public void SinEtiquetas_Explica()
    {
        var cut = Render<EtiquetasPage>();

        Assert.Contains("Todavía no tenés etiquetas", cut.Markup);
    }

    [Fact]
    public void SinElegir_MuestraLosTagsConSuCantidad()
    {
        var facu = Tag("Facultad");
        Tag("Casa");
        Recordatorio("Examen", facu.Id);
        Nota("Capítulo 3", facu.Id);

        var cut = Render<EtiquetasPage>();

        Assert.Contains("2", cut.Find("[data-test=elegir-Facultad]").TextContent);
        Assert.Contains("0", cut.Find("[data-test=elegir-Casa]").TextContent);
        Assert.Empty(cut.FindAll("[data-test=seccion-recordatorios]"));
        cut.Find("[data-test=elegir-Facultad]").Click();
        Assert.EndsWith($"etiquetas?id={facu.Id}", Nav.Uri);
    }

    [Fact]
    public void Elegir_MuestraSoloLoDelTag()
    {
        var facu = Tag("Facultad");
        var casa = Tag("Casa");
        Recordatorio("Examen", facu.Id);
        Recordatorio("Banco", null);
        Nota("Capítulo 3", facu.Id);
        Nota("Recetas", casa.Id);
        Nav.NavigateTo($"etiquetas?id={facu.Id}");

        var cut = Render<EtiquetasPage>();

        cut.WaitForAssertion(() => Assert.Contains("Examen", cut.Find("[data-test=seccion-recordatorios]").TextContent));
        Assert.Contains("Examen", cut.Find("[data-test=seccion-calendario]").TextContent);
        Assert.Contains("Capítulo 3", cut.Find("[data-test=seccion-notas]").TextContent);
        Assert.DoesNotContain("Banco", cut.Markup);
        Assert.DoesNotContain("Recetas", cut.Markup);
    }

    [Fact]
    public void Archivados_NoAparecen()
    {
        var facu = Tag("Facultad");
        Recordatorio("Examen viejo", facu.Id, archivado: true);
        Nav.NavigateTo($"etiquetas?id={facu.Id}");

        var cut = Render<EtiquetasPage>();

        Assert.DoesNotContain("Examen viejo", cut.Markup);
    }

    [Fact]
    public void TagQueNoExiste_MuestraLaLista()
    {
        Tag("Facultad");
        Nav.NavigateTo($"etiquetas?id={Guid.NewGuid()}");

        var cut = Render<EtiquetasPage>();

        Assert.NotNull(cut.Find("[data-test=elegir-Facultad]"));
        Assert.Empty(cut.FindAll("[data-test=seccion-recordatorios]"));
    }

    // ---- Tanda E2, punto 16: varias etiquetas ----

    [Fact]
    public void VariasElegidas_CualquieraYTodas()
    {
        var facu = Tag("Facultad");
        var urgente = Tag("Urgente");
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Examen", Ahora);
        r.Fecha = new DateOnly(2026, 12, 11);
        r.Etiquetas = [facu.Id, urgente.Id];
        _recordatorios.GuardarAsync(r).GetAwaiter().GetResult();
        Recordatorio("Apuntes", facu.Id);
        Nota("Banco", urgente.Id);
        Nav.NavigateTo($"etiquetas?id={facu.Id}");
        var cut = Render<EtiquetasPage>();

        cut.Find("[data-test=elegir-Urgente]").Click();

        Assert.EndsWith($"etiquetas?id={facu.Id}&id={urgente.Id}", Nav.Uri);
        cut.WaitForAssertion(() => Assert.Contains("Apuntes", cut.Find("[data-test=seccion-recordatorios]").TextContent));
        Assert.Contains("Banco", cut.Find("[data-test=seccion-notas]").TextContent);

        cut.Find("[data-test=etiquetas-todas]").Click();

        Assert.EndsWith("&modo=todas", Nav.Uri);
        cut.WaitForAssertion(() => Assert.DoesNotContain("Apuntes", cut.Find("[data-test=seccion-recordatorios]").TextContent));
        Assert.Contains("Examen", cut.Find("[data-test=seccion-recordatorios]").TextContent);
        Assert.DoesNotContain("Banco", cut.Find("[data-test=seccion-notas]").TextContent);

        cut.Find("[data-test=elegir-Facultad]").Click();

        Assert.EndsWith($"etiquetas?id={urgente.Id}&modo=todas", Nav.Uri);
    }

    [Fact]
    public void EditarEtiquetas_SeHaceDesdeEstaPestana()
    {
        Tag("Facultad");
        var cut = Render<EtiquetasPage>();
        Assert.Empty(cut.FindAll("input[data-test=nombre-Facultad]"));

        cut.Find("[data-test=editar-etiquetas]").Click();

        Assert.NotNull(cut.Find("input[data-test=nombre-Facultad]"));
        cut.Find("[data-test=editar-etiquetas]").Click();
        Assert.Empty(cut.FindAll("input[data-test=nombre-Facultad]"));
    }
}
