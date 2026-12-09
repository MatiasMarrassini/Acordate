using Microsoft.JSInterop;

namespace Acordate.Storage;

/// <summary>Carga perezosa y única del módulo JS de IndexedDB, compartida por los repositorios.</summary>
public sealed class ModuloDb(IJSRuntime js)
{
    private Task<IJSObjectReference>? _modulo;

    public Task<IJSObjectReference> ObtenerAsync() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-db.js").AsTask();
}
