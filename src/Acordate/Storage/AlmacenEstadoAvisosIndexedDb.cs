using Acordate.Models;
using Microsoft.JSInterop;

namespace Acordate.Storage;

/// <summary>Guarda el estado de los avisos en el store "config", con la clave "avisos".</summary>
public sealed class AlmacenEstadoAvisosIndexedDb(ModuloDb modulo) : IAlmacenEstadoAvisos
{
    private const string Clave = "avisos";

    public async Task<EstadoAvisos> CargarAsync()
    {
        var m = await modulo.ObtenerAsync();
        return await m.InvokeAsync<EstadoAvisos?>("getEstado", Clave) ?? new EstadoAvisos();
    }

    public async Task GuardarAsync(EstadoAvisos estado)
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("putEstado", Clave, estado);
    }
}
