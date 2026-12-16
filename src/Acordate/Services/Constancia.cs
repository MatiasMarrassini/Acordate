using Acordate.Models;

namespace Acordate.Services;

/// <summary>Un período de la pestaña Constancia: los últimos 12 meses o un año calendario.</summary>
public sealed record PeriodoConstancia(DateOnly Desde, DateOnly Hasta, string Nombre);

/// <summary>El mes con más porcentaje cumplido de un período.</summary>
public sealed record MesDestacado(int Anio, int Mes, int Porcentaje);

public sealed record EstadisticasConstancia(
    int Hechas, int Tocaban, int? Porcentaje, int HechasTotal, MesDestacado? MejorMes, double? PromedioSemanal,
    IReadOnlyList<(DayOfWeek Dia, int? Porcentaje)> PorDiaSemana, DateOnly Desde);

/// <summary>
/// Cuentas de la pestaña Constancia. Todo se calcula desde <see cref="Recordatorio.DiasCompletados"/> y
/// <see cref="Recurrencia.OcurreEn"/> (que respeta las reglas anteriores): no se guarda nada.
/// Hoy sin tildar no cuenta como fallado, igual que en <see cref="Rachas.Resumen"/>.
/// </summary>
public static class Constancia
{
    private const int MinimoDiasMejorMes = 4;

    public static PeriodoConstancia UltimosDoceMeses(DateOnly hoy) => new(hoy.AddYears(-1).AddDays(1), hoy, "Últimos 12 meses");

    public static PeriodoConstancia Anio(int anio) => new(new DateOnly(anio, 1, 1), new DateOnly(anio, 12, 31), anio.ToString());

    /// <summary>Los últimos 12 meses y, después, cada año anterior en el que la rutina ya existía.</summary>
    public static IReadOnlyList<PeriodoConstancia> Periodos(Recordatorio r, DateOnly hoy)
    {
        var lista = new List<PeriodoConstancia> { UltimosDoceMeses(hoy) };
        for (var anio = hoy.Year - 1; anio >= Recurrencia.InicioHistorico(r).Year; anio--) lista.Add(Anio(anio));
        return lista;
    }

    public static IReadOnlyList<(DateOnly Dia, EstadoDiaRacha Estado)> Dias(Recordatorio r, PeriodoConstancia p, DateOnly hoy)
    {
        var inicio = Recurrencia.InicioHistorico(r);
        var lista = new List<(DateOnly, EstadoDiaRacha)>(p.Hasta.DayNumber - p.Desde.DayNumber + 1);
        for (var dia = p.Desde; dia <= p.Hasta; dia = dia.AddDays(1)) lista.Add((dia, Estado(r, dia, inicio, hoy)));
        return lista;
    }

    private static EstadoDiaRacha Estado(Recordatorio r, DateOnly dia, DateOnly inicio, DateOnly hoy) =>
        dia > hoy ? EstadoDiaRacha.Futuro
        : dia < inicio ? EstadoDiaRacha.AntesDeEmpezar
        : !Recurrencia.OcurreEn(r, dia) ? EstadoDiaRacha.NoTocaba
        : r.DiasCompletados.Contains(dia) ? EstadoDiaRacha.Hecho
        : dia == hoy ? EstadoDiaRacha.HoyPendiente
        : EstadoDiaRacha.NoHecho;

    public static EstadisticasConstancia Estadisticas(Recordatorio r, PeriodoConstancia p, DateOnly hoy, DayOfWeek primerDia)
    {
        var dias = Dias(r, p, hoy);
        // Solo cuentan los días que tocaban y ya pasaron (hoy, si ya se hizo).
        var cuentan = dias.Where(d => d.Estado is EstadoDiaRacha.Hecho or EstadoDiaRacha.NoHecho).ToList();
        var hechas = cuentan.Count(d => d.Estado == EstadoDiaRacha.Hecho);

        var mejorMes = cuentan
            .GroupBy(d => (d.Dia.Year, d.Dia.Month))
            .Where(g => g.Count() >= MinimoDiasMejorMes)
            .Select(g => new MesDestacado(g.Key.Year, g.Key.Month, Porcentaje(g.Count(d => d.Estado == EstadoDiaRacha.Hecho), g.Count())!.Value))
            .OrderByDescending(m => m.Porcentaje).ThenByDescending(m => m.Anio).ThenByDescending(m => m.Mes)
            .FirstOrDefault();

        var inicio = Recurrencia.InicioHistorico(r);
        var desde = p.Desde > inicio ? p.Desde : inicio;
        var hasta = p.Hasta < hoy ? p.Hasta : hoy;
        var diasTranscurridos = hasta.DayNumber - desde.DayNumber + 1;

        var porDia = Enumerable.Range(0, 7).Select(i => (DayOfWeek)(((int)primerDia + i) % 7)).Select(dow =>
        {
            var deEseDia = cuentan.Where(d => d.Dia.DayOfWeek == dow).ToList();
            return (dow, Porcentaje(deEseDia.Count(d => d.Estado == EstadoDiaRacha.Hecho), deEseDia.Count));
        }).ToList();

        return new EstadisticasConstancia(
            hechas, cuentan.Count, Porcentaje(hechas, cuentan.Count), r.DiasCompletados.Count, mejorMes,
            diasTranscurridos > 0 ? hechas * 7.0 / diasTranscurridos : null, porDia, inicio);
    }

    private static int? Porcentaje(int hechas, int total) =>
        total == 0 ? null : (int)Math.Round(hechas * 100.0 / total, MidpointRounding.AwayFromZero);
}
