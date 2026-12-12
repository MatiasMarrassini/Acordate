namespace Acordate.Models;

/// <summary>Qué avisos ya se mandaron y cuándo fue el último chequeo. Se guarda para que sobreviva a recargas.</summary>
public sealed class EstadoAvisos
{
    public DateTime? UltimoChequeo { get; set; }
    /// <summary>Claves "{id}:{yyyy-MM-dd}" de las ocurrencias ya avisadas.</summary>
    public HashSet<string> Avisados { get; set; } = [];
    /// <summary>Avisos pospuestos que todavía no volvieron a sonar (tanda A).</summary>
    public List<Pospuesto> Pospuestos { get; set; } = [];
}

/// <summary>Un aviso pospuesto: vuelve a avisar en <see cref="Momento"/> sin tocar el recordatorio.</summary>
public sealed record Pospuesto(Guid RecordatorioId, bool Externo, DateOnly Ocurrencia, DateTime Momento, string Titulo, string Detalle, Importancia Importancia);

/// <summary>Cuánto se pospone un aviso.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<Posponer>))]
public enum Posponer { Minutos10, Hora1, Manana }
