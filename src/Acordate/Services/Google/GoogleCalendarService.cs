using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services.Google;

/// <summary>
/// Conexión con Google Calendar y caché local de los eventos de los calendarios elegidos (diseño §11.2, fase 6a: solo lectura).
/// La sincronización automática nunca abre ventanas: si el token no se puede renovar en silencio, queda en "Reconectar".
/// </summary>
public sealed class GoogleCalendarService(IClienteGoogle cliente, IRepositorio<EventoExterno> cache, ConfiguracionService cfg, TimeProvider tiempo)
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MargenToken = TimeSpan.FromMinutes(2);

    private bool _sincronizando;
    private DateTime? _ultimoIntento;

    public EstadoGoogle Estado { get; private set; } = cliente.Configurado ? EstadoGoogle.Desconectado : EstadoGoogle.SinConfigurar;
    public string? MensajeError { get; private set; }
    public DateTime? UltimaSync { get; private set; }
    public IReadOnlyList<CalendarioGoogle> Calendarios { get; private set; } = [];

    public event Action? Cambio;

    private DateTime Ahora => tiempo.GetLocalNow().DateTime;

    /// <summary>Desde el día 1 del mes anterior hasta hoy + 6 meses.</summary>
    public static (DateTime Desde, DateTime Hasta) Ventana(DateOnly hoy)
    {
        var mesAnterior = new DateOnly(hoy.Year, hoy.Month, 1).AddMonths(-1);
        return (mesAnterior.ToDateTime(TimeOnly.MinValue), hoy.AddMonths(6).ToDateTime(TimeOnly.MinValue));
    }

    public async Task<IReadOnlyList<EventoExterno>> EventosAsync()
    {
        var elegidos = cfg.Actual.CalendariosGoogle;
        return (await cache.ObtenerTodosAsync()).Where(e => elegidos.Contains(e.CalendarioId)).ToList();
    }

    public async Task IniciarAsync()
    {
        if (!cliente.Configurado) { Cambiar(EstadoGoogle.SinConfigurar); return; }
        if (!cfg.Actual.GoogleConectado) { Cambiar(EstadoGoogle.Desconectado); return; }

        if (await cliente.PedirTokenAsync(interactivo: false))
        {
            Cambiar(EstadoGoogle.Conectado);
            await SincronizarAsync();
        }
        else
        {
            Cambiar(EstadoGoogle.Reconectar);
        }
    }

    public async Task ConectarAsync()
    {
        if (!cliente.Configurado) return;
        var anterior = Estado;
        Cambiar(EstadoGoogle.Conectando);
        if (!await cliente.PedirTokenAsync(interactivo: true))
        {
            Cambiar(anterior == EstadoGoogle.Reconectar ? EstadoGoogle.Reconectar : EstadoGoogle.Desconectado);
            return;
        }

        await cfg.ActualizarAsync(c => c with { GoogleConectado = true });
        Cambiar(EstadoGoogle.Conectado);
        await SincronizarAsync(elegirPrincipalSiNoHay: true);
    }

    public Task ReconectarAsync() => ConectarAsync();

    public async Task DesconectarAsync()
    {
        try { await cliente.RevocarAsync(); }
        catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo revocar el token de Google: {e.Message}"); }

        await cache.ReemplazarTodosAsync([]);
        await cfg.ActualizarAsync(c => c with { GoogleConectado = false });
        UltimaSync = null;
        _ultimoIntento = null;
        MensajeError = null;
        Cambiar(EstadoGoogle.Desconectado);
    }

    public async Task ElegirCalendarioAsync(string id, bool elegido)
    {
        await cfg.ActualizarAsync(c => c with
        {
            CalendariosGoogle = elegido
                ? c.CalendariosGoogle.Contains(id) ? c.CalendariosGoogle : [.. c.CalendariosGoogle, id]
                : c.CalendariosGoogle.Where(x => x != id).ToList(),
        });

        if (elegido)
        {
            await SincronizarAsync();
        }
        else
        {
            await BorrarDelCacheAsync(e => e.CalendarioId == id);
            Cambio?.Invoke();
        }
    }

    public async Task SincronizarSiTocaAsync()
    {
        if (Estado is not (EstadoGoogle.Conectado or EstadoGoogle.Error)) return;
        if (_ultimoIntento is { } ultimo && Ahora - ultimo < Intervalo) return;
        await SincronizarAsync();
    }

    public Task SincronizarAsync() => SincronizarAsync(elegirPrincipalSiNoHay: false);

    private async Task SincronizarAsync(bool elegirPrincipalSiNoHay)
    {
        if (Estado is not (EstadoGoogle.Conectado or EstadoGoogle.Error) || _sincronizando) return;
        _sincronizando = true;
        _ultimoIntento = Ahora;
        try
        {
            if (cliente.TokenVenceEn is not { } vence || vence - Ahora < MargenToken)
            {
                if (!await cliente.PedirTokenAsync(interactivo: false)) { Cambiar(EstadoGoogle.Reconectar); return; }
            }

            try
            {
                await TraerAsync(elegirPrincipalSiNoHay);
            }
            catch (ErrorGoogle e) when (e.Status == 401)
            {
                // El token pudo haber vencido antes de lo anunciado: una renovación silenciosa y un solo reintento.
                if (!await cliente.PedirTokenAsync(interactivo: false)) { Cambiar(EstadoGoogle.Reconectar); return; }
                await TraerAsync(elegirPrincipalSiNoHay);
            }

            UltimaSync = Ahora;
            MensajeError = null;
            Cambiar(EstadoGoogle.Conectado);
        }
        catch (ErrorGoogle e) when (e.Status == 401)
        {
            Cambiar(EstadoGoogle.Reconectar);
        }
        catch (ErrorGoogle e)
        {
            // El caché queda como estaba: se siguen viendo los últimos eventos traídos.
            MensajeError = e.Status is { } s ? $"Google respondió {s}" : "Sin conexión con Google";
            Cambiar(EstadoGoogle.Error);
        }
        finally
        {
            _sincronizando = false;
        }
    }

    private async Task TraerAsync(bool elegirPrincipalSiNoHay)
    {
        Calendarios = await cliente.CalendariosAsync();

        if (elegirPrincipalSiNoHay && cfg.Actual.CalendariosGoogle.Count == 0 && Calendarios.FirstOrDefault(c => c.Principal) is { } principal)
            await cfg.ActualizarAsync(c => c with { CalendariosGoogle = [principal.Id] });

        var elegidos = cfg.Actual.CalendariosGoogle;
        var (desde, hasta) = Ventana(DateOnly.FromDateTime(Ahora));

        // Primero se trae todo; recién con todo en mano se toca el caché, así un error a mitad no deja huecos.
        var nuevos = new Dictionary<string, IReadOnlyList<EventoExterno>>();
        foreach (var cal in Calendarios.Where(c => elegidos.Contains(c.Id)))
            nuevos[cal.Id] = await cliente.EventosAsync(cal, desde, hasta);

        await BorrarDelCacheAsync(e => nuevos.ContainsKey(e.CalendarioId) || !elegidos.Contains(e.CalendarioId));
        foreach (var e in nuevos.Values.SelectMany(l => l))
            await cache.GuardarAsync(e);
    }

    private async Task BorrarDelCacheAsync(Func<EventoExterno, bool> condicion)
    {
        foreach (var e in (await cache.ObtenerTodosAsync()).Where(condicion).ToList())
            await cache.BorrarAsync(e.Id);
    }

    private void Cambiar(EstadoGoogle estado)
    {
        Estado = estado;
        Cambio?.Invoke();
    }
}
