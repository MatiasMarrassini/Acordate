using Acordate.Models;

namespace Acordate.Services;

/// <summary>Decide en qué días ocurre un recordatorio (diseño §8.2).</summary>
public static class Recurrencia
{
    private const int DiasMaximosDeBusqueda = 366;

    public static bool OcurreEn(Recordatorio r, DateOnly dia)
    {
        if (r.Repeticion is null) return r.Fecha == dia;

        var inicio = r.Fecha ?? DateOnly.FromDateTime(r.CreadoEn);
        if (dia < inicio) return false;

        return r.Repeticion.Frecuencia switch
        {
            FrecuenciaRepeticion.Diaria => true,
            FrecuenciaRepeticion.Semanal => r.Repeticion.Dias is { Count: > 0 } dias
                ? dias.Contains(dia.DayOfWeek)
                : dia.DayOfWeek == inicio.DayOfWeek,
            // Si el mes no tiene ese día (31 en abril), ocurre el último día del mes.
            FrecuenciaRepeticion.Mensual => dia.Day == Math.Min(r.Repeticion.DiaDelMes ?? inicio.Day, DateTime.DaysInMonth(dia.Year, dia.Month)),
            _ => false,
        };
    }

    /// <summary>Primer día desde <paramref name="desde"/> (inclusive) en que ocurre, o null si no ocurre en el próximo año.</summary>
    public static DateOnly? ProximaOcurrencia(Recordatorio r, DateOnly desde)
    {
        for (var i = 0; i <= DiasMaximosDeBusqueda; i++)
        {
            var dia = desde.AddDays(i);
            if (OcurreEn(r, dia)) return dia;
        }
        return null;
    }
}
