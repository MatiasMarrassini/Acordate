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

    /// <summary>Igual, y si <paramref name="posponible"/>, con los botones «10 min» y «1 hora» (tanda E3).</summary>
    Task MostrarAsync(string titulo, string cuerpo, string tag, string destino, bool posponible) => MostrarAsync(titulo, cuerpo, tag, destino);

    /// <summary>Avisa cuando se toca «10 min» o «1 hora» en una notificación: el tag y los minutos.</summary>
    Task EscucharAccionesAsync(Func<string, int, Task> alPosponer) => Task.CompletedTask;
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

    public Task MostrarAsync(string titulo, string cuerpo, string tag, string destino) => MostrarAsync(titulo, cuerpo, tag, destino, false);

    public async Task MostrarAsync(string titulo, string cuerpo, string tag, string destino, bool posponible) =>
        await (await Modulo()).InvokeVoidAsync("mostrar", titulo, cuerpo, tag, destino, posponible);

    private DotNetObjectReference<OyenteAcciones>? _oyente;

    public async Task EscucharAccionesAsync(Func<string, int, Task> alPosponer)
    {
        if (_oyente is not null) return;
        _oyente = DotNetObjectReference.Create(new OyenteAcciones(alPosponer));
        await (await Modulo()).InvokeVoidAsync("escuchar", _oyente);
    }

    public sealed class OyenteAcciones(Func<string, int, Task> alPosponer)
    {
        [JSInvokable]
        public Task Posponer(string tag, int minutos) => alPosponer(tag, minutos);
    }

    private static PermisoNotificaciones Convertir(string valor) => valor switch
    {
        "granted" => PermisoNotificaciones.Concedido,
        "denied" => PermisoNotificaciones.Denegado,
        "default" => PermisoNotificaciones.Pendiente,
        _ => PermisoNotificaciones.NoSoportado,
    };
}
