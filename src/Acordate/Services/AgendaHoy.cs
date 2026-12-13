using Acordate.Models;

namespace Acordate.Services;

public sealed record AgendaDeHoy(
    IReadOnlyList<Recordatorio> Atrasados,
    IReadOnlyList<Recordatorio> ConHora,
    IReadOnlyList<Recordatorio> TodoElDia,
    IReadOnlyList<Recordatorio> Rutinas)
{
    public bool Vacia => Atrasados.Count + ConHora.Count + TodoElDia.Count + Rutinas.Count == 0;
}

/// <summary>Lo de la pestaña «Hoy» (tanda E3, punto 21): atrasado, de hoy con hora, de hoy todo el día y las rutinas de hoy.</summary>
public static class AgendaHoy
{
    public static AgendaDeHoy Armar(IEnumerable<Recordatorio> activos, DateOnly hoy)
    {
        var lista = activos.Where(r => !r.Archivado).ToList();
        // Las rutinas van solo en su sección, aunque además tengan fecha hoy.
        var tareas = lista.Where(r => r.Tipo != TipoRecordatorio.Rutina && r.Estado != EstadoTablero.Finalizado).ToList();

        var atrasados = tareas.Where(r => Recurrencia.UltimoDia(r) is { } ultimo && ultimo < hoy)
            .OrderBy(r => r.Fecha).ThenBy(r => r.Hora).ToList();
        // Una que se repite y quedó atrasada también «ocurre» hoy: va solo en Atrasado.
        var deHoy = tareas.Where(r => Recurrencia.OcurreEn(r, hoy) && !atrasados.Contains(r)).ToList();
        return new AgendaDeHoy(
            atrasados,
            deHoy.Where(r => r.Hora is not null).OrderBy(r => r.Hora).ThenByDescending(r => r.Importancia).ToList(),
            deHoy.Where(r => r.Hora is null).OrderByDescending(r => r.Importancia).ThenBy(r => r.Titulo).ToList(),
            AgendaInicio.RutinasDeHoy(lista, hoy));
    }
}
