using Acordate.Services.Google;
using Acordate.Services.Sync;

namespace Acordate.Services;

/// <summary>El reloj de la app: cada 60 s archiva lo vencido, chequea los avisos y, cada 5 min, sincroniza con Google.</summary>
public sealed class TareasPeriodicas(RecordatoriosService recordatorios, NotificacionesService notificaciones, GoogleCalendarService google, TimeProvider tiempo,
    SincronizacionDrive? drive = null) : IDisposable
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(60);

    private ITimer? _timer;
    private bool _corriendo;

    private DateOnly? _ultimoDia;

    public async Task TickAsync()
    {
        // La pestaña queda abierta días enteros: al pasar la medianoche, las vistas recalculan "hoy".
        var hoy = DateOnly.FromDateTime(tiempo.GetLocalNow().DateTime);
        if (_ultimoDia is { } anterior && anterior != hoy) recordatorios.AvisarCambioDeDia();
        _ultimoDia = hoy;

        await recordatorios.ArchivarVencidosAsync();
        await notificaciones.ChequearAsync();
        // Google va aparte: una respuesta lenta no puede atrasar los avisos de los recordatorios.
        _ = SincronizarGoogleAsync();
    }

    private async Task SincronizarGoogleAsync()
    {
        // Primero Drive (así Calendar trabaja sobre lo ya juntado) y después Calendar.
        if (drive is not null)
        {
            try { await drive.SincronizarSiTocaAsync(); }
            catch (Exception e) { Console.Error.WriteLine($"Acordate: falló la sincronización con Drive: {e}"); }
        }
        try { await google.SincronizarSiTocaAsync(); }
        catch (Exception e) { Console.Error.WriteLine($"Acordate: falló la sincronización con Google: {e}"); }
    }

    public void Iniciar()
    {
        if (_timer is not null) return;
        _ = EscucharAsync();
        _ = TickSeguroAsync();
        _timer = tiempo.CreateTimer(_ => _ = TickSeguroAsync(), null, Intervalo, Intervalo);
    }

    private async Task EscucharAsync()
    {
        try { await notificaciones.EscucharNotificacionesAsync(); }
        catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudieron escuchar los botones de las notificaciones: {e}"); }
    }

    // Un error en un tick no puede cortar el reloj; tampoco se pisan dos ticks si uno tarda.
    private async Task TickSeguroAsync()
    {
        if (_corriendo) return;
        _corriendo = true;
        try
        {
            await TickAsync();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Acordate: falló el chequeo periódico: {e}");
        }
        finally
        {
            _corriendo = false;
        }
    }

    public void Dispose() => _timer?.Dispose();
}
