using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services.Google;

/// <summary>
/// Conexión con Google Calendar y caché local de los eventos de los calendarios elegidos (diseño §11.2, fase 6a: solo lectura).
/// La sincronización automática nunca abre ventanas: si el token no se puede renovar en silencio, queda en "Reconectar".
/// </summary>
public sealed class GoogleCalendarService(IClienteGoogle cliente, IRepositorio<EventoExterno> cache, ConfiguracionService cfg, TimeProvider tiempo,
    CalendarioAcordateSync? propio = null, IAlmacenSync? sync = null)
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(5);
    /// <summary>Después de guardar un cambio, se espera un poco: varios cambios seguidos salen en una sola sincronización.</summary>
    public static readonly TimeSpan EsperaTrasCambio = TimeSpan.FromSeconds(3);
    private ITimer? _espera;
    private static readonly TimeSpan MargenToken = TimeSpan.FromMinutes(2);

    private bool _sincronizando;
    private bool _pedidoDuranteSync;
    // Conectar o desconectar invalida cualquier sincronización que esté en vuelo.
    private int _generacion;
    private DateTime? _ultimoIntento;

    public EstadoGoogle Estado { get; private set; } = cliente.Configurado ? EstadoGoogle.Desconectado : EstadoGoogle.SinConfigurar;
    public string? MensajeError { get; private set; }
    public DateTime? UltimaSync { get; private set; }
    public IReadOnlyList<CalendarioGoogle> Calendarios { get; private set; } = [];
    /// <summary>Cambios de recordatorios que todavía no llegaron a Google (fase 6b).</summary>
    public int Pendientes { get; private set; }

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

    /// <summary>La preferencia está prendida pero este dispositivo no tiene (o perdió) el permiso de Calendar.</summary>
    public bool FaltaPermiso => Estado == EstadoGoogle.Reconectar;

    private bool _escuchando;
    private bool _usarAnterior;

    /// <summary>
    /// Al abrir la app (y cuando la preferencia llega por Drive): Calendar anda si hay sesión de Google
    /// y la persona lo quiere usar. Nunca abre ventanas.
    /// </summary>
    public Task IniciarAsync()
    {
        // Un solo arranque a la vez: el que llega mientras otro está en curso espera ese mismo.
        if (_iniciando is { IsCompleted: false } enCurso) return enCurso;
        return _iniciando = IniciarUnaVezAsync();
    }

    private Task? _iniciando;

    private async Task IniciarUnaVezAsync()
    {
        Escuchar();
        if (!cliente.Configurado) { Cambiar(EstadoGoogle.SinConfigurar); return; }

        if (!await SesionActivaAsync())
        {
            // Calendar sin sesión (antes del inicio único se podía): queda apagado hasta entrar con Google.
            if (cfg.Actual.GoogleConectado) await cfg.ActualizarAsync(c => c with { GoogleConectado = false });
            Cambiar(EstadoGoogle.Desconectado);
            return;
        }
        // Quien ya tenía Calendar conectado antes del inicio único: la preferencia queda prendida para la cuenta.
        // Una sola vez por dispositivo: después, «GoogleConectado» con la preferencia apagada es que la apagaron en otro.
        if (!cfg.Actual.MigradoInicioUnico)
        {
            var prender = cfg.Actual.GoogleConectado && !cfg.Actual.UsarCalendarGoogle;
            await cfg.ActualizarAsync(c => c with { MigradoInicioUnico = true, UsarCalendarGoogle = c.UsarCalendarGoogle || prender });
        }
        if (!cfg.Actual.UsarCalendarGoogle)
        {
            if (cfg.Actual.GoogleConectado) await cfg.ActualizarAsync(c => c with { GoogleConectado = false });
            Cambiar(EstadoGoogle.Desconectado);
            return;
        }

        _generacion++;
        bool conToken;
        try
        {
            conToken = await cliente.PedirTokenAsync(interactivo: false);
        }
        catch (ErrorGoogle)
        {
            // Sin red al abrir (típico al volver de suspensión): queda en Error y la sincronización periódica reintenta sola.
            MensajeError = "Sin conexión con Google";
            Cambiar(EstadoGoogle.Error);
            return;
        }

        if (conToken)
        {
            if (!cfg.Actual.GoogleConectado) await cfg.ActualizarAsync(c => c with { GoogleConectado = true });
            Cambiar(EstadoGoogle.Conectado);
            await SincronizarAsync(elegirPrincipalSiNoHay: true);
        }
        else
        {
            Cambiar(EstadoGoogle.Reconectar);
        }
    }

    /// <summary>El interruptor en «prendido»: si falta el permiso de Calendar, lo pide con la ventana de Google.</summary>
    public async Task PrenderAsync()
    {
        Escuchar();
        if (!cliente.Configurado) return;
        var anterior = Estado;
        _generacion++;
        Cambiar(EstadoGoogle.Conectando);
        bool conToken;
        try { conToken = await cliente.PedirTokenAsync(interactivo: true); }
        catch (ErrorGoogle) { conToken = false; }
        if (!conToken)
        {
            Cambiar(anterior == EstadoGoogle.Reconectar ? EstadoGoogle.Reconectar : EstadoGoogle.Desconectado);
            return;
        }

        await cfg.ActualizarAsync(c => c with { GoogleConectado = true, UsarCalendarGoogle = true });
        Cambiar(EstadoGoogle.Conectado);
        await SincronizarAsync(elegirPrincipalSiNoHay: true);
    }

    public Task ConectarAsync() => PrenderAsync();
    public Task ReconectarAsync() => PrenderAsync();

    /// <summary>El interruptor en «apagado»: vale para toda la cuenta. No revoca: la sesión sigue para Drive.</summary>
    public async Task ApagarAsync()
    {
        await DetenerAsync();
        await cfg.ActualizarAsync(c => c with { UsarCalendarGoogle = false });
    }

    public Task DesconectarAsync() => ApagarAsync();

    /// <summary>«Salir» en este dispositivo: frena Calendar acá sin cambiar la preferencia de la cuenta.</summary>
    public Task DetenerEnDispositivoAsync() => DetenerAsync();

    private async Task DetenerAsync()
    {
        _generacion++;
        Cambiar(EstadoGoogle.Desconectado);
        await cache.ReemplazarTodosAsync([]);
        // El id del calendario «Acordate» viaja y se conserva: al volver a prender se usa el mismo.
        await cfg.ActualizarAsync(c => c with { GoogleConectado = false, SyncTokenAcordate = null });
        UltimaSync = null;
        _ultimoIntento = null;
        MensajeError = null;
        Cambio?.Invoke();
    }

    private async Task<bool> SesionActivaAsync() => sync is null || (await sync.LeerAsync()).Activa;

    /// <summary>Si la preferencia cambia desde otro dispositivo (llega por Drive), Calendar arranca o frena solo.</summary>
    private void Escuchar()
    {
        if (_escuchando) return;
        _escuchando = true;
        _usarAnterior = cfg.Actual.UsarCalendarGoogle;
        cfg.Cambio += () => _ = AlCambiarConfigAsync();
    }

    private async Task AlCambiarConfigAsync()
    {
        var usar = cfg.Actual.UsarCalendarGoogle;
        if (usar == _usarAnterior) return;
        _usarAnterior = usar;
        try
        {
            if (usar && Estado == EstadoGoogle.Desconectado) await IniciarAsync();
            else if (!usar && Estado is not (EstadoGoogle.Desconectado or EstadoGoogle.SinConfigurar or EstadoGoogle.Conectando)) await DetenerAsync();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Acordate: no se pudo aplicar el cambio de Google Calendar: {e.Message}");
        }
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
            await cache.ReemplazarTodosAsync((await cache.ObtenerTodosAsync()).Where(e => e.CalendarioId != id).ToList());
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

    /// <summary>Se llama al guardar un recordatorio: sincroniza a los 3 s. Los pedidos seguidos se juntan en uno.</summary>
    public void SolicitarSincronizacion()
    {
        if (Estado is not (EstadoGoogle.Conectado or EstadoGoogle.Error)) return;
        // Un pedido durante una sincronización se anota: al terminar, si quedó algo sin mandar, se sincroniza de nuevo.
        // Lo que guarda la propia sincronización también avisa, pero eso no deja pendientes: no dispara otra.
        if (_sincronizando) { _pedidoDuranteSync = true; return; }
        _espera?.Dispose();
        _espera = tiempo.CreateTimer(_ => _ = SincronizarSeguroAsync(), null, EsperaTrasCambio, Timeout.InfiniteTimeSpan);
    }

    private async Task SincronizarSeguroAsync()
    {
        try { await SincronizarAsync(); }
        catch (Exception e) { Console.Error.WriteLine($"Acordate: falló la sincronización con Google: {e}"); }
    }

    private async Task SincronizarAsync(bool elegirPrincipalSiNoHay)
    {
        if (Estado is not (EstadoGoogle.Conectado or EstadoGoogle.Error) || _sincronizando) return;
        _sincronizando = true;
        _ultimoIntento = Ahora;
        var generacion = _generacion;
        try
        {
            if (cliente.TokenVenceEn is not { } vence || vence - Ahora < MargenToken)
            {
                var conToken = await cliente.PedirTokenAsync(interactivo: false);
                if (generacion != _generacion) return;
                if (!conToken) { Cambiar(EstadoGoogle.Reconectar); return; }
            }

            Traido traido;
            try
            {
                traido = await TraerAsync(elegirPrincipalSiNoHay);
            }
            catch (ErrorGoogle e) when (e.Status == 401 && generacion == _generacion)
            {
                // El token pudo haber vencido antes de lo anunciado: una renovación silenciosa y un solo reintento.
                var conToken = await cliente.PedirTokenAsync(interactivo: false);
                if (generacion != _generacion) return;
                if (!conToken) { Cambiar(EstadoGoogle.Reconectar); return; }
                traido = await TraerAsync(elegirPrincipalSiNoHay);
            }

            // Si mientras tanto se desconectó (o se volvió a conectar), lo traído ya no vale.
            if (generacion != _generacion) return;
            await GuardarAsync(traido);

            if (propio is not null)
            {
                await propio.SincronizarAsync(traido.Calendarios);
                if (generacion != _generacion) return;
            }
            UltimaSync = Ahora;
            MensajeError = null;
            Cambiar(EstadoGoogle.Conectado);
        }
        catch (ErrorGoogle) when (generacion != _generacion)
        {
            // Una sincronización vieja que falló después de desconectar no cambia nada.
        }
        catch (ErrorGoogle e) when (e.Status == 401)
        {
            Cambiar(EstadoGoogle.Reconectar);
        }
        catch (ErrorGoogle e)
        {
            // El caché queda como estaba: se siguen viendo los últimos eventos traídos.
            MensajeError = e.Status switch
            {
                null => "Sin conexión con Google",
                // Típicamente, en la pantalla de Google se destildó el permiso para escribir en el calendario.
                403 => "Google no dio permiso para escribir en tu calendario. Desconectá y volvé a conectar aceptando todos los permisos.",
                { } s => $"Google respondió {s}",
            };
            Cambiar(EstadoGoogle.Error);
        }
        finally
        {
            _sincronizando = false;
            var pedido = _pedidoDuranteSync;
            _pedidoDuranteSync = false;
            if (propio is not null)
            {
                Pendientes = await propio.PendientesAsync();
                Cambio?.Invoke();
                if (pedido && Pendientes > 0) SolicitarSincronizacion();
            }
        }
    }

    private sealed record Traido(IReadOnlyList<CalendarioGoogle> Calendarios, string? PrincipalAElegir, Dictionary<string, IReadOnlyList<EventoExterno>> Nuevos);

    /// <summary>Trae de Google sin tocar nada local: así un error, o una desconexión a mitad, no deja huecos.</summary>
    private async Task<Traido> TraerAsync(bool elegirPrincipalSiNoHay)
    {
        var calendarios = await cliente.CalendariosAsync();
        var principal = elegirPrincipalSiNoHay && cfg.Actual.CalendariosGoogle.Count == 0
            ? calendarios.FirstOrDefault(c => c.Principal)?.Id
            : null;
        var elegidos = principal is null ? cfg.Actual.CalendariosGoogle : [principal];
        var (desde, hasta) = Ventana(DateOnly.FromDateTime(Ahora));

        var nuevos = new Dictionary<string, IReadOnlyList<EventoExterno>>();
        foreach (var cal in calendarios.Where(c => elegidos.Contains(c.Id)))
            nuevos[cal.Id] = await cliente.EventosAsync(cal, desde, hasta);
        return new Traido(calendarios, principal, nuevos);
    }

    /// <summary>Escribe el caché en una sola transacción: quien lo lea a la vez ve lo de antes o lo de después, nunca a medias.</summary>
    private async Task GuardarAsync(Traido traido)
    {
        // El calendario «Acordate» no se trae como externo: sus eventos ya son recordatorios en la grilla.
        Calendarios = traido.Calendarios.Where(c => !CalendarioAcordateSync.EsElPropio(c, cfg.Actual.CalendarioAcordateId)).ToList();
        if (traido.PrincipalAElegir is { } principal)
            await cfg.ActualizarAsync(c => c with { CalendariosGoogle = [principal] });

        var elegidos = cfg.Actual.CalendariosGoogle;
        var quedan = (await cache.ObtenerTodosAsync())
            .Where(e => elegidos.Contains(e.CalendarioId) && !traido.Nuevos.ContainsKey(e.CalendarioId));
        await cache.ReemplazarTodosAsync([.. quedan, .. traido.Nuevos.Values.SelectMany(l => l)]);
    }

    private void Cambiar(EstadoGoogle estado)
    {
        Estado = estado;
        Cambio?.Invoke();
    }
}
