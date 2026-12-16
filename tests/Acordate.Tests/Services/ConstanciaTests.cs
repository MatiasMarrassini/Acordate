using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class ConstanciaTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 16);   // miércoles
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static readonly Repeticion Diaria = new(FrecuenciaRepeticion.Diaria);
    private static readonly Repeticion Lunes = new(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday]);

    private static Recordatorio Rutina(Repeticion rep, DateOnly inicio, params DateOnly[] hechos)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Gimnasio", inicio.ToDateTime(TimeOnly.MinValue));
        r.Repeticion = rep;
        r.Fecha = inicio;
        foreach (var d in hechos) r.DiasCompletados.Add(d);
        return r;
    }

    private static DateOnly[] Rango(DateOnly desde, DateOnly hasta) =>
        Enumerable.Range(0, hasta.DayNumber - desde.DayNumber + 1).Select(desde.AddDays).ToArray();

    [Fact]
    public void Periodos_EmpiezaPorUltimos12MesesYSigueConAniosConDatos()
    {
        var r = Rutina(Diaria, D(2025, 3, 1));

        Assert.Equal(["Últimos 12 meses", "2025"], Constancia.Periodos(r, Hoy).Select(p => p.Nombre).ToList());
        Assert.Equal(new PeriodoConstancia(D(2025, 12, 17), Hoy, "Últimos 12 meses"), Constancia.UltimosDoceMeses(Hoy));
    }

    [Fact]
    public void Dias_AntesDeEmpezarYFuturo()
    {
        var r = Rutina(Diaria, D(2026, 12, 10));

        var dias = Constancia.Dias(r, Constancia.Anio(2026), Hoy);

        Assert.Equal(365, dias.Count);
        Assert.Equal(EstadoDiaRacha.AntesDeEmpezar, dias.Single(d => d.Dia == D(2026, 12, 9)).Estado);
        Assert.Equal(EstadoDiaRacha.NoHecho, dias.Single(d => d.Dia == D(2026, 12, 10)).Estado);
        Assert.Equal(EstadoDiaRacha.HoyPendiente, dias.Single(d => d.Dia == Hoy).Estado);
        Assert.Equal(EstadoDiaRacha.Futuro, dias.Single(d => d.Dia == D(2026, 12, 17)).Estado);
    }

    [Fact]
    public void Estadisticas_PorcentajeYHechas()
    {
        var r = Rutina(Diaria, D(2026, 12, 1), Rango(D(2026, 12, 1), D(2026, 12, 10)));

        var e = Constancia.Estadisticas(r, Constancia.UltimosDoceMeses(Hoy), Hoy, DayOfWeek.Monday);

        Assert.Equal(10, e.Hechas);
        Assert.Equal(15, e.Tocaban);   // hoy sin tildar no cuenta
        Assert.Equal(67, e.Porcentaje);
        Assert.Equal(10, e.HechasTotal);
        Assert.Equal(D(2026, 12, 1), e.Desde);
        Assert.Equal(10 * 7.0 / 16, e.PromedioSemanal);
    }

    [Fact]
    public void Estadisticas_SinDiasQueTocaban_PorcentajeNull()
    {
        var r = Rutina(Diaria, Hoy);

        var e = Constancia.Estadisticas(r, Constancia.UltimosDoceMeses(Hoy), Hoy, DayOfWeek.Monday);

        Assert.Null(e.Porcentaje);
        Assert.Equal(0, e.PromedioSemanal);
        Assert.Null(e.MejorMes);
        Assert.All(e.PorDiaSemana, d => Assert.Null(d.Porcentaje));
    }

    [Fact]
    public void Estadisticas_MejorMes_DesempataPorElMasReciente()
    {
        var r = Rutina(Lunes, D(2025, 10, 1),
            D(2025, 10, 6), D(2025, 10, 13),
            D(2025, 11, 3), D(2025, 11, 10), D(2025, 11, 17), D(2025, 11, 24),
            D(2025, 12, 1), D(2025, 12, 8), D(2025, 12, 15), D(2025, 12, 22), D(2025, 12, 29));

        var e = Constancia.Estadisticas(r, Constancia.Anio(2025), Hoy, DayOfWeek.Monday);

        Assert.Equal(new MesDestacado(2025, 12, 100), e.MejorMes);
    }

    [Fact]
    public void Estadisticas_MejorMes_IgnoraMesesConMenosDeCuatroDias()
    {
        var r = Rutina(Lunes, D(2025, 12, 20),
            D(2025, 12, 22), D(2025, 12, 29),
            D(2026, 1, 5), D(2026, 1, 12), D(2026, 1, 19));

        var e = Constancia.Estadisticas(r, Constancia.UltimosDoceMeses(Hoy), Hoy, DayOfWeek.Monday);

        Assert.Equal(new MesDestacado(2026, 1, 75), e.MejorMes);
    }

    [Fact]
    public void Estadisticas_PorDiaSemana_EmpiezaEnPrimerDia()
    {
        var r = Rutina(Lunes, D(2026, 11, 1), D(2026, 11, 2), D(2026, 11, 9));

        var e = Constancia.Estadisticas(r, Constancia.UltimosDoceMeses(Hoy), Hoy, DayOfWeek.Sunday);

        Assert.Equal(7, e.PorDiaSemana.Count);
        Assert.Equal(DayOfWeek.Sunday, e.PorDiaSemana[0].Dia);
        Assert.Equal(29, e.PorDiaSemana.Single(d => d.Dia == DayOfWeek.Monday).Porcentaje);   // 2 de 7 lunes
        Assert.Null(e.PorDiaSemana.Single(d => d.Dia == DayOfWeek.Tuesday).Porcentaje);
    }
}
