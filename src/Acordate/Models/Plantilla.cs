namespace Acordate.Models;

/// <summary>Un recordatorio guardado para repetirlo (tanda E4, punto 23). No lleva fechas; los pasos van sin tildar.</summary>
public sealed record Plantilla
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Nombre { get; init; } = "";
    public string Titulo { get; init; } = "";
    public string Descripcion { get; init; } = "";
    public string? DescripcionFormato { get; init; }
    public Importancia Importancia { get; init; }
    public TipoRecordatorio Tipo { get; init; }
    public TimeOnly? Hora { get; init; }
    public TimeOnly? HoraFin { get; init; }
    public Repeticion? Repeticion { get; init; }
    public bool Notificar { get; init; }
    public AvisoAnticipado AvisoAnticipado { get; init; }
    public IReadOnlyList<string> Checklist { get; init; } = [];
    public IReadOnlyList<Guid> Etiquetas { get; init; } = [];
    /// <summary>Último cambio (para juntar con Drive).</summary>
    public DateTime ModificadoEn { get; init; }
}
