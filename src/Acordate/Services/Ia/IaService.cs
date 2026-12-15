using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services.Ia;

/// <summary>
/// La conexión con la IA y los usos prendidos. Sin una conexión probada, la IA no aparece en ningún lado.
/// </summary>
public sealed class IaService(IAlmacenIa almacen, FabricaClienteIa fabrica)
{
    /// <summary>Cuánto se espera a la IA antes de darla por sin conexión.</summary>
    public static readonly TimeSpan Espera = TimeSpan.FromSeconds(30);

    public ConexionIa? Actual { get; private set; }
    public bool Conectada => Actual is { Probada: true };
    public bool UsoMejorarNotas => Conectada && Actual!.MejorarNotas;
    public bool UsoCargaRapida => Conectada && Actual!.EntenderCargaRapida;
    public bool UsoSugerirPasos => Conectada && Actual!.SugerirPasos;
    public bool UsoFechasNotas => Conectada && Actual!.FechasEnNotas;

    public event Action? Cambio;

    public static string ModeloSugerido(ProveedorIa p) => p switch
    {
        ProveedorIa.Claude => "claude-opus-5-5",
        ProveedorIa.OpenAi => "gpt-6-luna",
        _ => "gemini-3.5-flash-lite",
    };

    public async Task InicializarAsync() => Actual = await almacen.CargarAsync();

    /// <summary>Prueba la conexión con un pedido mínimo. Devuelve null si anduvo (y la guarda), o el mensaje de error.</summary>
    public async Task<string?> ProbarYGuardarAsync(ConexionIa conexion)
    {
        var limpia = conexion with { Clave = conexion.Clave.Trim(), Modelo = conexion.Modelo.Trim(), Probada = false };
        try
        {
            await LlamarAsync(limpia, "Respondé solo con la palabra ok.", "ok", CancellationToken.None);
        }
        catch (ErrorIa e)
        {
            return e.Message;
        }

        Actual = limpia with { Probada = true };
        await almacen.GuardarAsync(Actual);
        Cambio?.Invoke();
        return null;
    }

    public async Task DesconectarAsync()
    {
        await almacen.BorrarAsync();
        Actual = null;
        Cambio?.Invoke();
    }

    public Task GuardarUsosAsync(bool mejorarNotas) => GuardarUsosAsync(c => c with { MejorarNotas = mejorarNotas });

    public async Task GuardarUsosAsync(Func<ConexionIa, ConexionIa> cambio)
    {
        if (Actual is null) return;
        Actual = cambio(Actual);
        await almacen.GuardarAsync(Actual);
        Cambio?.Invoke();
    }

    public Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct) =>
        Conectada ? LlamarAsync(Actual!, instrucciones, texto, ct) : throw new ErrorIa(ErrorIa.NoConectada);

    private async Task<string> LlamarAsync(ConexionIa conexion, string instrucciones, string texto, CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(Espera);
        try
        {
            return await fabrica(conexion).CompletarAsync(instrucciones, texto, limite.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ErrorIa(ErrorIa.SinConexion);
        }
        catch (Exception e) when (e is not ErrorIa and not OperationCanceledException)
        {
            // Una respuesta con otra forma (un proxy, un JSON inesperado): nunca llega cruda a la pantalla,
            // pero queda en la consola del navegador para poder diagnosticarla. Solo el tipo, el mensaje y la pila:
            // ningún cliente arma mensajes de error con la clave ni con el texto del usuario, y así tiene que seguir.
            Console.Error.WriteLine($"Acordate · IA: {e.GetType().FullName}: {e.Message}\n{e.StackTrace}");
            throw new ErrorIa(ErrorIa.Ilegible);
        }
    }
}
