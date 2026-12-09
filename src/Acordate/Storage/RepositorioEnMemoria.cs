using Acordate.Models;

namespace Acordate.Storage;

/// <summary>Implementación en memoria, para tests.</summary>
public sealed class RepositorioEnMemoria<T> : IRepositorio<T> where T : IEntidad
{
    private readonly Dictionary<Guid, T> _datos = [];

    public Task<IReadOnlyList<T>> ObtenerTodosAsync() =>
        Task.FromResult<IReadOnlyList<T>>(_datos.Values.ToList());

    public Task<T?> ObtenerAsync(Guid id) =>
        Task.FromResult(_datos.TryGetValue(id, out var e) ? e : default);

    public Task GuardarAsync(T entidad)
    {
        _datos[entidad.Id] = entidad;
        return Task.CompletedTask;
    }

    public Task BorrarAsync(Guid id)
    {
        _datos.Remove(id);
        return Task.CompletedTask;
    }

    public Task ReemplazarTodosAsync(IEnumerable<T> entidades)
    {
        var nuevas = entidades.ToList();
        _datos.Clear();
        foreach (var e in nuevas) _datos[e.Id] = e;
        return Task.CompletedTask;
    }
}
