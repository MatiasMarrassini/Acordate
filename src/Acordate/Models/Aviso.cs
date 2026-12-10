namespace Acordate.Models;

/// <summary>Un aviso para una ocurrencia concreta de un recordatorio.</summary>
public sealed record Aviso(Guid RecordatorioId, DateOnly Ocurrencia, DateTime Momento, string Titulo, string Detalle, Importancia Importancia)
{
    /// <summary>Identifica la ocurrencia: sirve para no avisar dos veces lo mismo.</summary>
    public string Clave => $"{RecordatorioId}:{Ocurrencia:yyyy-MM-dd}";

    /// <summary>Viene de un evento de Google (no hay recordatorio que abrir).</summary>
    public bool Externo { get; init; }
}
