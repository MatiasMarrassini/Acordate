namespace Acordate.Models;

/// <summary>
/// Un evento del calendario «Acordate» tal como vino de Google (fase 6b). Fecha y hora en hora local; sin hora = todo el día.
/// <see cref="EsSerie"/>: tiene recurrence. <see cref="EsOcurrencia"/>: es una ocurrencia suelta de una serie (recurringEventId).
/// </summary>
public sealed record EventoRemoto(
    string Id, string Etag, bool Cancelado, string Titulo, DateOnly? Fecha, TimeOnly? Hora,
    bool EsSerie, bool EsOcurrencia, DateTime Actualizado, Guid? AcordateId, TimeOnly? HoraFin = null, DateOnly? FechaFin = null);
