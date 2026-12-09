namespace Acordate.Models;

/// <summary>Regla de repetición. <see cref="Dias"/> solo se usa cuando la frecuencia es semanal.</summary>
public sealed record Repeticion(FrecuenciaRepeticion Frecuencia, IReadOnlyList<DayOfWeek>? Dias = null);
