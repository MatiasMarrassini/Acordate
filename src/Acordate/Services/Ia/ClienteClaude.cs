using System.Net.Http.Json;
using System.Text.Json;
using Acordate.Models;

namespace Acordate.Services.Ia;

/// <summary>
/// Claude, por la API de Mensajes, llamado directo desde el navegador.
/// Va por HTTP y no con la librería oficial de C#: esa librería no funciona dentro del navegador
/// (tira PlatformNotSupportedException) y además pesaba ~4 MB en la carga de la app.
/// </summary>
public sealed class ClienteClaude(HttpClient http, ConexionIa conexion) : IClienteIa
{
    public async Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
        {
            Content = JsonContent.Create(new
            {
                model = conexion.Modelo,
                max_tokens = 4096,
                system = instrucciones,
                output_config = new { effort = "low" },
                // Si el modelo declina por sus filtros, la API reintenta sola con otro modelo.
                fallbacks = "default",
                messages = new[] { new { role = "user", content = texto } },
            }),
        };
        pedido.Headers.Add("x-api-key", conexion.Clave);
        pedido.Headers.Add("anthropic-version", "2026-10-21");
        pedido.Headers.Add("anthropic-beta", "server-side-fallback-2026-07-01");
        pedido.Headers.Add("anthropic-dangerous-direct-browser-access", "true");

        var (codigo, cuerpo) = await HttpIa.EnviarAsync(http, pedido, ct);
        if (codigo is not 200) throw ErrorIa.PorEstado(codigo, conexion.Modelo);

        using var doc = JsonDocument.Parse(cuerpo);
        var raiz = doc.RootElement;
        if (raiz.TryGetProperty("stop_reason", out var fin) && fin.GetString() == "refusal")
            throw new ErrorIa(ErrorIa.Rechazo);
        return string.Concat(raiz.GetProperty("content").EnumerateArray()
            .Where(b => b.GetProperty("type").GetString() == "text")
            .Select(b => b.GetProperty("text").GetString()));
    }
}
