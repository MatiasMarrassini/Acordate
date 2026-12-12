using Acordate.Models;

namespace Acordate.Storage;

public interface IAlmacenIa
{
    Task<ConexionIa?> CargarAsync();
    Task GuardarAsync(ConexionIa conexion);
    Task BorrarAsync();
}
