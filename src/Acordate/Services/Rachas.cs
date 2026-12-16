using Acordate.Models;

namespace Acordate.Services;

public readonly record struct Racha(int Actual, int Mejor);

/// <summary><see cref="AntesDeEmpezar"/> solo lo usa Constancia (la grilla del año).</summary>
public enum EstadoDiaRacha { Hecho, NoHecho, NoTocaba, HoyPendiente, Futuro, AntesDeEmpezar }

/// <summary>
/// Rachas de una rutina (tanda D): ocurrencias seguidas tildadas, contando solo los días en que la rutina ocurre.
/// Se calculan desde <see cref="Recordatorio.DiasCompletados"/>: no se guarda ningún contador.
/// </summary>
/// <summary>Cuántas tocaron y se hicieron esta semana (de lunes a hoy) y el porcentaje de los últimos 30 días.</summary>
public sealed record ResumenRutina(int HechasSemana, int TocaSemana, int? PorcentajeMes);

public static class Rachas
{
    /// <summary>Tanda E3, punto 22. Hoy sin tildar cuenta en la semana (está pendiente) pero no baja el porcentaje del mes.</summary>
    public static ResumenRutina Resumen(Recordatorio r, DateOnly hoy)
    {
        var inicio = Inicio(r);
        var lunes = hoy.AddDays(-(((int)hoy.DayOfWeek + 6) % 7));
        int hechasSemana = 0, tocaSemana = 0;
        for (var dia = lunes > inicio ? lunes : inicio; dia <= hoy; dia = dia.AddDays(1))
        {
            if (!Recurrencia.OcurreEn(r, dia)) continue;
            tocaSemana++;
            if (r.DiasCompletados.Contains(dia)) hechasSemana++;
        }

        var desde = hoy.AddDays(-29);
        int hechasMes = 0, tocaMes = 0;
        for (var dia = desde > inicio ? desde : inicio; dia <= hoy; dia = dia.AddDays(1))
        {
            if (!Recurrencia.OcurreEn(r, dia)) continue;
            var hecha = r.DiasCompletados.Contains(dia);
            if (dia == hoy && !hecha) continue;
            tocaMes++;
            if (hecha) hechasMes++;
        }

        return new ResumenRutina(hechasSemana, tocaSemana,
            tocaMes == 0 ? null : (int)Math.Round(hechasMes * 100.0 / tocaMes, MidpointRounding.AwayFromZero));
    }

    public static string TextoResumen(ResumenRutina s) => string.Join(" · ", new[]
    {
        s.TocaSemana > 0 ? $"Esta semana {s.HechasSemana}/{s.TocaSemana}" : null,
        s.PorcentajeMes is { } p ? $"Último mes {p} %" : null,
    }.OfType<string>());

    private static DateOnly Inicio(Recordatorio r) => Recurrencia.InicioHistorico(r);

    public static Racha Calcular(Recordatorio r, DateOnly hoy)
    {
        var inicio = Inicio(r);

        // Actual: hacia atrás desde hoy. Hoy sin tildar todavía no corta.
        var actual = 0;
        for (var dia = hoy; dia >= inicio; dia = dia.AddDays(-1))
        {
            if (!Recurrencia.OcurreEn(r, dia)) continue;
            if (r.DiasCompletados.Contains(dia)) actual++;
            else if (dia == hoy) continue;
            else break;
        }

        // Mejor: la tira más larga desde el inicio hasta hoy.
        int mejor = 0, tira = 0;
        for (var dia = inicio; dia <= hoy; dia = dia.AddDays(1))
        {
            if (!Recurrencia.OcurreEn(r, dia)) continue;
            if (r.DiasCompletados.Contains(dia)) mejor = Math.Max(mejor, ++tira);
            else if (dia != hoy) tira = 0;
        }

        return new Racha(actual, Math.Max(mejor, actual));
    }

    /// <summary>Del lunes de hace <paramref name="semanas"/>-1 semanas al domingo de esta semana.</summary>
    public static IReadOnlyList<(DateOnly Dia, EstadoDiaRacha Estado)> UltimasSemanas(Recordatorio r, DateOnly hoy, int semanas = 4)
    {
        var lunes = hoy.AddDays(-(((int)hoy.DayOfWeek + 6) % 7)).AddDays(-7 * (semanas - 1));
        var inicio = Inicio(r);
        return Enumerable.Range(0, semanas * 7).Select(i =>
        {
            var dia = lunes.AddDays(i);
            var estado = dia > hoy ? EstadoDiaRacha.Futuro
                : dia < inicio || !Recurrencia.OcurreEn(r, dia) ? EstadoDiaRacha.NoTocaba
                : r.DiasCompletados.Contains(dia) ? EstadoDiaRacha.Hecho
                : dia == hoy ? EstadoDiaRacha.HoyPendiente
                : EstadoDiaRacha.NoHecho;
            return (dia, estado);
        }).ToList();
    }
}
