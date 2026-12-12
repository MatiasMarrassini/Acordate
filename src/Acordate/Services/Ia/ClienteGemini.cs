using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Acordate.Models;

namespace Acordate.Services.Ia;

/// <summary>Gemini (Google AI Studio), por la API generateContent.</summary>
public sealed class ClienteGemini(HttpClient http, ConexionIa conexion) : IClienteIa
{
    public async Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct)
    {
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(conexion.Modelo)}:generateContent";
        using var pedido = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new
            {
                systemInstruction = new { parts = new[] { new { text = instrucciones } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = texto } } } },
            }),
        };
        pedido.Headers.Add("x-goog-api-key", conexion.Clave);

        var (codigo, cuerpo) = await HttpIa.EnviarAsync(http, pedido, ct);
        if (codigo is not 200)
        {
            // Gemini contesta 400 (no 401) cuando la clave no es válida.
            if (codigo == 400 && (cuerpo.Contains("API_KEY_INVALID") || cuerpo.Contains("API key not valid")))
                throw new ErrorIa(ErrorIa.ClaveInvalida);
            throw ErrorIa.PorEstado(codigo, conexion.Modelo);
        }

        using var doc = JsonDocument.Parse(cuerpo);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidatos) || candidatos.GetArrayLength() == 0)
            throw new ErrorIa(ErrorIa.Rechazo);
        var candidato = candidatos[0];
        if (candidato.TryGetProperty("finishReason", out var fin) && fin.GetString() is "SAFETY" or "PROHIBITED_CONTENT" or "BLOCKLIST")
            throw new ErrorIa(ErrorIa.Rechazo);

        var sb = new StringBuilder();
        if (candidato.TryGetProperty("content", out var contenido) && contenido.TryGetProperty("parts", out var partes))
            foreach (var parte in partes.EnumerateArray())
                if (parte.TryGetProperty("text", out var t)) sb.Append(t.GetString());
        return sb.ToString();
    }
}
