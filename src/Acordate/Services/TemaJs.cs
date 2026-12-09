using Microsoft.JSInterop;

namespace Acordate.Services;

/// <summary>Carga perezosa del módulo JS de temas.</summary>
public sealed class ModuloTema(IJSRuntime js)
{
    private Task<IJSObjectReference>? _modulo;

    public Task<IJSObjectReference> ObtenerAsync() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-tema.js").AsTask();
}

public sealed class PreferenciaSistemaJs(ModuloTema modulo) : IPreferenciaSistema
{
    private Func<bool, Task>? _alCambiar;

    public async Task<bool> EsOscuroAsync() =>
        await (await modulo.ObtenerAsync()).InvokeAsync<bool>("sistemaOscuro");

    public async Task SuscribirAsync(Func<bool, Task> alCambiar)
    {
        _alCambiar = alCambiar;
        await (await modulo.ObtenerAsync()).InvokeVoidAsync("suscribir", DotNetObjectReference.Create(this));
    }

    [JSInvokable]
    public Task SistemaCambio(bool oscuro) => _alCambiar?.Invoke(oscuro) ?? Task.CompletedTask;
}

public sealed class TemaDomJs(ModuloTema modulo) : ITemaDom
{
    public async Task AplicarAsync(bool esOscuro) =>
        await (await modulo.ObtenerAsync()).InvokeVoidAsync("aplicar", esOscuro);
}
