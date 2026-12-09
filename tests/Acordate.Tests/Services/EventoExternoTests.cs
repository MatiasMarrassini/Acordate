using Acordate.Models;

namespace Acordate.Tests.Services;

public class EventoExternoTests
{
    private static EventoExterno E(DateTime inicio, DateTime fin, bool todoElDia = false) =>
        new() { Id = Guid.NewGuid(), GoogleId = "g", CalendarioId = "c", Titulo = "x", Inicio = inicio, Fin = fin, TodoElDia = todoElDia };

    [Fact]
    public void IdPara_EsEstableYDistinguePorCalendario()
    {
        Assert.Equal(EventoExterno.IdPara("cal1", "abc"), EventoExterno.IdPara("cal1", "abc"));
        Assert.NotEqual(EventoExterno.IdPara("cal1", "abc"), EventoExterno.IdPara("cal2", "abc"));
    }

    [Fact]
    public void UltimoDia_TodoElDiaDeTresDias_EsElFinMenosUno() =>
        Assert.Equal(new DateOnly(2026, 12, 12), E(new(2026, 12, 10), new(2026, 12, 13), true).UltimoDia);

    [Fact]
    public void UltimoDia_TodoElDiaDeUnDia_EsElMismoDia()
    {
        var e = E(new(2026, 12, 10), new(2026, 12, 11), true);
        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10)), (e.PrimerDia, e.UltimoDia));
    }

    [Fact]
    public void UltimoDia_ConHoraQueCruzaMedianoche_EsElDiaSiguiente() =>
        Assert.Equal(new DateOnly(2026, 12, 11), E(new(2026, 12, 10, 23, 0, 0), new(2026, 12, 11, 1, 0, 0)).UltimoDia);

    [Fact]
    public void UltimoDia_TerminaJustoALasCero_EsElMismoDia() =>
        Assert.Equal(new DateOnly(2026, 12, 10), E(new(2026, 12, 10, 22, 0, 0), new(2026, 12, 11)).UltimoDia);

    [Fact]
    public void Configuracion_SinCalendariosElegidosPorDefecto()
    {
        var c = new Configuracion();
        Assert.Empty(c.CalendariosGoogle);
        Assert.False(c.GoogleConectado);
    }
}
