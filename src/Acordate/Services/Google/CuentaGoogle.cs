using Acordate.Services.Sync;

namespace Acordate.Services.Google;

/// <summary>Entrar y salir de la cuenta de Google: Drive y Calendar juntos, con un solo inicio de sesión.</summary>
public sealed class CuentaGoogle(SincronizacionDrive drive, GoogleCalendarService calendar)
{
    /// <summary>«Entrar con Google»: Drive empieza a sincronizar y, si la cuenta usa Calendar, Calendar arranca.</summary>
    public async Task<ResultadoEntrar> EntrarAsync()
    {
        var r = await drive.EntrarAsync();
        if (r == ResultadoEntrar.Listo) await calendar.IniciarAsync();
        return r;
    }

    /// <summary>Después del aviso de juntar datos o de otra cuenta.</summary>
    public async Task ConfirmarEntrarAsync(bool sumarLocal)
    {
        await drive.ConfirmarEntrarAsync(sumarLocal);
        await calendar.IniciarAsync();
    }

    /// <summary>«Reconectar» cuando venció la sesión: es una sola, así que también vuelve Calendar.</summary>
    public async Task ReconectarAsync()
    {
        await drive.ReconectarAsync();
        if (drive.Estado != EstadoDrive.Reconectar && calendar.Estado == EstadoGoogle.Reconectar) await calendar.IniciarAsync();
    }

    /// <summary>
    /// El permiso de Google se renovó con un clic (venció mientras no había uno): lo que quedó esperando «Reconectar» vuelve solo.
    /// </summary>
    public async Task AlRenovarseLaSesionAsync()
    {
        if (drive.Estado == EstadoDrive.Reconectar) await drive.SincronizarAsync();
        if (calendar.Estado == EstadoGoogle.Reconectar) await calendar.IniciarAsync();
    }

    /// <summary>«Salir»: frena Calendar en este dispositivo y deja de sincronizar Drive. No borra nada.</summary>
    public async Task SalirAsync()
    {
        await calendar.DetenerEnDispositivoAsync();
        await drive.SalirAsync();
    }
}
