using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services.Google;

/// <summary>
/// Sincroniza en ambos sentidos el calendario «Acordate» (diseño §11.2, fase 6b): primero trae lo que cambió en Google
/// y después manda lo pendiente. No hay cola de operaciones: un recordatorio está pendiente mientras su
/// <see cref="Recordatorio.ActualizadoEn"/> sea posterior a su <see cref="Recordatorio.UltimaSync"/>, así lo hecho sin
/// conexión se manda solo cuando vuelve.
/// </summary>
public sealed class CalendarioAcordateSync(IClienteGoogle cliente, IRepositorio<Recordatorio> repo, RecordatoriosService recordatorios,
    ConfiguracionService cfg, TimeProvider tiempo)
{
    public const string Nombre = "Acordate";

    private DateTime Ahora => tiempo.GetLocalNow().DateTime;

    public static bool Pendiente(Recordatorio r) =>
        !r.Archivado && (r.GoogleEventId is null
            ? MapeoRecordatorio.Deseado(r) is not null
            : r.UltimaSync is null || r.ActualizadoEn > r.UltimaSync);

    /// <summary>El calendario «Acordate» se reconoce por su id guardado, o por nombre si es propio (por ejemplo, tras importar o reconectar).</summary>
    public static bool EsElPropio(CalendarioGoogle c, string? idGuardado) =>
        c.Id == idGuardado || (c.EsPropietario && c.Nombre == Nombre);

    public async Task<int> PendientesAsync() =>
        (await repo.ObtenerTodosAsync()).Count(Pendiente) + cfg.Actual.EventosGoogleABorrar.Count;

    /// <summary>Lanza <see cref="ErrorGoogle"/> como el resto de la sincronización; lo hecho hasta el error queda guardado.</summary>
    public async Task SincronizarAsync(IReadOnlyList<CalendarioGoogle> calendarios)
    {
        var calendario = await CalendarioAsync(calendarios);
        try
        {
            await TraerAsync(calendario);
        }
        catch (ErrorGoogle e) when (e.Status == 404)
        {
            // Lo borraron a mano en Google: se olvida todo lo que apuntaba a él y se arma de nuevo, una sola vez.
            await OlvidarCalendarioAsync();
            calendario = await CalendarioAsync([]);
            await TraerAsync(calendario);
        }

        await BorrarPendientesAsync(calendario);
        await MandarAsync(calendario);
    }

    private async Task<string> CalendarioAsync(IReadOnlyList<CalendarioGoogle> calendarios)
    {
        if (cfg.Actual.CalendarioAcordateId is { } id) return id;
        var existente = calendarios.FirstOrDefault(c => EsElPropio(c, null))?.Id;
        var nuevo = existente ?? await cliente.CrearCalendarioAsync(Nombre);
        await cfg.ActualizarAsync(c => c with { CalendarioAcordateId = nuevo, SyncTokenAcordate = null });
        return nuevo;
    }

    private async Task OlvidarCalendarioAsync()
    {
        await cfg.ActualizarAsync(c => c with { CalendarioAcordateId = null, SyncTokenAcordate = null, EventosGoogleABorrar = [] });
        foreach (var r in (await repo.ObtenerTodosAsync()).Where(r => r.GoogleEventId is not null))
        {
            r.GoogleEventId = null;
            r.GoogleEtag = null;
            await recordatorios.GuardarDesdeGoogleAsync(r);
        }
    }

    private async Task TraerAsync(string calendario)
    {
        IReadOnlyList<EventoRemoto> eventos;
        string token;
        try
        {
            (eventos, token) = await cliente.CambiosAsync(calendario, cfg.Actual.SyncTokenAcordate);
        }
        catch (ErrorGoogle e) when (e.Status == 410)
        {
            // El token venció: se lee todo de nuevo. Aplicar dos veces el mismo evento no cambia nada (etag y "gana el más reciente").
            (eventos, token) = await cliente.CambiosAsync(calendario, null);
        }

        var todos = await repo.ObtenerTodosAsync();
        foreach (var e in eventos)
        {
            var r = todos.FirstOrDefault(x => x.GoogleEventId == e.Id)
                    ?? (e.AcordateId is { } id ? todos.FirstOrDefault(x => x.Id == id && x.GoogleEventId is null) : null);
            if (r is null) continue;
            if (ConciliadorGoogle.Aplicar(r, e, Ahora) != ResultadoRemoto.Ignorado)
                await recordatorios.GuardarDesdeGoogleAsync(r);
        }

        await cfg.ActualizarAsync(c => c with { SyncTokenAcordate = token });
    }

    private async Task BorrarPendientesAsync(string calendario)
    {
        foreach (var evento in cfg.Actual.EventosGoogleABorrar.ToList())
        {
            await cliente.BorrarEventoAsync(calendario, evento);
            await cfg.ActualizarAsync(c => c with { EventosGoogleABorrar = c.EventosGoogleABorrar.Where(x => x != evento).ToList() });
        }
    }

    private async Task MandarAsync(string calendario)
    {
        foreach (var r in (await repo.ObtenerTodosAsync()).Where(Pendiente).ToList())
        {
            var deseado = MapeoRecordatorio.Deseado(r);
            if (deseado is null)
            {
                if (r.GoogleEventId is { } viejo) await cliente.BorrarEventoAsync(calendario, viejo);
                r.GoogleEventId = null;
                r.GoogleEtag = null;
            }
            else
            {
                var remoto = r.GoogleEventId is { } id
                    ? await ReemplazarOCrearAsync(calendario, id, deseado)
                    : await cliente.CrearEventoAsync(calendario, deseado);
                r.GoogleEventId = remoto.Id;
                r.GoogleEtag = remoto.Etag;
            }

            // Uno por uno: si se corta a mitad, lo ya mandado no se repite.
            r.UltimaSync = r.ActualizadoEn = Ahora;
            await recordatorios.GuardarDesdeGoogleAsync(r);
        }
    }

    private async Task<EventoRemoto> ReemplazarOCrearAsync(string calendario, string id, EventoGoogleDeseado deseado)
    {
        try { return await cliente.ReemplazarEventoAsync(calendario, id, deseado); }
        catch (ErrorGoogle e) when (e.Status is 404 or 410)
        {
            // Ya no existe (por ejemplo, se restauró un recordatorio cuyo evento se borró en Google): se crea de nuevo.
            return await cliente.CrearEventoAsync(calendario, deseado);
        }
    }
}
