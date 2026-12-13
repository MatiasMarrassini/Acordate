using Microsoft.JSInterop;

namespace Acordate.Services;

public enum PermisoNotificaciones { NoSoportado, Pendiente, Concedido, Denegado }

/// <summary>Notificaciones del sistema a través de la API Notification del navegador.</summary>
public interface INotificadorNavegador
{
    Task<PermisoNotificaciones> PermisoAsync();
    Task<PermisoNotificaciones> PedirPermisoAsync();
    /// <summary>Muestra una notificación. Al hacerle clic se abre <paramref name="destino"/>, una dirección relativa de la app
    /// («recordatorios?abrir={id}», «calendario?dia=2026-12-09», «recordatorios»).</summary>
    Task MostrarAsync(string titulo, string cuerpo, string tag, string destino);
}

public sealed class NotificadorJs(IJSRuntime js) : INotificadorNavegador
{
    private Task<IJSObjectReference>? _modulo;

    private Task<IJSObjectReference> Modulo() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-notif.js").AsTask();

    public async Task<PermisoNotificaciones> PermisoAsync() =>
        Convertir(await (await Modulo()).InvokeAsync<string>("permiso"));

    public async Task<PermisoNotificaciones> PedirPermisoAsync() =>
        Convertir(await (await Modulo()).InvokeAsync<string>("pedirPermiso"));

    public async Task MostrarAsync(string titulo, string cuerpo, string tag, string destino) =>
        await (await Modulo()).InvokeVoidAsync("mostrar", titulo, cuerpo, tag, destino);

    private static PermisoNotificaciones Convertir(string valor) => valor switch
    {
        "granted" => PermisoNotificaciones.Concedido,
        "denied" => PermisoNotificaciones.Denegado,
        "default" => PermisoNotificaciones.Pendiente,
        _ => PermisoNotificaciones.NoSoportado,
    };
}
