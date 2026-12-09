using Acordate.Models;

namespace Acordate.Storage;

public interface IAlmacenConfiguracion
{
    Task<Configuracion?> CargarAsync();
    Task GuardarAsync(Configuracion configuracion);
}
