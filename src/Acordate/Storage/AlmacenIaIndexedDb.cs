using Acordate.Models;
using Microsoft.JSInterop;

namespace Acordate.Storage;

/// <summary>Guarda la conexión con la IA en el store "config", con la clave "ia" (fuera del backup).</summary>
public sealed class AlmacenIaIndexedDb(ModuloDb modulo) : IAlmacenIa
{
    private const string Clave = "ia";

    public async Task<ConexionIa?> CargarAsync()
    {
        var m = await modulo.ObtenerAsync();
        return await m.InvokeAsync<ConexionIa?>("getEstado", Clave);
    }

    public async Task GuardarAsync(ConexionIa conexion)
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("putEstado", Clave, conexion);
    }

    public async Task BorrarAsync()
    {
        var m = await modulo.ObtenerAsync();
        await m.InvokeVoidAsync("deleteEstado", Clave);
    }
}
