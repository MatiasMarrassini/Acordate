using Acordate.Models;

namespace Acordate.Storage;

/// <summary>Implementación en memoria, para tests.</summary>
public sealed class AlmacenEstadoAvisosEnMemoria : IAlmacenEstadoAvisos
{
    private EstadoAvisos? _guardado;

    public Task<EstadoAvisos> CargarAsync() => Task.FromResult(_guardado ?? new EstadoAvisos());

    public Task GuardarAsync(EstadoAvisos estado)
    {
        _guardado = estado;
        return Task.CompletedTask;
    }
}
