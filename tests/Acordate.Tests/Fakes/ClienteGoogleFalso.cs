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
