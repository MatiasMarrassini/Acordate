using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>En qué paso arranca la bienvenida, según el botón que se tocó en la landing.</summary>
public enum PasoBienvenida { Elegir, Google, Invitado }

/// <summary>La bienvenida de la primera vez en un dispositivo: cuándo aparece y qué guarda al terminar.</summary>
public sealed class BienvenidaService(ConfiguracionService cfg, IRepositorio<Recordatorio> recordatorios, IRepositorio<Nota> notas, IAlmacenSync sync)
{
    /// <summary>El valor de <c>?empezar=</c> que pone la landing.</summary>
    public static PasoBienvenida PasoDesde(string? empezar) => empezar switch
    {
        "google" => PasoBienvenida.Google,
        "invitado" => PasoBienvenida.Invitado,
        _ => PasoBienvenida.Elegir,
    };

    /// <summary>Solo en un dispositivo nuevo: sin bienvenida hecha, sin nombre, sin sesión de Google y sin datos.</summary>
    public async Task<bool> DebeMostrarAsync()
    {
        if (cfg.Actual.BienvenidaCompletada || !string.IsNullOrWhiteSpace(cfg.Actual.NombreUsuario)) return false;
        if ((await sync.LeerAsync()).Activa) return false;
        return (await recordatorios.ObtenerTodosAsync()).Count == 0 && (await notas.ObtenerTodosAsync()).Count == 0;
    }

    /// <summary>Guarda el nombre (si hay) y anota que la bienvenida ya se hizo en este dispositivo.</summary>
    public Task CompletarAsync(string? nombre)
    {
        var limpio = nombre?.Trim();
        return cfg.ActualizarAsync(c => c with
        {
            BienvenidaCompletada = true,
            NombreUsuario = string.IsNullOrEmpty(limpio) ? c.NombreUsuario : limpio,
        });
    }
}
