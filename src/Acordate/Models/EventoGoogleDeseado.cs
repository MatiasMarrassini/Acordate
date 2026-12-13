namespace Acordate.Models;

/// <summary>Cómo debería verse en Google el evento de un recordatorio (fase 6b). Sin hora = todo el día.</summary>
public sealed record EventoGoogleDeseado(Guid AcordateId, string Titulo, string? Descripcion, DateOnly Fecha, TimeOnly? Hora, string? Rrule, TimeOnly? HoraFin = null, DateOnly? FechaFin = null);
