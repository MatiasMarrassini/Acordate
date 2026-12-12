namespace Acordate.Services.Ia;

/// <summary>Envía un pedido a la IA y traduce los problemas de red a un <see cref="ErrorIa"/>.</summary>
internal static class HttpIa
{
    public static async Task<(int Codigo, string Cuerpo)> EnviarAsync(HttpClient http, HttpRequestMessage pedido, CancellationToken ct)
    {
        try
        {
            using var respuesta = await http.SendAsync(pedido, ct);
            return ((int)respuesta.StatusCode, await respuesta.Content.ReadAsStringAsync(ct));
        }
        catch (HttpRequestException)
        {
            throw new ErrorIa(ErrorIa.SinConexion);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ErrorIa(ErrorIa.SinConexion);
        }
    }
}
