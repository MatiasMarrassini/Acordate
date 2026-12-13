using Acordate.Models;

namespace Acordate.Storage;

public interface IAlmacenSync
{
    Task<EstadoSync> LeerAsync();
    Task GuardarAsync(EstadoSync estado);
    Task BorrarAsync();
}
