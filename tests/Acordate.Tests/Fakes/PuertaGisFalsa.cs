using Acordate.Services.Google;

namespace Acordate.Tests.Fakes;

/// <summary>Google Identity Services de mentira: devuelve la respuesta armada y anota cada pedido.</summary>
public sealed class PuertaGisFalsa : IPuertaGis
{
    public const string TodosLosPermisos = SesionGoogle.Todos;

    /// <summary>La respuesta del próximo pedido. Con Scope null, Google dio lo que se pidió.</summary>
    public RespuestaGis? Respuesta { get; set; } = new("tok", 3600, null, null);
    public List<(string ClientId, string Permisos, bool Interactivo, string? Hint)> Pedidos { get; } = [];
    /// <summary>Si no es null, cada pedido espera a que se complete (un pedido lento a Google).</summary>
    public TaskCompletionSource? Pausa { get; set; }
    public List<string> Revocados { get; } = [];

    public async Task<RespuestaGis?> PedirAsync(string clientId, string permisos, bool interactivo, string? hint)
    {
        Pedidos.Add((clientId, permisos, interactivo, hint));
        if (Pausa is { } pausa) await pausa.Task;
        var r = Respuesta;
        return r is { Token: not null, Scope: null } ? r with { Scope = permisos } : r;
    }

    /// <summary>Lo que quedó preparado para renovar en el próximo clic (null si nada).</summary>
    public (string ClientId, string Permisos, string? Hint)? RenovacionPreparada { get; private set; }
    public event Action<RespuestaGis>? Renovado;

    public Task RenovarAlTocarAsync(string clientId, string permisos, string? hint)
    {
        RenovacionPreparada = (clientId, permisos, hint);
        return Task.CompletedTask;
    }

    /// <summary>Lo que quedó listo para abrir la ventana de Google en el toque mismo (null si nada).</summary>
    public (string ClientId, string Permisos, string? Hint)? VentanaPreparada { get; private set; }

    public Task PrepararVentanaAsync(string clientId, string permisos, string? hint)
    {
        VentanaPreparada = (clientId, permisos, hint);
        return Task.CompletedTask;
    }

    public Task CancelarRenovacionAsync()
    {
        RenovacionPreparada = null;
        return Task.CompletedTask;
    }

    /// <summary>Simula el clic: Google devuelve un token nuevo (aunque la renovación se haya cancelado justo antes).</summary>
    public void Tocar(RespuestaGis respuesta)
    {
        RenovacionPreparada = null;
        Renovado?.Invoke(respuesta);
    }

    public Task RevocarAsync(string token)
    {
        Revocados.Add(token);
        RenovacionPreparada = null;
        return Task.CompletedTask;
    }
}
