using Acordate.Models;
using Acordate.Services.Google;

namespace Acordate.Tests.Fakes;

/// <summary>Google simulado: calendarios y eventos cargados a mano, token y errores a pedido.</summary>
public sealed class ClienteGoogleFalso(TimeProvider tiempo, bool configurado = true) : IClienteGoogle
{
    public bool Configurado { get; set; } = configurado;
    public bool RespuestaToken { get; set; } = true;
    public ErrorGoogle? ErrorSiguiente { get; set; }
    /// <summary>Si no es null, pedir el token lanza este error (por ejemplo, sin red: Status null).</summary>
    public ErrorGoogle? ErrorToken { get; set; }
    /// <summary>Si no es null, traer los calendarios espera a que se complete (para simular una sincronización lenta).</summary>
    public TaskCompletionSource? Pausa { get; set; }
    public int PedidosInteractivos { get; private set; }
    public int PedidosSilenciosos { get; private set; }
    public int LlamadasEventos { get; private set; }
    public bool Revocado { get; private set; }

    public List<CalendarioGoogle> ListaCalendarios { get; } = [new("principal@x", "principal@x", "#4986e7", true)];
    public Dictionary<string, List<EventoExterno>> EventosPorCalendario { get; } = [];

    public DateTime? TokenVenceEn { get; set; }

    public Task<bool> PedirTokenAsync(bool interactivo)
    {
        if (interactivo) PedidosInteractivos++; else PedidosSilenciosos++;
        if (ErrorToken is { } error) throw error;
        if (RespuestaToken) TokenVenceEn = tiempo.GetLocalNow().DateTime.AddHours(1);
        return Task.FromResult(RespuestaToken);
    }

    public Task RevocarAsync()
    {
        Revocado = true;
        TokenVenceEn = null;
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<CalendarioGoogle>> CalendariosAsync()
    {
        if (Pausa is { } pausa) await pausa.Task;
        LanzarSiToca();
        return ListaCalendarios.ToList();
    }

    public Task<IReadOnlyList<EventoExterno>> EventosAsync(CalendarioGoogle cal, DateTime desde, DateTime hasta)
    {
        LlamadasEventos++;
        LanzarSiToca();
        var lista = EventosPorCalendario.TryGetValue(cal.Id, out var l) ? l : [];
        return Task.FromResult<IReadOnlyList<EventoExterno>>(lista.Select(Copia).ToList());
    }

    // ---- Fase 6b: escribir ----

    /// <summary>Lo que hay en cada calendario escrito por Acordate: calendario → evento → lo último mandado.</summary>
    public Dictionary<string, Dictionary<string, EventoGoogleDeseado>> Escritos { get; } = [];
    public List<string> Borrados { get; } = [];
    /// <summary>Como en Google: un evento borrado queda cancelado y su id no se puede volver a crear (409).</summary>
    public HashSet<string> Cancelados { get; } = [];
    /// <summary>Lo que devuelve cada llamada a CambiosAsync; vacía = sin cambios.</summary>
    public Queue<(List<EventoRemoto> Eventos, string SyncToken)> CambiosPendientes { get; } = new();
    public List<string?> TokensPedidos { get; } = [];
    public int CalendariosCreados { get; private set; }
    public int Escrituras { get; private set; }
    /// <summary>Se lanza una vez, en la próxima escritura (crear, reemplazar o borrar un evento).</summary>
    public ErrorGoogle? ErrorEscritura { get; set; }
    /// <summary>Cuántas escrituras salen bien antes de lanzar <see cref="ErrorEscritura"/>.</summary>
    public int EscriturasAntesDelError { get; set; }
    /// <summary>Corre en medio de cada escritura, como si el usuario hiciera algo mientras se espera a Google.</summary>
    public Action? AlEscribir { get; set; }
    /// <summary>Se lanza una vez, en la próxima llamada a CambiosAsync.</summary>
    public ErrorGoogle? ErrorCambios { get; set; }
    /// <summary>Si es true, reemplazar un evento que no está en Escritos responde 404.</summary>
    public bool Reemplazar404SiNoExiste { get; set; } = true;
    private int _etag;

    public Task<string> CrearCalendarioAsync(string nombre)
    {
        CalendariosCreados++;
        var id = $"acordate-{CalendariosCreados}@group.calendar.google.com";
        Escritos[id] = [];
        return Task.FromResult(id);
    }

    /// <summary>Si no es null, crear un evento espera a que se complete (una escritura lenta en Google).</summary>
    public TaskCompletionSource? PausaEscritura { get; set; }

    public async Task<EventoRemoto> CrearEventoAsync(string calendarioId, EventoGoogleDeseado e)
    {
        if (PausaEscritura is { } pausa) await pausa.Task;
        Escribir();
        var id = MapeoRecordatorio.IdEventoGoogle(e.AcordateId);
        var cal = Calendario(calendarioId);
        if (cal.ContainsKey(id) || Cancelados.Contains(id)) throw new ErrorGoogle(409, "Conflict");
        cal[id] = e;
        return Remoto(id, e);
    }

    public Task<EventoRemoto> ReemplazarEventoAsync(string calendarioId, string eventoId, EventoGoogleDeseado e)
    {
        Escribir();
        var cal = Calendario(calendarioId);
        if (Reemplazar404SiNoExiste && !cal.ContainsKey(eventoId) && !Cancelados.Contains(eventoId)) throw new ErrorGoogle(404, "Not Found");
        // Reemplazar un evento cancelado lo vuelve a confirmar.
        Cancelados.Remove(eventoId);
        cal[eventoId] = e;
        return Task.FromResult(Remoto(eventoId, e));
    }

    public Task BorrarEventoAsync(string calendarioId, string eventoId)
    {
        Escribir();
        if (Calendario(calendarioId).Remove(eventoId)) Cancelados.Add(eventoId);
        Borrados.Add(eventoId);
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<EventoRemoto> Eventos, string SyncToken)> CambiosAsync(string calendarioId, string? syncToken)
    {
        TokensPedidos.Add(syncToken);
        if (ErrorCambios is { } error) { ErrorCambios = null; throw error; }
        var (eventos, token) = CambiosPendientes.Count > 0 ? CambiosPendientes.Dequeue() : ([], $"s{TokensPedidos.Count}");
        return Task.FromResult<(IReadOnlyList<EventoRemoto>, string)>((eventos, token));
    }

    /// <summary>El último etag que devolvió una escritura.</summary>
    public string UltimoEtag => $"e{_etag}";

    private Dictionary<string, EventoGoogleDeseado> Calendario(string id) =>
        Escritos.TryGetValue(id, out var c) ? c : Escritos[id] = [];

    private void Escribir()
    {
        if (ErrorEscritura is { } error)
        {
            if (EscriturasAntesDelError > 0) EscriturasAntesDelError--;
            else { ErrorEscritura = null; throw error; }
        }
        Escrituras++;
        AlEscribir?.Invoke();
    }

    private EventoRemoto Remoto(string id, EventoGoogleDeseado e) =>
        new(id, $"e{++_etag}", false, e.Titulo, e.Fecha, e.Hora, e.Rrule is not null, false, tiempo.GetLocalNow().DateTime, e.AcordateId);

    private void LanzarSiToca()
    {
        if (ErrorSiguiente is { } e)
        {
            ErrorSiguiente = null;
            throw e;
        }
    }

    private static EventoExterno Copia(EventoExterno e) => new()
    {
        Id = e.Id, GoogleId = e.GoogleId, CalendarioId = e.CalendarioId, Titulo = e.Titulo, Inicio = e.Inicio, Fin = e.Fin,
        TodoElDia = e.TodoElDia, Color = e.Color, Ubicacion = e.Ubicacion, Enlace = e.Enlace, ActualizadoEn = e.ActualizadoEn,
    };

    public static EventoExterno Evento(string calendarioId, string googleId, string titulo, DateTime inicio, DateTime? fin = null, bool todoElDia = false, string? color = "#4986e7") => new()
    {
        Id = EventoExterno.IdPara(calendarioId, googleId), GoogleId = googleId, CalendarioId = calendarioId, Titulo = titulo,
        Inicio = inicio, Fin = fin ?? inicio.AddHours(1), TodoElDia = todoElDia, Color = color,
    };
}
