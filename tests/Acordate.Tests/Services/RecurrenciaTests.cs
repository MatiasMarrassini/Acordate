using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class RecurrenciaTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static Recordatorio Con(DateOnly? fecha, Repeticion? rep) => new()
    {
        Id = Guid.NewGuid(),
        Titulo = "x",
        Fecha = fecha,
        Repeticion = rep,
        CreadoEn = new DateTime(2026, 12, 1, 8, 0, 0),
    };

    [Fact]
    public void SinRepeticion_SoloOcurreEnSuFecha()
    {
        var r = Con(D(2026, 12, 9), null);
        Assert.True(Recurrencia.OcurreEn(r, D(2026, 12, 9)));
        Assert.False(Recurrencia.OcurreEn(r, D(2026, 12, 10)));
    }

    [Fact]
    public void SinRepeticionNiFecha_NuncaOcurre()
    {
        var r = Con(null, null);
        Assert.False(Recurrencia.OcurreEn(r, D(2026, 12, 1)));
        Assert.False(Recurrencia.OcurreEn(r, D(2026, 12, 9)));
    }

    [Fact]
    public void Diaria_OcurreTodosLosDiasDesdeElInicio()
    {
        var r = Con(D(2026, 12, 9), new Repeticion(FrecuenciaRepeticion.Diaria));
        Assert.False(Recurrencia.OcurreEn(r, D(2026, 12, 8)));
        Assert.True(Recurrencia.OcurreEn(r, D(2026, 12, 9)));
        Assert.True(Recurrencia.OcurreEn(r, D(2026, 12, 15)));
    }

    [Fact]
    public void Diaria_SinFecha_EmpiezaElDiaDeCreacion()
    {
        var r = Con(null, new Repeticion(FrecuenciaRepeticion.Diaria));
        Assert.False(Recurrencia.OcurreEn(r, D(2026, 11, 30)));
        Assert.True(Recurrencia.OcurreEn(r, D(2026, 12, 1)));
    }

    [Fact]
    public void Semanal_SoloLosDiasElegidos()
    {
        var r = Con(D(2026, 12, 9), new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Friday]));
        Assert.True(Recurrencia.OcurreEn(r, D(2026, 12, 14)));   // lunes
        Assert.False(Recurrencia.OcurreEn(r, D(2026, 12, 15)));  // martes
        Assert.True(Recurrencia.OcurreEn(r, D(2026, 12, 11)));   // viernes
    }

    [Fact]
    public void Semanal_SinDias_UsaElDiaDeLaFechaDeInicio()
    {
        var r = Con(D(2026, 12, 9), new Repeticion(FrecuenciaRepeticion.Semanal));   // miércoles
        Assert.True(Recurrencia.OcurreEn(r, D(2026, 12, 16)));
        Assert.False(Recurrencia.OcurreEn(r, D(2026, 12, 17)));
    }

    [Fact]
    public void Mensual_Dia31_EnMesesCortosCaeElUltimoDia()
    {
        var r = Con(D(2027, 1, 31), new Repeticion(FrecuenciaRepeticion.Mensual));
        Assert.True(Recurrencia.OcurreEn(r, D(2027, 2, 28)));
        Assert.True(Recurrencia.OcurreEn(r, D(2027, 4, 30)));
        Assert.True(Recurrencia.OcurreEn(r, D(2027, 3, 31)));
        Assert.False(Recurrencia.OcurreEn(r, D(2027, 2, 27)));
        Assert.False(Recurrencia.OcurreEn(r, D(2027, 3, 30)));
    }

    [Fact]
    public void ProximaOcurrencia_EsInclusivaYSaltaAlSiguiente()
    {
        var diaria = Con(D(2026, 12, 9), new Repeticion(FrecuenciaRepeticion.Diaria));
        Assert.Equal(D(2026, 12, 9), Recurrencia.ProximaOcurrencia(diaria, D(2026, 12, 9)));

        var viernes = Con(D(2026, 12, 9), new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Friday]));
        Assert.Equal(D(2026, 12, 18), Recurrencia.ProximaOcurrencia(viernes, D(2026, 12, 12)));
    }

    [Fact]
    public void ProximaOcurrencia_SinOcurrencias_DevuelveNull()
    {
        var r = Con(D(2026, 12, 1), null);
        Assert.Null(Recurrencia.ProximaOcurrencia(r, D(2026, 12, 9)));
    }
}
