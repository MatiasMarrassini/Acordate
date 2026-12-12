using Acordate.Models;

namespace Acordate.Services;

public sealed record ResultadoBusqueda(IReadOnlyList<Recordatorio> Recordatorios, IReadOnlyList<Nota> Notas, IReadOnlyList<Recordatorio> Archivo);

/// <summary>Busca en recordatorios, notas y archivo a la vez (tanda A, §4). Lógica pura.</summary>
public static class BusquedaGlobal
{
    public static ResultadoBusqueda Buscar(string? texto, IEnumerable<Recordatorio> recordatorios, IEnumerable<Nota> notas)
    {
        var t = texto?.Trim();
        if (string.IsNullOrEmpty(t)) return new ResultadoBusqueda([], [], []);

        var coinciden = recordatorios.Where(r => Coincide(r, t)).ToList();
        return new ResultadoBusqueda(
            coinciden.Where(r => !r.Archivado)
                .OrderBy(r => r.Tipo == TipoRecordatorio.Rutina)
                .ThenBy(r => r.Fecha is null)
                .ThenBy(r => r.Fecha)
                .ThenBy(r => r.Titulo, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            FormatoNota.Filtrar(FormatoNota.Ordenar(notas), t),
            coinciden.Where(r => r.Archivado).OrderByDescending(r => r.FinalizadoEn).ToList());
    }

    public static bool Coincide(Recordatorio r, string texto) =>
        Texto.Contiene(r.Titulo, texto) || Texto.Contiene(r.Descripcion, texto) || r.Historial.Any(a => Texto.Contiene(a.Texto, texto));
}
