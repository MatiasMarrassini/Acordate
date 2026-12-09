namespace Acordate.Models;

public interface IEntidad
{
    Guid Id { get; }
    DateTime ActualizadoEn { get; set; }
}
