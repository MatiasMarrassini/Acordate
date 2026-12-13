using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services.Sync;

/// <summary>Anota los borrados definitivos para que la sincronización con Drive no los haga volver desde otro dispositivo.</summary>
public sealed class RegistroBorrados(IAlmacenSync almacen, TimeProvider tiempo)
{
    private readonly SemaphoreSlim _escritura = new(1, 1);

    public event Action? Cambio;

    public Task AnotarAsync(TipoBorrado tipo, Guid id) =>
        CambiarAsync(b => [.. b.Where(x => x.Id != id), new Borrado(tipo, id, tiempo.GetUtcNow().UtcDateTime)]);

    /// <summary>Deshacer un borrado.</summary>
    public Task QuitarAsync(Guid id) => CambiarAsync(b => [.. b.Where(x => x.Id != id)]);

    /// <summary>
    /// Toda escritura del estado de sincronización pasa por acá, con el mismo candado que los borrados:
    /// así ninguna pisa un borrado anotado mientras tanto. No avisa <see cref="Cambio"/>.
    /// </summary>
    public async Task ActualizarAsync(Func<EstadoSync, EstadoSync> cambio)
    {
        await _escritura.WaitAsync();
        try
        {
            await almacen.GuardarAsync(cambio(await almacen.LeerAsync()));
        }
        finally
        {
            _escritura.Release();
        }
    }

    private async Task CambiarAsync(Func<IReadOnlyList<Borrado>, IReadOnlyList<Borrado>> cambio)
    {
        await _escritura.WaitAsync();
        try
        {
            var e = await almacen.LeerAsync();
            await almacen.GuardarAsync(e with { Borrados = cambio(e.Borrados) });
        }
        finally
        {
            _escritura.Release();
        }
        Cambio?.Invoke();
    }
}
