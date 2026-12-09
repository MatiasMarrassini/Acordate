namespace Acordate.Models;

public sealed class Nota : IEntidad
{
    public Guid Id { get; set; }
    public string Titulo { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public bool Fijada { get; set; }
    public string? Color { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
}
