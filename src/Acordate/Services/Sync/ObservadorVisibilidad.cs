using Microsoft.JSInterop;

namespace Acordate.Services.Sync;

/// <summary>Al volver a la pestaña o a la ventana de Acordate, sincroniza con Drive (diseño de Drive, «Cuándo sincroniza»).</summary>
public sealed class ObservadorVisibilidad(IJSRuntime js, SincronizacionDrive drive)
{
    private DotNetObjectReference<ObservadorVisibilidad>? _ref;

    public async Task IniciarAsync()
    {
        _ref ??= DotNetObjectReference.Create(this);
        var modulo = await js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-util.js");
        await modulo.InvokeVoidAsync("escucharVisibilidad", _ref);
    }

    [JSInvokable]
    public async Task AlVolver()
    {
        try { await drive.SincronizarAsync(); }
        catch (Exception e) { Console.Error.WriteLine($"Acordate: falló la sincronización con Drive: {e}"); }
    }
}
