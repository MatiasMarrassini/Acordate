namespace Acordate.Models;

/// <summary>Qué avisos ya se mandaron y cuándo fue el último chequeo. Se guarda para que sobreviva a recargas.</summary>
public sealed class EstadoAvisos
{
    public DateTime? UltimoChequeo { get; set; }
    /// <summary>Claves "{id}:{yyyy-MM-dd}" de las ocurrencias ya avisadas.</summary>
    public HashSet<string> Avisados { get; set; } = [];
}
