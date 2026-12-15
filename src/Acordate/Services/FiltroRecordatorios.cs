using Acordate.Models;

namespace Acordate.Services;

public enum FiltroFecha { Cualquiera, Vencidos, SinFecha }

/// <summary>Los filtros de Recordatorios (tanda F2): etiquetas, importancia y fecha. Vacíos, dejan pasar todo.</summary>
public sealed record FiltroRecordatorios(FiltroTags Tags, IReadOnlyList<Importancia> Importancias, FiltroFecha Fecha)
{
    public static readonly FiltroRecordatorios Ninguno = new(FiltroTags.Ninguno, [], FiltroFecha.Cualquiera);

    /// <summary>Cuántos filtros hay puestos (para el «Filtros (2)» del botón).</summary>
    public int Activos => (Tags.Vacio ? 0 : 1) + (Importancias.Count > 0 ? 1 : 0) + (Fecha != FiltroFecha.Cualquiera ? 1 : 0);

    /// <summary>La importancia que lleva lo nuevo creado con el filtro puesto: la más alta elegida, así no desaparece.</summary>
    public Importancia? ImportanciaParaNuevo => Importancias.Count > 0 ? Importancias.Max() : null;

    public FiltroRecordatorios AlternarImportancia(Importancia i) => this with
    {
        Importancias = Importancias.Contains(i) ? [.. Importancias.Where(x => x != i)] : [.. Importancias.Append(i).Order()],
    };

    public bool Coincide(Recordatorio r, DateOnly hoy) =>
        Tags.Coincide(r.Etiquetas)
        && (Importancias.Count == 0 || Importancias.Contains(r.Importancia))
        && Fecha switch
        {
            // Vencido: con fecha pasada y sin terminar. Las rutinas no se vencen.
            FiltroFecha.Vencidos => r.Fecha is { } f && f < hoy && r.Estado != EstadoTablero.Finalizado && r.Tipo != TipoRecordatorio.Rutina,
            FiltroFecha.SinFecha => r.Fecha is null,
            _ => true,
        };
}
