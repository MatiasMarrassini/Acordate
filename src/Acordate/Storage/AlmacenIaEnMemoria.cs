using Acordate.Models;

namespace Acordate.Storage;

/// <summary>Implementación en memoria, para tests.</summary>
public sealed class AlmacenIaEnMemoria : IAlmacenIa
{
    private ConexionIa? _guardada;

    public Task<ConexionIa?> CargarAsync() => Task.FromResult(_guardada);

    public Task GuardarAsync(ConexionIa conexion)
    {
        _guardada = conexion;
        return Task.CompletedTask;
    }

    public Task BorrarAsync()
    {
        _guardada = null;
        return Task.CompletedTask;
    }
}
