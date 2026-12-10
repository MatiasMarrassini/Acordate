namespace Acordate.Models;

/// <summary>Un calendario de la cuenta de Google, como lo devuelve calendarList.</summary>
public sealed record CalendarioGoogle(string Id, string Nombre, string? Color, bool Principal, bool EsPropietario = false);
