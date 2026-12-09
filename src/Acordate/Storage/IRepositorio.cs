using Acordate.Models;

namespace Acordate.Storage;

public interface IRepositorio<T> where T : IEntidad
{
    Task<IReadOnlyList<T>> ObtenerTodosAsync();
    Task<T?> ObtenerAsync(Guid id);
    /// <summary>Inserta o actualiza.</summary>
    Task GuardarAsync(T entidad);
    Task BorrarAsync(Guid id);
    /// <summary>Reemplaza todo el contenido de este repositorio de forma atómica (usado al importar).</summary>
    Task ReemplazarTodosAsync(IEnumerable<T> entidades);
}
