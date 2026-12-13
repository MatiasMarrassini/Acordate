namespace Acordate.Services;

/// <summary>
/// Filtro por etiquetas (tanda E2): con cualquiera de las elegidas o con todas. Sin elegidas, coincide con todo.
/// </summary>
public sealed record FiltroTags(IReadOnlyList<Guid> Ids, bool Todas = false)
{
    public static readonly FiltroTags Ninguno = new([]);

    public bool Vacio => Ids.Count == 0;

    public bool Coincide(IReadOnlyCollection<Guid> etiquetas) =>
        Ids.Count == 0 || (Todas ? Ids.All(etiquetas.Contains) : Ids.Any(etiquetas.Contains));

    /// <summary>El filtro que de verdad se aplica: una etiqueta que se borró deja de filtrar.</summary>
    public FiltroTags Aplicable(EtiquetasService svc) => this with { Ids = Ids.Where(id => svc.Obtener(id) is not null).ToList() };

    public FiltroTags Alternar(Guid id) => this with { Ids = Ids.Contains(id) ? Ids.Where(x => x != id).ToList() : [.. Ids, id] };
}
