using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class RachasTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 12);   // sábado

    private static Recordatorio Rutina(Repeticion repeticion, DateOnly inicio, params int[] diasDeDiciembre)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Rutina", new DateTime(2026, 10, 1));
        r.Repeticion = repeticion;
        r.Fecha = inicio;
        foreach (var d in diasDeDiciembre) r.DiasCompletados.Add(new DateOnly(2026, 12, d));
        return r;
    }

    private static readonly Repeticion Diaria = new(FrecuenciaRepeticion.Diaria);
    private static readonly DateOnly Noviembre1 = new(2026, 11, 1);

    [Fact]
    public void Racha_Diaria_Cuenta() =>
        Assert.Equal(4, Rachas.Calcular(Rutina(Diaria, Noviembre1, 9, 10, 11, 12), Hoy).Actual);

    [Fact]
    public void Racha_HoyPendiente_NoCorta() =>
        Assert.Equal(3, Rachas.Calcular(Rutina(Diaria, Noviembre1, 9, 10, 11), Hoy).Actual);

    [Fact]
    public void Racha_Hueco_Corta()
    {
        var racha = Rachas.Calcular(Rutina(Diaria, Noviembre1, 8, 10, 11, 12), Hoy);
        Assert.Equal(3, racha.Actual);
        Assert.Equal(3, racha.Mejor);
    }

    [Fact]
    public void Racha_Semanal_SaltaDiasQueNoTocan()
    {
        var lunesYJueves = new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Thursday]);
        // Lunes 30/11, jueves 3/12, lunes 7/12 y jueves 10/12; el viernes 11 no toca y no suma.
        var r = Rutina(lunesYJueves, Noviembre1, 3, 7, 10, 11);
        r.DiasCompletados.Add(new DateOnly(2026, 11, 30));
        Assert.Equal(4, Rachas.Calcular(r, Hoy).Actual);
    }

    [Fact]
    public void Racha_Mejor_GuardaLaMasLarga()
    {
        var r = Rutina(Diaria, Noviembre1, 11, 12);
        foreach (var d in new[] { 10, 11, 12, 13, 14 }) r.DiasCompletados.Add(new DateOnly(2026, 11, d));

        var racha = Rachas.Calcular(r, Hoy);

        Assert.Equal(2, racha.Actual);
        Assert.Equal(5, racha.Mejor);
    }

    [Fact]
    public void Racha_SinNada_EsCero() =>
        Assert.Equal(new Racha(0, 0), Rachas.Calcular(Rutina(Diaria, Noviembre1), Hoy));

    [Fact]
    public void Racha_AntesDelInicio_NoCuenta()
    {
        var r = Rutina(Diaria, new DateOnly(2026, 12, 11), 11, 12);
        r.DiasCompletados.Add(new DateOnly(2026, 12, 10));

        Assert.Equal(new Racha(2, 2), Rachas.Calcular(r, Hoy));
    }

    [Fact]
    public void UltimasSemanas_28DiasEmpezandoLunes()
    {
        var lunesYJueves = new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Thursday]);
        var r = Rutina(lunesYJueves, Noviembre1, 10);

        var dias = Rachas.UltimasSemanas(r, Hoy);

        Assert.Equal(28, dias.Count);
        Assert.Equal(new DateOnly(2026, 11, 16), dias[0].Dia);
        Assert.Equal(new DateOnly(2026, 12, 13), dias[^1].Dia);
        Assert.Equal(EstadoDiaRacha.Hecho, dias.Single(d => d.Dia == new DateOnly(2026, 12, 10)).Estado);
        Assert.Equal(EstadoDiaRacha.NoHecho, dias.Single(d => d.Dia == new DateOnly(2026, 12, 7)).Estado);
        Assert.Equal(EstadoDiaRacha.NoTocaba, dias.Single(d => d.Dia == new DateOnly(2026, 12, 8)).Estado);
        Assert.Equal(EstadoDiaRacha.Futuro, dias[^1].Estado);
    }

    [Fact]
    public void UltimasSemanas_HoySinTildar_EsPendiente() =>
        Assert.Equal(EstadoDiaRacha.HoyPendiente,
            Rachas.UltimasSemanas(Rutina(Diaria, Noviembre1), Hoy).Single(d => d.Dia == Hoy).Estado);

    [Fact]
    public void Racha_InicioCorridoParaAdelante_NoCortaLaHistoria()
    {
        var r = Rutina(Diaria, new DateOnly(2026, 12, 12), 9, 10, 11, 12);
        r.ReglasAnteriores = [new TramoRepeticion(Diaria, Noviembre1, new DateOnly(2026, 12, 11))];

        Assert.Equal(4, Rachas.Calcular(r, Hoy).Actual);
    }
}
