using Acordate.Models;

namespace Acordate.Services;

/// <summary>Días que muestra el calendario del Inicio. En la vista Mes, las celdas vacías ubican el día 1 bajo su día de la semana.</summary>
public sealed record RangoCalendario(DateOnly Desde, DateOnly Hasta, int CeldasVaciasAlInicio);

/// <summary>Qué muestra el Inicio (diseño §7): calendario, "Lo importante" y "Rutina de hoy". Lógica pura.</summary>
public static class AgendaInicio
{
    public static RangoCalendario Rango(VistaInicio vista, DateOnly hoy, DayOfWeek primerDia)
    {
        if (vista == VistaInicio.Mes)
        {
            var primero = new DateOnly(hoy.Year, hoy.Month, 1);
            var ultimo = primero.AddDays(DateTime.DaysInMonth(hoy.Year, hoy.Month) - 1);
            return new RangoCalendario(primero, ultimo, DiasDesdeElPrimero(primero.DayOfWeek, primerDia));
        }

        // Semana: esta semana. 2 semanas (configuraciones viejas y la pestaña Etiquetas): esta y la siguiente.
        var inicio = hoy.AddDays(-DiasDesdeElPrimero(hoy.DayOfWeek, primerDia));
        return new RangoCalendario(inicio, inicio.AddDays(vista == VistaInicio.Semana ? 6 : 13), 0);
    }

    public static IReadOnlyList<DayOfWeek> DiasDeLaSemana(DayOfWeek primerDia) =>
        Enumerable.Range(0, 7).Select(i => (DayOfWeek)(((int)primerDia + i) % 7)).ToList();

    public static IReadOnlyDictionary<DateOnly, IReadOnlyList<Recordatorio>> EventosPorDia(
        IEnumerable<Recordatorio> todos, DateOnly desde, DateOnly hasta, bool incluirRutinas = false)
    {
        var porDia = new Dictionary<DateOnly, List<Recordatorio>>();
        foreach (var r in todos)
        {
            if (r.Archivado || (r.Tipo == TipoRecordatorio.Rutina && !incluirRutinas) || r.Estado == EstadoTablero.Finalizado)
                continue;

            if (r.Repeticion is null)
            {
                // Uno de varios días se ve en cada día del rango.
                if (r.Fecha is { } fecha && Recurrencia.UltimoDia(r) is { } ultimo)
                    for (var d = fecha > desde ? fecha : desde; d <= ultimo && d <= hasta; d = d.AddDays(1)) Agregar(d, r);
                continue;
            }

            // Un repetido sin fecha arranca el día que se creó (la misma regla que usan Recurrencia y los avisos).
            var inicio = r.Fecha ?? DateOnly.FromDateTime(r.CreadoEn);
            for (var d = inicio > desde ? inicio : desde; d <= hasta; d = d.AddDays(1))
                if (Recurrencia.OcurreEn(r, d)) Agregar(d, r);
        }

        return porDia.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<Recordatorio>)kv.Value
                .OrderBy(r => r.Hora is not null).ThenBy(r => r.Hora).ThenByDescending(r => r.Importancia)
                .ToList());

        void Agregar(DateOnly dia, Recordatorio r)
        {
            if (!porDia.TryGetValue(dia, out var lista)) porDia[dia] = lista = [];
            lista.Add(r);
        }
    }

    /// <summary>
    /// Importantes y Generales pendientes o en curso con fecha, más cualquiera Alta o Urgente.
    /// Las rutinas quedan afuera: tienen su propio panel. Orden: de Urgente a Baja, después la fecha más cercana.
    /// </summary>
    public static IReadOnlyList<Recordatorio> LoImportante(IEnumerable<Recordatorio> todos) =>
        todos
            .Where(r => !r.Archivado && r.Tipo != TipoRecordatorio.Rutina && r.Estado != EstadoTablero.Finalizado
                        && (r.Fecha is not null || r.Importancia >= Importancia.Alta))
            .OrderByDescending(r => r.Importancia)
            .ThenBy(r => r.Fecha is null).ThenBy(r => r.Fecha)
            .ThenBy(r => r.Hora is not null).ThenBy(r => r.Hora)
            .ThenBy(r => r.Orden)
            .ToList();

    /// <summary>Lo importante sin lo de hoy ni lo atrasado (para Hoy, que eso ya lo muestra al lado).</summary>
    public static IReadOnlyList<Recordatorio> LoImportanteMasAdelante(IEnumerable<Recordatorio> todos, DateOnly hoy) =>
        LoImportante(todos).Where(r => r.Fecha is null || r.Fecha > hoy).ToList();

    /// <summary>Lo importante de hoy: primero lo de todo el día y después por hora.</summary>
    public static IReadOnlyList<Recordatorio> LoImportanteDeHoy(IEnumerable<Recordatorio> todos, DateOnly hoy) =>
        LoImportante(todos).Where(r => r.Fecha == hoy)
            .OrderBy(r => r.Hora is not null).ThenBy(r => r.Hora)
            .ToList();

    public static IReadOnlyList<Recordatorio> RutinasDeHoy(IEnumerable<Recordatorio> todos, DateOnly hoy) =>
        todos
            .Where(r => r.Tipo == TipoRecordatorio.Rutina && !r.Archivado && Recurrencia.OcurreEn(r, hoy))
            .OrderBy(r => r.Hora is null).ThenBy(r => r.Hora)
            .ThenBy(r => r.Titulo, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    private static int DiasDesdeElPrimero(DayOfWeek dia, DayOfWeek primerDia) => ((int)dia - (int)primerDia + 7) % 7;

    /// <summary>Eventos de Google por día: un evento de varios días aparece en cada día que abarca (diseño §11.2).</summary>
    public static IReadOnlyDictionary<DateOnly, IReadOnlyList<EventoExterno>> ExternosPorDia(
        IEnumerable<EventoExterno> externos, DateOnly desde, DateOnly hasta)
    {
        var porDia = new Dictionary<DateOnly, List<EventoExterno>>();
        foreach (var e in externos)
        {
            var primero = e.PrimerDia < desde ? desde : e.PrimerDia;
            var ultimo = e.UltimoDia > hasta ? hasta : e.UltimoDia;
            for (var d = primero; d <= ultimo; d = d.AddDays(1))
            {
                if (!porDia.TryGetValue(d, out var lista)) porDia[d] = lista = [];
                lista.Add(e);
            }
        }

        return porDia.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<EventoExterno>)kv.Value
                .OrderByDescending(e => e.TodoElDia).ThenBy(e => e.Inicio).ThenBy(e => e.Titulo, StringComparer.CurrentCultureIgnoreCase)
                .ToList());
    }
}
