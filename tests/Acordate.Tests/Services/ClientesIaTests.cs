using System.Net;
using System.Text;
using System.Text.Json;
using Acordate.Models;
using Acordate.Services.Ia;

namespace Acordate.Tests.Services;

public class ClientesIaTests
{
    /// <summary>Guarda el último pedido y contesta lo que se le diga (o tira una excepción de red).</summary>
    private sealed class HandlerFalso(HttpStatusCode status, string cuerpo, Exception? error = null) : HttpMessageHandler
    {
        public HttpRequestMessage? Pedido { get; private set; }
        public string? CuerpoPedido { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Pedido = request;
            CuerpoPedido = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            if (error is not null) throw error;
            return new HttpResponseMessage(status) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };
        }
    }

    private static ConexionIa Con(ProveedorIa p, string modelo = "m1") => new() { Proveedor = p, Clave = "k1", Modelo = modelo };

    private static IClienteIa Cliente(ProveedorIa p, HandlerFalso h) => p switch
    {
        ProveedorIa.Gemini => new ClienteGemini(new HttpClient(h), Con(p)),
        ProveedorIa.OpenAi => new ClienteOpenAi(new HttpClient(h), Con(p)),
        _ => new ClienteClaude(new HttpClient(h), Con(p)),
    };

    [Fact]
    public async Task Gemini_ArmaPedido()
    {
        var h = new HandlerFalso(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"Hola "},{"text":"mundo"}]},"finishReason":"STOP"}]}""");

        var r = await Cliente(ProveedorIa.Gemini, h).CompletarAsync("instr", "texto", CancellationToken.None);

        Assert.Equal("Hola mundo", r);
        Assert.Equal(HttpMethod.Post, h.Pedido!.Method);
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/m1:generateContent", h.Pedido.RequestUri!.ToString());
        Assert.Equal("k1", h.Pedido.Headers.GetValues("x-goog-api-key").Single());
        Assert.Contains("texto", h.CuerpoPedido);
        Assert.Contains("instr", h.CuerpoPedido);
    }

    [Fact]
    public async Task OpenAi_ArmaPedido()
    {
        var h = new HandlerFalso(HttpStatusCode.OK, """{"choices":[{"message":{"role":"assistant","content":"Listo"},"finish_reason":"stop"}]}""");

        var r = await Cliente(ProveedorIa.OpenAi, h).CompletarAsync("instr", "texto", CancellationToken.None);

        Assert.Equal("Listo", r);
        Assert.Equal("https://api.openai.com/v1/chat/completions", h.Pedido!.RequestUri!.ToString());
        Assert.Equal("Bearer k1", h.Pedido.Headers.Authorization!.ToString());
        var cuerpo = JsonDocument.Parse(h.CuerpoPedido!).RootElement;
        Assert.Equal("m1", cuerpo.GetProperty("model").GetString());
        Assert.Equal("system", cuerpo.GetProperty("messages")[0].GetProperty("role").GetString());
        Assert.Equal("texto", cuerpo.GetProperty("messages")[1].GetProperty("content").GetString());
    }

    [Theory]
    [InlineData(ProveedorIa.Gemini, HttpStatusCode.Unauthorized)]
    [InlineData(ProveedorIa.Gemini, HttpStatusCode.Forbidden)]
    [InlineData(ProveedorIa.OpenAi, HttpStatusCode.Unauthorized)]
    [InlineData(ProveedorIa.Claude, HttpStatusCode.Unauthorized)]
    public async Task ClaveInvalida_SeTraduce(ProveedorIa p, HttpStatusCode status)
    {
        var h = new HandlerFalso(status, """{"error":{"type":"authentication_error","message":"x"}}""");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(p, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.ClaveInvalida, e.Message);
    }

    [Fact]
    public async Task Gemini_ClaveNoValidaConCodigo400_SeTraduce()
    {
        var h = new HandlerFalso(HttpStatusCode.BadRequest, """{"error":{"code":400,"message":"API key not valid. Please pass a valid API key.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(ProveedorIa.Gemini, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.ClaveInvalida, e.Message);
    }

    [Theory]
    [InlineData(ProveedorIa.Gemini)]
    [InlineData(ProveedorIa.OpenAi)]
    [InlineData(ProveedorIa.Claude)]
    public async Task Cuota_SeTraduce(ProveedorIa p)
    {
        var h = new HandlerFalso(HttpStatusCode.TooManyRequests, """{"error":{"type":"rate_limit_error","message":"x"}}""");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(p, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.Cuota, e.Message);
    }

    [Theory]
    [InlineData(ProveedorIa.Gemini)]
    [InlineData(ProveedorIa.OpenAi)]
    [InlineData(ProveedorIa.Claude)]
    public async Task ModeloInexistente_SeTraduce(ProveedorIa p)
    {
        var h = new HandlerFalso(HttpStatusCode.NotFound, """{"error":{"type":"not_found_error","message":"x"}}""");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(p, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.ModeloInexistente("m1"), e.Message);
    }

    [Theory]
    [InlineData(ProveedorIa.Gemini)]
    [InlineData(ProveedorIa.OpenAi)]
    [InlineData(ProveedorIa.Claude)]
    public async Task OtroError_DiceElCodigo(ProveedorIa p)
    {
        var h = new HandlerFalso(HttpStatusCode.InternalServerError, "{}");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(p, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal("La IA devolvió un error (código 500).", e.Message);
    }

    [Theory]
    [InlineData(ProveedorIa.Gemini)]
    [InlineData(ProveedorIa.OpenAi)]
    [InlineData(ProveedorIa.Claude)]
    public async Task SinRed_SeTraduce(ProveedorIa p)
    {
        var h = new HandlerFalso(HttpStatusCode.OK, "", new HttpRequestException("sin red"));

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(p, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.SinConexion, e.Message);
    }

    [Fact]
    public async Task Gemini_Bloqueado_EsRechazo()
    {
        var h = new HandlerFalso(HttpStatusCode.OK, """{"promptFeedback":{"blockReason":"SAFETY"}}""");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(ProveedorIa.Gemini, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.Rechazo, e.Message);
    }

    [Fact]
    public async Task OpenAi_Negativa_EsRechazo()
    {
        var h = new HandlerFalso(HttpStatusCode.OK, """{"choices":[{"message":{"role":"assistant","content":null,"refusal":"no"},"finish_reason":"stop"}]}""");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(ProveedorIa.OpenAi, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.Rechazo, e.Message);
    }

    [Fact]
    public async Task Claude_ArmaPedido_YDevuelveTexto()
    {
        var h = new HandlerFalso(HttpStatusCode.OK, """{"id":"msg_1","type":"message","role":"assistant","model":"m1","content":[{"type":"text","text":"Mejorado"}],"stop_reason":"end_turn","stop_sequence":null,"usage":{"input_tokens":1,"output_tokens":1}}""");

        var r = await Cliente(ProveedorIa.Claude, h).CompletarAsync("instr", "texto", CancellationToken.None);

        Assert.Equal("Mejorado", r);
        // Directo por HTTP: la librería de C# no funciona dentro del navegador.
        Assert.Equal("https://api.anthropic.com/v1/messages", h.Pedido!.RequestUri!.ToString());
        Assert.Equal("k1", h.Pedido.Headers.GetValues("x-api-key").Single());
        Assert.Equal("2026-10-21", h.Pedido.Headers.GetValues("anthropic-version").Single());
        Assert.Equal("true", h.Pedido.Headers.GetValues("anthropic-dangerous-direct-browser-access").Single());
        Assert.Contains("server-side-fallback-2026-07-01", string.Join(",", h.Pedido.Headers.GetValues("anthropic-beta")));
        var cuerpo = JsonDocument.Parse(h.CuerpoPedido!).RootElement;
        Assert.Equal("m1", cuerpo.GetProperty("model").GetString());
        Assert.Equal("default", cuerpo.GetProperty("fallbacks").GetString());
        Assert.Equal("low", cuerpo.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.False(cuerpo.TryGetProperty("temperature", out _));
        Assert.Equal("instr", cuerpo.GetProperty("system").GetString());
        Assert.Equal("user", cuerpo.GetProperty("messages")[0].GetProperty("role").GetString());
        Assert.Equal("texto", cuerpo.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    [Fact]
    public async Task Claude_Rechazo_SeTraduce()
    {
        var h = new HandlerFalso(HttpStatusCode.OK, """{"id":"msg_1","type":"message","role":"assistant","model":"m1","content":[],"stop_reason":"refusal","stop_sequence":null,"usage":{"input_tokens":1,"output_tokens":0}}""");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => Cliente(ProveedorIa.Claude, h).CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.Rechazo, e.Message);
    }
}
