using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services.Sync;

/// <summary>Anota los borrados definitivos para que la sincronización con Drive no los haga volver desde otro dispositivo.</summary>
public sealed class RegistroBorrados(IAlmacenSync almacen, TimeProvider tiempo)
{
    private readonly SemaphoreSlim _escritura = new(1, 1);

    public event Action? Cambio;

    public Task AnotarAsync(TipoBorrado tipo, Guid id) =>
        CambiarAsync(b => [.. b.Where(x => x.Id != id), new Borrado(tipo, id, tiempo.GetLocalNow().DateTime)]);

    /// <summary>Deshacer un borrado.</summary>
    public Task QuitarAsync(Guid id) => CambiarAsync(b => [.. b.Where(x => x.Id != id)]);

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
