using Acordate.Models;
using Acordate.Services.Google;

namespace Acordate.Tests.Services;

public class MapeoRecordatorioTests
{
    private static readonly DateTime Creado = new(2026, 12, 1, 8, 0, 0);

    private static Recordatorio Importante(DateOnly? fecha, TimeOnly? hora = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", Creado);
        r.Fecha = fecha;
        r.Hora = hora;
        return r;
    }

    private static Recordatorio Rutina(Repeticion rep, DateOnly? fecha = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Sacar la basura", Creado);
        r.Repeticion = rep;
        r.Fecha = fecha;
        r.EnviarAGoogle = true;
        return r;
    }

    [Fact]
    public void Deseado_ImportanteConHora_TituloFechaHoraSinRrule()
    {
        var d = MapeoRecordatorio.Deseado(Importante(new(2026, 12, 10), new(15, 30)))!;
        Assert.Equal(("Comida perro", new DateOnly(2026, 12, 10), (TimeOnly?)new TimeOnly(15, 30), (string?)null), (d.Titulo, d.Fecha, d.Hora, d.Rrule));
    }

    [Fact]
    public void Deseado_SinEnviarAGoogle_Null()
    {
        var r = Importante(new(2026, 12, 10));
        r.EnviarAGoogle = false;
        Assert.Null(MapeoRecordatorio.Deseado(r));
    }

    [Fact]
    public void Deseado_GeneralSinFecha_Null()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Ideas", Creado);
        r.EnviarAGoogle = true;
        Assert.Null(MapeoRecordatorio.Deseado(r));
    }

    [Fact]
    public void Deseado_Finalizado_TituloConTilde()
    {
        var r = Importante(new(2026, 12, 10));
        r.Estado = EstadoTablero.Finalizado;
        Assert.Equal("✓ Comida perro", MapeoRecordatorio.Deseado(r)!.Titulo);
    }

    [Fact]
    public void Deseado_ImportanteRepetido_UnSoloEventoEnSuFecha()
    {
        var r = Importante(new(2026, 12, 10));
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Semanal);
        var d = MapeoRecordatorio.Deseado(r)!;
        Assert.Equal((new DateOnly(2026, 12, 10), (string?)null), (d.Fecha, d.Rrule));
    }

    [Fact]
    public void Deseado_Rutina_EmpiezaEnLaPrimeraOcurrencia()
    {
        var d = MapeoRecordatorio.Deseado(Rutina(new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday]), new(2026, 12, 9)))!;
        Assert.Equal((new DateOnly(2026, 12, 14), (TimeOnly?)null), (d.Fecha, d.Hora));
        Assert.Equal("RRULE:FREQ=WEEKLY;BYDAY=MO", d.Rrule);
    }

    [Fact]
    public void Rrule_Diaria() =>
        Assert.Equal("RRULE:FREQ=DAILY", MapeoRecordatorio.Rrule(Rutina(new Repeticion(FrecuenciaRepeticion.Diaria))));

    [Fact]
    public void Rrule_SemanalConDias() =>
        Assert.Equal("RRULE:FREQ=WEEKLY;BYDAY=MO,TH",
            MapeoRecordatorio.Rrule(Rutina(new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Thursday]))));

    [Fact]
    public void Rrule_SemanalSinDias_DiaDeLaFecha() =>
        Assert.Equal("RRULE:FREQ=WEEKLY;BYDAY=WE", MapeoRecordatorio.Rrule(Rutina(new Repeticion(FrecuenciaRepeticion.Semanal), new(2026, 12, 9))));

    [Fact]
    public void Rrule_Mensual15() =>
        Assert.Equal("RRULE:FREQ=MONTHLY;BYMONTHDAY=15",
            MapeoRecordatorio.Rrule(Rutina(new Repeticion(FrecuenciaRepeticion.Mensual, DiaDelMes: 15), new(2026, 12, 15))));

    [Fact]
    public void Rrule_Mensual31_UltimoDiaEnMesesCortos()
    {
        Assert.Equal("RRULE:FREQ=MONTHLY;BYMONTHDAY=28,29,30,31;BYSETPOS=-1",
            MapeoRecordatorio.Rrule(Rutina(new Repeticion(FrecuenciaRepeticion.Mensual, DiaDelMes: 31), new(2026, 12, 31))));
        Assert.Equal("RRULE:FREQ=MONTHLY;BYMONTHDAY=28,29,30;BYSETPOS=-1",
            MapeoRecordatorio.Rrule(Rutina(new Repeticion(FrecuenciaRepeticion.Mensual, DiaDelMes: 30), new(2026, 12, 30))));
    }

    [Fact]
    public void SinPrefijo_SacaLaTildeInicial()
    {
        Assert.Equal("Banco", MapeoRecordatorio.SinPrefijo("✓ Banco"));
        Assert.Equal("Banco", MapeoRecordatorio.SinPrefijo("Banco"));
    }

    [Fact]
    public void Deseado_LlevaHoraFin()
    {
        var r = Importante(new(2026, 12, 10), new(18, 0));
        r.HoraFin = new TimeOnly(20, 0);

        Assert.Equal((TimeOnly?)new TimeOnly(20, 0), MapeoRecordatorio.Deseado(r)!.HoraFin);
    }
}
