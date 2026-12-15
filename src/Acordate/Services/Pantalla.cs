using Microsoft.JSInterop;

namespace Acordate.Services;

public static class Pantalla
{
    /// <summary>Por debajo de este ancho (en px) la app toma la forma de celular. Igual que las media queries del CSS.</summary>
    public const int AnchoCelular = 700;
}

/// <summary>Si la pantalla es de celular; avisa cuando cambia (girar el teléfono, achicar la ventana).</summary>
public interface IPantalla
{
    bool EsCelular { get; }
    event Action? Cambio;
    Task InicializarAsync();
}

public sealed class PantallaJs(IJSRuntime js) : IPantalla
{
    private DotNetObjectReference<PantallaJs>? _ref;

    public bool EsCelular { get; private set; }
    public event Action? Cambio;

    public async Task InicializarAsync()
    {
        _ref ??= DotNetObjectReference.Create(this);
        var modulo = await js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-util.js");
        EsCelular = await modulo.InvokeAsync<bool>("observarAncho", _ref, Pantalla.AnchoCelular);
    }

    [JSInvokable]
    public void AlCambiarAncho(bool esCelular)
    {
        if (esCelular == EsCelular) return;
        EsCelular = esCelular;
        Cambio?.Invoke();
    }
}
