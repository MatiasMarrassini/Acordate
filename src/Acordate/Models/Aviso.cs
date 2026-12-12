namespace Acordate.Models;

/// <summary>Un aviso para una ocurrencia concreta de un recordatorio.</summary>
public sealed record Aviso(Guid RecordatorioId, DateOnly Ocurrencia, DateTime Momento, string Titulo, string Detalle, Importancia Importancia)
{
    /// <summary>Identifica la ocurrencia: sirve para no avisar dos veces lo mismo.</summary>
    public string Clave => PospuestoPara is { } p
        ? $"{RecordatorioId}:p{p:yyyyMMddHHmm}:{Ocurrencia:yyyy-MM-dd}"
        : $"{RecordatorioId}:{Ocurrencia:yyyy-MM-dd}";

    /// <summary>Es un aviso pospuesto que vuelve a sonar a esta hora: tiene su propia clave para no chocar con el original.</summary>
    public DateTime? PospuestoPara { get; init; }

    /// <summary>Viene de un evento de Google (no hay recordatorio que abrir).</summary>
    public bool Externo { get; init; }
}
