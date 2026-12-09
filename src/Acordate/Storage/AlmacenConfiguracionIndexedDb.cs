using Acordate.Models;
using Microsoft.JSInterop;

namespace Acordate.Storage;

public sealed class AlmacenConfiguracionIndexedDb(ModuloDb modulo) : IAlmacenConfiguracion
{
    public async Task<Configuracion?> CargarAsync()
    {
        var m = await modulo.ObtenerAsync();
        return await m.InvokeAsync<Configuracion?>("getConfig");
    }

    public async Task GuardarAsync(Configuracion configuracion)
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("putConfig", configuracion);
    }
}
