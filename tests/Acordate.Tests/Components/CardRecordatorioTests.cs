using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace Acordate.Tests.Components;

public class CardRecordatorioTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);

    public CardRecordatorioTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        Services.AddSingleton(cfg);
    }

    private IRenderedComponent<CardRecordatorio> RenderCard(Recordatorio r) =>
        Render<CardRecordatorio>(p => p.Add(x => x.Recordatorio, r).Add(x => x.Hoy, DateOnly.FromDateTime(Ahora)));

    [Fact]
    public void Card_ConChecklist_MuestraElProgreso()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Cumple", Ahora);
        r.Checklist = [new ItemChecklist { Hecho = true }, new ItemChecklist(), new ItemChecklist()];

        Assert.Equal("☑ 1/3", RenderCard(r).Find("[data-test=progreso-checklist]").TextContent.Trim());
    }

    [Fact]
    public void Card_SinChecklist_NoMuestraProgreso()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Cumple", Ahora);

        Assert.Empty(RenderCard(r).FindAll("[data-test=progreso-checklist]"));
    }

    [Fact]
    public async Task Card_Con12Horas_MuestraAmPm()
    {
        await Services.GetRequiredService<ConfiguracionService>().ActualizarAsync(c => c with { Formato24h = false });
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Cena", Ahora);
        r.Fecha = DateOnly.FromDateTime(Ahora);
        r.Hora = new TimeOnly(18, 0);

        Assert.Contains("6:00 p. m.", RenderCard(r).Markup);
    }
}
