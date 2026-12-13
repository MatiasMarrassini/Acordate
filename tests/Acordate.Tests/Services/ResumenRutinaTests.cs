using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

/// <summary>Tanda E3, punto 22: «Esta semana 4/5 · Último mes 80 %».</summary>
public class ResumenRutinaTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 10); // jueves

    private static Recordatorio Rutina(Repeticion rep, DateOnly inicio, params int[] hechosDeDiciembre)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Leer", new DateTime(2026, 11, 1));
        r.Fecha = inicio;
        r.Hora = new TimeOnly(8, 0);
        r.Repeticion = rep;
        foreach (var d in hechosDeDiciembre) r.DiasCompletados.Add(new DateOnly(2026, 12, d));
        return r;
    }

    [Fact]
    public void Semana_CuentaDeLunesAHoy_SoloLosDiasQueTocan()
    {
        // Lunes, miércoles y jueves; hecho el lunes y el miércoles; hoy jueves todavía no.
        var r = Rutina(new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Thursday]),
            new DateOnly(2026, 12, 1), 7, 9);

        var s = Rachas.Resumen(r, Hoy);

        Assert.Equal((2, 3), (s.HechasSemana, s.TocaSemana));
    }

    [Fact]
    public void Mes_ConHoySinTildar_NoCuentaHoy()
    {
        // Diaria desde el 1/12: 9 días pasados (1 al 9), 9 hechos → 100 %.
        var r = Rutina(new Repeticion(FrecuenciaRepeticion.Diaria), new DateOnly(2026, 12, 1), 1, 2, 3, 4, 5, 6, 7, 8, 9);

        Assert.Equal(100, Rachas.Resumen(r, Hoy).PorcentajeMes);
        Assert.Equal("Esta semana 3/4 · Último mes 100 %", Rachas.TextoResumen(Rachas.Resumen(r, Hoy)));
    }

    [Fact]
    public void Mes_UltimosTreintaDias()
    {
        // Diaria desde noviembre: del 11/11 al 9/12 son 29 días (hoy, sin tildar, no cuenta); hechos 9 → 31 %.
        var r = Rutina(new Repeticion(FrecuenciaRepeticion.Diaria), new DateOnly(2026, 11, 1), 1, 2, 3, 4, 5, 6, 7, 8, 9);

        Assert.Equal(31, Rachas.Resumen(r, Hoy).PorcentajeMes);
    }

    [Fact]
    public void RecienCreada_SinDiasPasados_SinPorcentaje()
    {
        var r = Rutina(new Repeticion(FrecuenciaRepeticion.Diaria), Hoy);

        var s = Rachas.Resumen(r, Hoy);

        Assert.Null(s.PorcentajeMes);
        Assert.Equal("Esta semana 0/1", Rachas.TextoResumen(s));
    }
}
