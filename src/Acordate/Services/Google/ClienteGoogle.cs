using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Acordate.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;

namespace Acordate.Services.Google;

/// <summary>Cliente real: token con Google Identity Services (JS) y la API REST de Calendar v3 con HttpClient.</summary>
public sealed class ClienteGoogle(IJSRuntime js, HttpClient http, IConfiguration config, TimeProvider tiempo) : IClienteGoogle
{
    public const string Permisos = "https://www.googleapis.com/auth/calendar.readonly";
    private const string Api = "https://www.googleapis.com/calendar/v3";

    private Task<IJSObjectReference>? _modulo;
    private string? _token;

    private string? ClientId => config["Google:ClientId"] is { Length: > 0 } id ? id : null;

    public bool Configurado => ClientId is not null;
    public DateTime? TokenVenceEn { get; private set; }

    private Task<IJSObjectReference> Modulo() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-google.js").AsTask();

    /// <summary>Lo que devuelve pedirToken: el token, o Error = "red" si no se pudo llegar a Google.</summary>
    private sealed record RespuestaToken(string? Token, int ExpiraEnSeg, string? Error);

    public async Task<bool> PedirTokenAsync(bool interactivo)
    {
        if (ClientId is not { } clientId) return false;
        try
        {
            var r = await (await Modulo()).InvokeAsync<RespuestaToken?>("pedirToken", clientId, Permisos, interactivo);
            if (r?.Error == "red") throw new ErrorGoogle(null, "No se pudo cargar Google Identity Services");
            if (r?.Token is null) return false;
            _token = r.Token;
            TokenVenceEn = tiempo.GetLocalNow().DateTime.AddSeconds(r.ExpiraEnSeg);
            return true;
        }
        catch (JSException e)
        {
            // Típicamente, el módulo o el script de Google no cargan (sin red): es un error de conexión, no un "volvé a entrar".
            throw new ErrorGoogle(null, e.Message);
        }
    }

    public async Task RevocarAsync()
    {
        if (_token is { } t) await (await Modulo()).InvokeVoidAsync("revocar", t);
        _token = null;
        TokenVenceEn = null;
    }

    public async Task<IReadOnlyList<CalendarioGoogle>> CalendariosAsync() =>
        MapeoGoogle.Calendarios(await GetAsync($"{Api}/users/me/calendarList?minAccessRole=reader"));

    public async Task<IReadOnlyList<EventoExterno>> EventosAsync(CalendarioGoogle cal, DateTime desde, DateTime hasta)
    {
        var zona = tiempo.LocalTimeZone;
        var eventos = new List<EventoExterno>();
        string? pagina = null;
        do
        {
            var url = $"{Api}/calendars/{Uri.EscapeDataString(cal.Id)}/events?singleEvents=true&maxResults=250"
                      + $"&timeMin={Uri.EscapeDataString(Rfc3339(desde, zona))}&timeMax={Uri.EscapeDataString(Rfc3339(hasta, zona))}"
                      + (pagina is null ? "" : $"&pageToken={Uri.EscapeDataString(pagina)}");
            var respuesta = await GetAsync(url);
            eventos.AddRange(MapeoGoogle.Eventos(respuesta, cal.Id, cal.Color, zona));
            pagina = MapeoGoogle.SiguientePagina(respuesta);
        } while (pagina is not null);
        return eventos;
    }

    private static string Rfc3339(DateTime local, TimeZoneInfo zona) =>
        new DateTimeOffset(local, zona.GetUtcOffset(local)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    private async Task<JsonElement> GetAsync(string url)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, url);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await http.SendAsync(pedido);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // Sin red o sin respuesta a tiempo.
            throw new ErrorGoogle(null, e.Message);
        }

        using (respuesta)
        {
            if (!respuesta.IsSuccessStatusCode) throw new ErrorGoogle((int)respuesta.StatusCode, respuesta.ReasonPhrase ?? "");
            try
            {
                using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
                return doc.RootElement.Clone();
            }
            catch (Exception e) when (e is JsonException or HttpRequestException or TaskCanceledException)
            {
                throw new ErrorGoogle(null, e.Message);
            }
        }
    }
}
