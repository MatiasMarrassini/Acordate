namespace Acordate.Models;

/// <summary>
/// Regla de repetición. <see cref="Dias"/> solo se usa cuando la frecuencia es semanal.
/// <see cref="DiaDelMes"/> fija el día de una repetición mensual: así, completar el 31 de enero
/// (que pasa al 28 de febrero) no corre el día para siempre. Si es null, se usa el día de la fecha.
/// </summary>
public sealed record Repeticion(FrecuenciaRepeticion Frecuencia, IReadOnlyList<DayOfWeek>? Dias = null, int? DiaDelMes = null);
