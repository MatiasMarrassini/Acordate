using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Acordate.Models;

namespace Acordate.Services.Ia;

/// <summary>OpenAI, por Chat Completions.</summary>
public sealed class ClienteOpenAi(HttpClient http, ConexionIa conexion) : IClienteIa
{
    public async Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions")
        {
            Content = JsonContent.Create(new
            {
                model = conexion.Modelo,
                messages = new[]
                {
                    new { role = "system", content = instrucciones },
                    new { role = "user", content = texto },
                },
            }),
        };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", conexion.Clave);

        var (codigo, cuerpo) = await HttpIa.EnviarAsync(http, pedido, ct);
        if (codigo is not 200) throw ErrorIa.PorEstado(codigo, conexion.Modelo);

        using var doc = JsonDocument.Parse(cuerpo);
        var opcion = doc.RootElement.GetProperty("choices")[0];
        var mensaje = opcion.GetProperty("message");
        if (mensaje.TryGetProperty("refusal", out var negativa) && negativa.ValueKind == JsonValueKind.String)
            throw new ErrorIa(ErrorIa.Rechazo);
        if (opcion.TryGetProperty("finish_reason", out var fin) && fin.GetString() == "content_filter")
            throw new ErrorIa(ErrorIa.Rechazo);
        return mensaje.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()! : "";
    }
}
