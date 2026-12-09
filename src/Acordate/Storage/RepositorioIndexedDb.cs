using Acordate.Models;
using Microsoft.JSInterop;

namespace Acordate.Storage;

public sealed class RepositorioIndexedDb<T>(ModuloDb modulo, string store) : IRepositorio<T> where T : IEntidad
{
    public async Task<IReadOnlyList<T>> ObtenerTodosAsync()
    {
        var m = await modulo.ObtenerAsync();
        return await m.InvokeAsync<List<T>>("getAll", store);
    }

    public async Task<T?> ObtenerAsync(Guid id)
    {
        var m = await modulo.ObtenerAsync();
        return await m.InvokeAsync<T?>("get", store, id);
    }

    public async Task GuardarAsync(T entidad)
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("put", store, entidad);
    }

    public async Task BorrarAsync(Guid id)
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("remove", store, id);
    }

    public async Task ReemplazarTodosAsync(IEnumerable<T> entidades)
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("replaceAll", store, entidades.ToList());
    }
}
