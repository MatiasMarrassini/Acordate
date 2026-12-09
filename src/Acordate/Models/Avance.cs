namespace Acordate.Models;

/// <summary>Entrada del historial de avances de una card.</summary>
public sealed class Avance
{
    public DateTime Fecha { get; set; }
    public string Texto { get; set; } = "";
}
