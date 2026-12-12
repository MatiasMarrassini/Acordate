using Acordate.Services.Ia;

namespace Acordate.Tests.Fakes;

/// <summary>IA simulada: devuelve un texto fijo, lanza un error a pedido o espera hasta que se la libere.</summary>
public sealed class ClienteIaFalso : IClienteIa
{
    public string Respuesta { get; set; } = "ok";
    public ErrorIa? Error { get; set; }
    /// <summary>Cualquier otra excepción (por ejemplo, una respuesta que no se pudo leer).</summary>
    public Exception? Excepcion { get; set; }
    public TaskCompletionSource? Pausa { get; set; }
    /// <summary>Como un proveedor cuya respuesta ya llegó: no se entera de la cancelación y responde (o falla) igual.</summary>
    public bool IgnorarCancelacion { get; set; }
    public List<(string Instrucciones, string Texto)> Llamadas { get; } = [];

    public async Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct)
    {
        Llamadas.Add((instrucciones, texto));
        if (Pausa is not null) await (IgnorarCancelacion ? Pausa.Task : Pausa.Task.WaitAsync(ct));
        if (Error is not null) throw Error;
        if (Excepcion is not null) throw Excepcion;
        return Respuesta;
    }
}
