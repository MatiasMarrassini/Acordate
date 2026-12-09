using Acordate.Models;

namespace Acordate.Storage;

public interface IAlmacenEstadoAvisos
{
    Task<EstadoAvisos> CargarAsync();
    Task GuardarAsync(EstadoAvisos estado);
}
