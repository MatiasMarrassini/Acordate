using Acordate.Models;

namespace Acordate.Services.Ia;

/// <summary>Un proveedor de IA: recibe las instrucciones y el texto, devuelve el texto resultante.</summary>
public interface IClienteIa
{
    /// <exception cref="ErrorIa">Con un mensaje en castellano listo para mostrar.</exception>
    Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct);
}

/// <summary>Arma el cliente del proveedor elegido (los tests lo reemplazan por una IA simulada).</summary>
public delegate IClienteIa FabricaClienteIa(ConexionIa conexion);

/// <summary>Un error de la IA, con el texto que ve el usuario.</summary>
public sealed class ErrorIa(string mensaje) : Exception(mensaje)
{
    public const string ClaveInvalida = "La clave no es válida. Revisala en Configuración → IA.";
    public const string Cuota = "Se acabó la cuota del proveedor. Probá más tarde.";
    public const string SinConexion = "No se pudo contactar a la IA. Revisá la conexión.";
    public const string Rechazo = "El proveedor no quiso procesar este texto.";
    public const string NoConectada = "La IA no está conectada.";
    public const string Ilegible = "La IA devolvió una respuesta que no se pudo leer.";

    public static string ModeloInexistente(string modelo) => $"El modelo «{modelo}» no existe para este proveedor.";
    public static string Codigo(int codigo) => $"La IA devolvió un error (código {codigo}).";

    /// <summary>Traduce un código HTTP de error al mensaje del usuario.</summary>
    public static ErrorIa PorEstado(int codigo, string modelo) => new(codigo switch
    {
        401 or 403 => ClaveInvalida,
        404 => ModeloInexistente(modelo),
        429 => Cuota,
        _ => Codigo(codigo),
    });
}
