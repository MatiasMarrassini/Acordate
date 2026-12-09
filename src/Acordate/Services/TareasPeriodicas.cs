namespace Acordate.Services;

/// <summary>El reloj de la app: cada 60 s archiva lo vencido y chequea los avisos.</summary>
public sealed class TareasPeriodicas(RecordatoriosService recordatorios, NotificacionesService notificaciones, TimeProvider tiempo) : IDisposable
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(60);

    private ITimer? _timer;
    private bool _corriendo;

    public async Task TickAsync()
    {
        await recordatorios.ArchivarVencidosAsync();
        await notificaciones.ChequearAsync();
    }

    public void Iniciar()
    {
        if (_timer is not null) return;
        _ = TickSeguroAsync();
        _timer = tiempo.CreateTimer(_ => _ = TickSeguroAsync(), null, Intervalo, Intervalo);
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
