namespace Acordate.Models;

/// <summary>Un tag: agrupa recordatorios y notas de un mismo tema (diseño de tags). Vive en la Configuración.</summary>
public sealed record Etiqueta(Guid Id, string Nombre, string Color, DateTime ModificadoEn = default);
