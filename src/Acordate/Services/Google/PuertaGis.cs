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

    /// <summary>
    /// Deja preparada la renovación para el próximo clic del usuario: Google necesita abrir una ventanita (que se cierra sola)
    /// y el navegador la bloquea si no hubo un clic. Al renovarse, avisa con <see cref="Renovado"/>.
    /// </summary>
    Task RenovarAlTocarAsync(string clientId, string permisos, string? hint);
    /// <summary>«Salir»: lo preparado ya no se hace.</summary>
    Task CancelarRenovacionAsync();

    /// <summary>
    /// Deja todo listo para que los botones marcados con <c>data-google-ventana</c> abran la ventana de Google en el toque mismo.
    /// Safari (iPhone) bloquea la ventana si se abre después de esperar algo; el pedido siguiente con ventana usa la ya abierta.
    /// </summary>
    Task PrepararVentanaAsync(string clientId, string permisos, string? hint);
    event Action<RespuestaGis>? Renovado;
}

public sealed class PuertaGis(IJSRuntime js) : IPuertaGis
{
    private Task<IJSObjectReference>? _modulo;
    private DotNetObjectReference<PuertaGis>? _yo;

    public event Action<RespuestaGis>? Renovado;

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

    public async Task RenovarAlTocarAsync(string clientId, string permisos, string? hint)
    {
        try
        {
            _yo ??= DotNetObjectReference.Create(this);
            await (await Modulo()).InvokeVoidAsync("renovarAlTocar", clientId, permisos, hint, _yo);
        }
        catch (JSException e) { Console.Error.WriteLine($"Acordate: no se pudo preparar la renovación de Google: {e.Message}"); }
    }

    public async Task PrepararVentanaAsync(string clientId, string permisos, string? hint)
    {
        try { await (await Modulo()).InvokeVoidAsync("prepararVentana", clientId, permisos, hint); }
        catch (JSException e) { Console.Error.WriteLine($"Acordate: no se pudo preparar la ventana de Google: {e.Message}"); }
    }

    public async Task CancelarRenovacionAsync()
    {
        try { await (await Modulo()).InvokeVoidAsync("cancelarRenovacion"); }
        catch (JSException e) { Console.Error.WriteLine($"Acordate: no se pudo cancelar la renovación de Google: {e.Message}"); }
    }

    [JSInvokable]
    public void TokenRenovado(string token, int expiraEnSeg, string? scope) =>
        Renovado?.Invoke(new RespuestaGis(token, expiraEnSeg, null, scope));
}
