using Acordate.Services.Google;

namespace Acordate.Tests.Fakes;

/// <summary>Google Identity Services de mentira: devuelve la respuesta armada y anota cada pedido.</summary>
public sealed class PuertaGisFalsa : IPuertaGis
{
    public const string TodosLosPermisos = SesionGoogle.Todos;

    /// <summary>La respuesta del próximo pedido. Con Scope null, Google dio lo que se pidió.</summary>
    public RespuestaGis? Respuesta { get; set; } = new("tok", 3600, null, null);
    public List<(string ClientId, string Permisos, bool Interactivo)> Pedidos { get; } = [];
    public List<string> Revocados { get; } = [];

    public Task<RespuestaGis?> PedirAsync(string clientId, string permisos, bool interactivo)
    {
        Pedidos.Add((clientId, permisos, interactivo));
        var r = Respuesta;
        return Task.FromResult(r is { Token: not null, Scope: null } ? r with { Scope = permisos } : r);
    }

    public Task RevocarAsync(string token)
    {
        Revocados.Add(token);
        return Task.CompletedTask;
    }
}
