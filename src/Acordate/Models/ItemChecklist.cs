namespace Acordate.Models;

/// <summary>Un paso tildable dentro de un recordatorio (tanda D). No viaja a Google.</summary>
public sealed class ItemChecklist
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Texto { get; set; } = "";
    public bool Hecho { get; set; }
}
