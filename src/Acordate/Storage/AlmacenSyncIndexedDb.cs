using Acordate.Models;
using Microsoft.JSInterop;

namespace Acordate.Storage;

/// <summary>Guarda el estado de la sincronización con Drive en el store "config", con la clave "sync" (fuera del backup).</summary>
public sealed class AlmacenSyncIndexedDb(ModuloDb modulo) : IAlmacenSync
{
    private const string Clave = "sync";

    public async Task<EstadoSync> LeerAsync()
    {
        var m = await modulo.ObtenerAsync();
        return await m.InvokeAsync<EstadoSync?>("getEstado", Clave) ?? new EstadoSync();
    }

    public async Task GuardarAsync(EstadoSync estado)
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("putEstado", Clave, estado);
    }

    public async Task BorrarAsync()
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("deleteEstado", Clave);
    }
}
