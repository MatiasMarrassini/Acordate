using Microsoft.JSInterop;

namespace Acordate.Services.Google;

/// <summary>Lo que devuelve Google Identity Services: el token y los permisos dados, o Error = "red" si no cargó.</summary>
public sealed record RespuestaGis(string? Token, int ExpiraEnSeg, string? Error, string? Scope);

/// <summary>El único lugar que habla con Google Identity Services (JS).</summary>
public interface IPuertaGis
{
    /// <summary>Null si el usuario canceló o Google necesita un clic.</summary>
    /// <param name="hint">La cuenta que se sugiere en la ventana de Google (la de la sesión), o null.</param>
    Task<RespuestaGis?> PedirAsync(string clientId, string permisos, bool interactivo, string? hint);
    Task RevocarAsync(string token);
}

public sealed class PuertaGis(IJSRuntime js) : IPuertaGis
{
    private Task<IJSObjectReference>? _modulo;

    private Task<IJSObjectReference> Modulo() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-google.js").AsTask();

    public async Task<RespuestaGis?> PedirAsync(string clientId, string permisos, bool interactivo, string? hint)
    {
        try
        {
            return await (await Modulo()).InvokeAsync<RespuestaGis?>("pedirToken", clientId, permisos, interactivo, hint);
        }
        catch (JSException e)
        {
            // Típicamente, el módulo o el script de Google no cargan (sin red).
            Console.Error.WriteLine($"Acordate: no se pudo hablar con Google: {e.Message}");
            return new RespuestaGis(null, 0, "red", null);
        }
    }

    public async Task RevocarAsync(string token) => await (await Modulo()).InvokeVoidAsync("revocar", token);
}
