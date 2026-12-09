using Acordate.Models;

namespace Acordate.Storage;

/// <summary>Implementación en memoria, para tests.</summary>
public sealed class AlmacenConfiguracionEnMemoria : IAlmacenConfiguracion
{
    private Configuracion? _guardada;

    public Task<Configuracion?> CargarAsync() => Task.FromResult(_guardada);

    public Task GuardarAsync(Configuracion configuracion)
    {
        _guardada = configuracion;
        return Task.CompletedTask;
    }
}
