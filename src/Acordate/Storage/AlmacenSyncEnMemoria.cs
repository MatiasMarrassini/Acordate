using Acordate.Models;

namespace Acordate.Storage;

/// <summary>Implementación en memoria, para tests.</summary>
public sealed class AlmacenSyncEnMemoria : IAlmacenSync
{
    private EstadoSync _estado = new();

    public Task<EstadoSync> LeerAsync() => Task.FromResult(_estado);

    public Task GuardarAsync(EstadoSync estado)
    {
        _estado = estado;
        return Task.CompletedTask;
    }

    public Task BorrarAsync()
    {
        _estado = new EstadoSync();
        return Task.CompletedTask;
    }
}
