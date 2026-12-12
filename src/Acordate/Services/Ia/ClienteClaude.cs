using Acordate.Models;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace Acordate.Services.Ia;

/// <summary>Claude, con el SDK oficial de Anthropic, llamado directo desde el navegador.</summary>
public sealed class ClienteClaude(HttpClient http, ConexionIa conexion) : IClienteIa
{
    public async Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct)
    {
        var cliente = new AnthropicClient
        {
            ApiKey = conexion.Clave,
            HttpClient = http,
            MaxRetries = 0,
        }.WithOptions(o => o with { ExtraHeaders = new Dictionary<string, string> { ["anthropic-dangerous-direct-browser-access"] = "true" } });

        BetaMessage respuesta;
        try
        {
            respuesta = await cliente.Beta.Messages.Create(new MessageCreateParams
            {
                Model = conexion.Modelo,
                MaxTokens = 4096,
                System = instrucciones,
                OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                Messages = [new BetaUserMessageParam { Content = texto }],
            }, ct);
        }
        catch (AnthropicUnauthorizedException) { throw new ErrorIa(ErrorIa.ClaveInvalida); }
        catch (AnthropicForbiddenException) { throw new ErrorIa(ErrorIa.ClaveInvalida); }
        catch (AnthropicNotFoundException) { throw new ErrorIa(ErrorIa.ModeloInexistente(conexion.Modelo)); }
        catch (AnthropicRateLimitException) { throw new ErrorIa(ErrorIa.Cuota); }
        catch (AnthropicApiException e) { throw ErrorIa.PorEstado((int)e.StatusCode, conexion.Modelo); }
        catch (AnthropicIOException) { throw new ErrorIa(ErrorIa.SinConexion); }
        catch (HttpRequestException) { throw new ErrorIa(ErrorIa.SinConexion); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new ErrorIa(ErrorIa.SinConexion); }

        if (respuesta.StopReason == "refusal") throw new ErrorIa(ErrorIa.Rechazo);
        return string.Concat(respuesta.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
    }
}
