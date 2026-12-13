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
            // Lo borraron a mano en Google: se busca o crea otro y se arma de nuevo, una sola vez.
            await cfg.ActualizarAsync(c => c with { CalendarioAcordateId = null });
            calendario = await CalendarioAsync([]);
            await TraerAsync(calendario);
        }

        await BorrarPendientesAsync(calendario);
        await MandarAsync(calendario);
    }

    private async Task<string> CalendarioAsync(IReadOnlyList<CalendarioGoogle> calendarios)
    {
        if (cfg.Actual.CalendarioAcordateId is { } id) return id;

        // Calendario nuevo o recién encontrado (primera vez, reconexión, otra cuenta, o borrado a mano): los ids viejos
        // no valen. Se olvidan y se lee todo; lo que ya esté en ese calendario se vuelve a enlazar por su acordateId.
        await OlvidarIdsAsync();
        var existente = calendarios.FirstOrDefault(c => EsElPropio(c, null))?.Id;
        var nuevo = existente ?? await cliente.CrearCalendarioAsync(Nombre);
        await cfg.ActualizarAsync(c => c with { CalendarioAcordateId = nuevo, SyncTokenAcordate = null, EventosGoogleABorrar = [] });
        return nuevo;
    }

    private async Task OlvidarIdsAsync()
    {
        foreach (var viejo in (await repo.ObtenerTodosAsync()).Where(r => r.GoogleEventId is not null).ToList())
        {
            if (await repo.ObtenerAsync(viejo.Id) is not { } r) continue;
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
            if (todos.FirstOrDefault(x => x.GoogleEventId == e.Id) is { } enlazado)
            {
                // Copia fresca: el usuario pudo haberlo cambiado mientras se esperaba a Google.
                if (await repo.ObtenerAsync(enlazado.Id) is not { } r || r.GoogleEventId != e.Id) continue;
                if (ConciliadorGoogle.Aplicar(r, e, Ahora) != ResultadoRemoto.Ignorado)
                    await recordatorios.GuardarDesdeGoogleAsync(r, contenidoCambio: true);
            }
            else if (e.AcordateId is { } id && !e.Cancelado && !e.EsOcurrencia
                     && await repo.ObtenerAsync(id) is { GoogleEventId: null, EnviarAGoogle: true } sinEnlace)
            {
                // Un evento de Acordate que el recordatorio no conoce (se perdió la respuesta, o se reconectó): solo se enlaza.
                // No se toca nada más: si el recordatorio tiene cambios, salen en el próximo envío. Un borrado nunca se aplica por acá.
                sinEnlace.GoogleEventId = e.Id;
                sinEnlace.GoogleEtag = e.Etag;
                await recordatorios.GuardarDesdeGoogleAsync(sinEnlace);
                todos = await repo.ObtenerTodosAsync();
            }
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
        foreach (var pendiente in (await repo.ObtenerTodosAsync()).Where(Pendiente).Select(r => r.Id).ToList())
        {
            if (await repo.ObtenerAsync(pendiente) is not { } enviado || !Pendiente(enviado)) continue;
            // La versión que se manda: lo que el usuario cambie mientras se espera a Google queda pendiente para la próxima.
            var version = enviado.ActualizadoEn;
            var deseado = MapeoRecordatorio.Deseado(enviado);

            string? eventoId = null, etag = null;
            if (deseado is null)
            {
                if (enviado.GoogleEventId is { } viejo) await cliente.BorrarEventoAsync(calendario, viejo);
            }
            else
            {
                var remoto = enviado.GoogleEventId is { } id
                    ? await ReemplazarOCrearAsync(calendario, id, deseado)
                    : await CrearAsync(calendario, deseado);
                (eventoId, etag) = (remoto.Id, remoto.Etag);
            }

            if (await repo.ObtenerAsync(pendiente) is not { } fresco)
            {
                // Se borró mientras tanto: el evento recién creado o actualizado también se tiene que ir.
                if (eventoId is not null)
                    await cfg.ActualizarAsync(c => c with { EventosGoogleABorrar = [.. c.EventosGoogleABorrar, eventoId] });
                continue;
            }

            // Uno por uno: si se corta a mitad, lo ya mandado no se repite.
            fresco.GoogleEventId = eventoId;
            fresco.GoogleEtag = etag;
            fresco.UltimaSync = version;
            await recordatorios.GuardarDesdeGoogleAsync(fresco);
        }
    }

    private async Task<EventoRemoto> ReemplazarOCrearAsync(string calendario, string id, EventoGoogleDeseado deseado)
    {
        try { return await cliente.ReemplazarEventoAsync(calendario, id, deseado); }
        catch (ErrorGoogle e) when (e.Status is 404 or 410)
        {
            // Ya no existe (por ejemplo, se restauró un recordatorio cuyo evento se borró en Google): se crea de nuevo.
            return await CrearAsync(calendario, deseado);
        }
    }

    // El id sale del recordatorio: si ya existe (otro dispositivo lo creó, o quedó cancelado al borrarlo en Google),
    // se reemplaza ese mismo evento con lo actual, que además lo vuelve a confirmar.
    private async Task<EventoRemoto> CrearAsync(string calendario, EventoGoogleDeseado deseado)
    {
        try { return await cliente.CrearEventoAsync(calendario, deseado); }
        catch (ErrorGoogle e) when (e.Status == 409)
        {
            return await cliente.ReemplazarEventoAsync(calendario, MapeoRecordatorio.IdEventoGoogle(deseado.AcordateId), deseado);
        }
    }
}
