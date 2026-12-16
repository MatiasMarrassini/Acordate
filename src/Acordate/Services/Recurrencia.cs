using Acordate.Models;

namespace Acordate.Services;

/// <summary>Decide en qué días ocurre un recordatorio (diseño §8.2).</summary>
public static class Recurrencia
{
    private const int DiasMaximosDeBusqueda = 366;

    /// <summary>El último día de un recordatorio sin repetición: su fecha, o su «Hasta el» si es de todo el día y dura varios días.</summary>
    public static DateOnly? UltimoDia(Recordatorio r) =>
        r.Fecha is not { } f ? null
        : r.Repeticion is null && r.Hora is null && r.FechaFin is { } fin && fin > f ? fin
        : f;

    public static bool OcurreEn(Recordatorio r, DateOnly dia)
    {
        // Constancia: un día del pasado se evalúa con la regla que regía ese día.
        foreach (var t in r.ReglasAnteriores)
        {
            if (dia > t.Hasta) continue;
            var ancla = t.Fecha ?? DateOnly.FromDateTime(r.CreadoEn);
            return t.Repeticion is null ? dia == ancla : OcurreConRegla(t.Repeticion, ancla, dia);
        }

        if (r.Repeticion is null) return r.Fecha is { } f && dia >= f && dia <= UltimoDia(r);
        return OcurreConRegla(r.Repeticion, r.Fecha ?? DateOnly.FromDateTime(r.CreadoEn), dia);
    }

    private static bool OcurreConRegla(Repeticion rep, DateOnly inicio, DateOnly dia)
    {
        if (dia < inicio) return false;

        return rep.Frecuencia switch
        {
            FrecuenciaRepeticion.Diaria => true,
            FrecuenciaRepeticion.Semanal => rep.Dias is { Count: > 0 } dias
                ? dias.Contains(dia.DayOfWeek)
                : dia.DayOfWeek == inicio.DayOfWeek,
            // Si el mes no tiene ese día (31 en abril), ocurre el último día del mes.
            FrecuenciaRepeticion.Mensual => dia.Day == Math.Min(rep.DiaDelMes ?? inicio.Day, DateTime.DaysInMonth(dia.Year, dia.Month)),
            _ => false,
        };
    }

    /// <summary>
    /// Desde cuándo existe la rutina: la fecha más vieja entre sus reglas anteriores y la actual.
    /// La regla actual rige recién después del último tramo, así que adelantar su fecha no suma días pasados.
    /// </summary>
    public static DateOnly InicioHistorico(Recordatorio r)
    {
        var creada = DateOnly.FromDateTime(r.CreadoEn);
        var inicio = r.Fecha ?? creada;
        if (r.ReglasAnteriores.Count > 0)
        {
            var rigeDesde = r.ReglasAnteriores.Max(t => t.Hasta).AddDays(1);
            if (inicio < rigeDesde) inicio = rigeDesde;
        }
        foreach (var t in r.ReglasAnteriores)
            if ((t.Fecha ?? creada) < inicio) inicio = t.Fecha ?? creada;
        return inicio;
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
