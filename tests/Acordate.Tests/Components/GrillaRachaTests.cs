using Acordate.Components.Recordatorios;
using Acordate.Models;
using Bunit;

namespace Acordate.Tests.Components;

/// <summary>Tanda E1, punto 11: cada día de la grilla de racha se lee con su fecha y su estado.</summary>
public class GrillaRachaTests : MudBunitContext
{
    [Fact]
    public void CadaDia_TieneFechaYEstadoComoTexto()
    {
        var hoy = new DateOnly(2026, 12, 9);
        var rutina = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Correr", new DateTime(2026, 11, 1));
        rutina.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        rutina.Hora = new TimeOnly(7, 0);
        rutina.DiasCompletados = [new DateOnly(2026, 12, 8)];

        var cut = Render<GrillaRacha>(p => p.Add(x => x.Rutina, rutina).Add(x => x.Hoy, hoy));

        Assert.NotEqual("img", cut.Find("[data-test=grilla-racha]").GetAttribute("role"));
        var ayer = cut.Find("[data-dia='2026-12-08']");
        Assert.Equal("img", ayer.GetAttribute("role"));
        Assert.Equal("08/12 · Hecha", ayer.GetAttribute("aria-label"));
    }
}
