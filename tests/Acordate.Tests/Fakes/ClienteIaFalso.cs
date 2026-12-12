using Acordate.Services.Ia;

namespace Acordate.Tests.Fakes;

/// <summary>IA simulada: devuelve un texto fijo, lanza un error a pedido o espera hasta que se la libere.</summary>
public sealed class ClienteIaFalso : IClienteIa
{
    public string Respuesta { get; set; } = "ok";
    public ErrorIa? Error { get; set; }
    public TaskCompletionSource? Pausa { get; set; }
    public List<(string Instrucciones, string Texto)> Llamadas { get; } = [];

    public async Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct)
    {
        Llamadas.Add((instrucciones, texto));
        if (Pausa is not null) await Pausa.Task.WaitAsync(ct);
        if (Error is not null) throw Error;
        return Respuesta;
    }
}
