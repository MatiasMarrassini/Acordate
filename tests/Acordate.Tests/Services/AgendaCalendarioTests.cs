using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class AgendaCalendarioTests
{
    [Fact]
    public void Semana_DelAncla_7Dias() =>
        Assert.Equal(new RangoCalendario(new(2026, 12, 7), new(2026, 12, 13), 0),
                     AgendaCalendario.Rango(VistaCalendario.Semana, new(2026, 12, 9), DayOfWeek.Monday));

    [Fact]
    public void Mes_IgualQueElInicio() =>
        Assert.Equal(AgendaInicio.Rango(VistaInicio.Mes, new(2026, 12, 9), DayOfWeek.Monday),
                     AgendaCalendario.Rango(VistaCalendario.Mes, new(2026, 12, 9), DayOfWeek.Monday));

    [Fact]
    public void MoverMes_Desde31DeEnero_VaAFebrero() =>
        Assert.Equal(new DateOnly(2027, 2, 1), AgendaCalendario.Mover(VistaCalendario.Mes, new(2027, 1, 31), 1));

    [Fact]
    public void MoverMes_AtrasDesdeEnero_VaADiciembreAnterior() =>
        Assert.Equal(new DateOnly(2026, 12, 1), AgendaCalendario.Mover(VistaCalendario.Mes, new(2027, 1, 15), -1));

    [Fact]
    public void MoverSemana_SieteDias() =>
        Assert.Equal(new DateOnly(2026, 12, 16), AgendaCalendario.Mover(VistaCalendario.Semana, new(2026, 12, 9), 1));

    [Theory]
    [InlineData(VistaCalendario.Mes, "2026-12-09", "Diciembre 2026")]
    [InlineData(VistaCalendario.Semana, "2026-12-09", "7 – 13 dic 2026")]
    [InlineData(VistaCalendario.Semana, "2026-12-02", "30 nov – 6 dic 2026")]
    [InlineData(VistaCalendario.Semana, "2026-12-30", "28 dic 2026 – 3 ene 2027")]
    public void Titulo(VistaCalendario vista, string ancla, string esperado) =>
        Assert.Equal(esperado, AgendaCalendario.Titulo(vista, DateOnly.ParseExact(ancla, "yyyy-MM-dd"), DayOfWeek.Monday));

    [Fact]
    public void Franja_Extremos()
    {
        Assert.Null(AgendaCalendario.Franja(null));
        Assert.Equal(0, AgendaCalendario.Franja(new(2, 0)));
        Assert.Equal(7, AgendaCalendario.Franja(new(7, 0)));
        Assert.Equal(23, AgendaCalendario.Franja(new(23, 45)));
    }

    [Fact]
    public void HoraAlSoltar_ConservaMinutos() =>
        Assert.Equal(new TimeOnly(15, 30), AgendaCalendario.HoraAlSoltar(new(10, 30), 15));

    [Fact]
    public void HoraAlSoltar_TodoElDia_SacaLaHora() =>
        Assert.Null(AgendaCalendario.HoraAlSoltar(new(10, 30), null));

    [Fact]
    public void HoraAlSoltar_SinHoraEnFranja_EnPunto() =>
        Assert.Equal(new TimeOnly(9, 0), AgendaCalendario.HoraAlSoltar(null, 9));

    [Fact]
    public void HoraAlSoltar_Madrugada_ConservaSiYaEraDeMadrugada()
    {
        Assert.Equal(new TimeOnly(2, 15), AgendaCalendario.HoraAlSoltar(new(2, 15), 0));
        Assert.Equal(new TimeOnly(6, 30), AgendaCalendario.HoraAlSoltar(new(10, 30), 0));
    }

    [Fact]
    public void Eventos_RutinasSoloConElFiltro()
    {
        var rutina = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Basura", new DateTime(2026, 11, 1));
        DateOnly desde = new(2026, 12, 7), hasta = new(2026, 12, 13);

        Assert.Empty(AgendaInicio.EventosPorDia([rutina], desde, hasta));
        Assert.Equal(7, AgendaInicio.EventosPorDia([rutina], desde, hasta, incluirRutinas: true).Count);
    }
}
