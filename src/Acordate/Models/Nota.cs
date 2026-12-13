namespace Acordate.Models;

public sealed class Nota : IEntidad
{
    public Guid Id { get; set; }
    public string Titulo { get; set; } = "";
    /// <summary>Texto plano de la nota (lo que se busca). Con formato, es el texto del documento.</summary>
    public string Cuerpo { get; set; } = "";
    /// <summary>Documento de Quill (Delta, JSON) con el formato; null en las notas viejas.</summary>
    public string? Formato { get; set; }
    public bool Fijada { get; set; }
    /// <summary>Ids de sus tags (ver <see cref="Etiqueta"/>).</summary>
    public List<Guid> Etiquetas { get; set; } = [];
    public string? Color { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
    /// <summary>Último cambio de cualquier tipo (para juntar con Drive); fijar y el color también cuentan.</summary>
    public DateTime ModificadoEn { get; set; }
}
