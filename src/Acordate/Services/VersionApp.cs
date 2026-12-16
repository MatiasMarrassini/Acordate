using Microsoft.JSInterop;

namespace Acordate.Services;

/// <summary>
/// Versión nueva publicada. El navegador la baja sola pero la deja esperando hasta que se cierren todas las pestañas
/// de Acordate (con el navegador siempre abierto, nunca); acá se avisa y se cambia cuando el usuario toca «Actualizar».
/// </summary>
public sealed class VersionApp(IJSRuntime js)
{
    private DotNetObjectReference<VersionApp>? _ref;
    private Task<IJSObjectReference>? _modulo;

    public bool HayNueva { get; private set; }
    public event Action? Cambio;

    private Task<IJSObjectReference> Modulo() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-version.js").AsTask();

    public async Task IniciarAsync()
    {
        _ref ??= DotNetObjectReference.Create(this);
        await (await Modulo()).InvokeVoidAsync("vigilar", _ref);
    }

    [JSInvokable]
    public void NuevaVersion()
    {
        if (HayNueva) return;
        HayNueva = true;
        Cambio?.Invoke();
    }

    /// <summary>Pasa a la versión nueva y recarga la página.</summary>
    public async Task ActualizarAsync() => await (await Modulo()).InvokeVoidAsync("actualizar");
}
