using System.Net;
using System.Text.Json;
using Acordate.Models;
using Acordate.Services.Google;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;

namespace Acordate.Tests.Services;

public class ClienteGoogleTests
{
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 13, 0, 0, TimeSpan.Zero));
    private readonly ManejadorFalso _http = new();
    private readonly JsFalso _js = new();
    private readonly ClienteGoogle _cliente;

    public ClienteGoogleTests()
    {
        _tiempo.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires"));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Google:ClientId"] = "id.apps.googleusercontent.com" }).Build();
        _cliente = new ClienteGoogle(_js, new HttpClient(_http), config, _tiempo);
    }

    private static readonly CalendarioGoogle Feriados = new("es.ar#holiday@group.v.calendar.google.com", "Feriados", "#16a765", false);

    private static string Evento(string id, string titulo) =>
        "{\"id\":\"" + id + "\",\"status\":\"confirmed\",\"summary\":\"" + titulo + "\",\"start\":{\"date\":\"2026-12-25\"},\"end\":{\"date\":\"2026-12-26\"}}";

    [Fact]
    public async Task Eventos_EscapaElIdPideLaVentanaYJuntaLasPaginas()
    {
        await _cliente.PedirTokenAsync(interactivo: true);
        _http.Respuestas.Enqueue((HttpStatusCode.OK, "{\"items\":[" + Evento("a", "Navidad") + "],\"nextPageToken\":\"p2\"}"));
        _http.Respuestas.Enqueue((HttpStatusCode.OK, "{\"items\":[" + Evento("b", "Año nuevo") + "]}"));

        var eventos = await _cliente.EventosAsync(Feriados, new DateTime(2026, 11, 1), new DateTime(2027, 6, 9));

        Assert.Equal(["Navidad", "Año nuevo"], eventos.Select(e => e.Titulo));
        var primera = _http.Pedidos[0].AbsoluteUri;
        Assert.Contains("/calendars/es.ar%23holiday%40group.v.calendar.google.com/events?", primera);
        Assert.Contains("timeMin=2026-11-01T00%3A00%3A00-03%3A00", primera);
        Assert.Contains("timeMax=2027-06-09T00%3A00%3A00-03%3A00", primera);
        Assert.Contains("pageToken=p2", _http.Pedidos[1].AbsoluteUri);
        Assert.Equal("Bearer tok", _http.Autorizaciones[0]);
    }

    [Fact]
    public async Task Respuesta401_LanzaErrorGoogle401()
    {
        _http.Respuestas.Enqueue((HttpStatusCode.Unauthorized, "{}"));
        var e = await Assert.ThrowsAsync<ErrorGoogle>(() => _cliente.CalendariosAsync());
        Assert.Equal(401, e.Status);
    }

    [Fact]
    public async Task SinRed_LanzaErrorGoogleSinStatus()
    {
        _http.Excepcion = new HttpRequestException("sin red");
        var e = await Assert.ThrowsAsync<ErrorGoogle>(() => _cliente.CalendariosAsync());
        Assert.Null(e.Status);
    }

    [Fact]
    public async Task Timeout_LanzaErrorGoogleSinStatus()
    {
        _http.Excepcion = new TaskCanceledException("timeout");
        var e = await Assert.ThrowsAsync<ErrorGoogle>(() => _cliente.CalendariosAsync());
        Assert.Null(e.Status);
    }

    [Fact]
    public async Task PedirToken_UsuarioCancela_DevuelveFalse()
    {
        _js.RespuestaToken = "null";
        Assert.False(await _cliente.PedirTokenAsync(interactivo: true));
    }

    [Fact]
    public async Task PedirToken_GoogleNoCarga_LanzaErrorGoogleSinStatus()
    {
        _js.RespuestaToken = """{"error":"red"}""";
        var e = await Assert.ThrowsAsync<ErrorGoogle>(() => _cliente.PedirTokenAsync(interactivo: false));
        Assert.Null(e.Status);
    }

    // ---- Fase 6b: escribir ----

    private static readonly EventoGoogleDeseado Deseado = new(Guid.NewGuid(), "Banco", null, new(2026, 12, 10), new(15, 30), null);
    private const string RespuestaEvento = """{"id":"ev1","etag":"\"e2\"","status":"confirmed","summary":"Banco","updated":"2026-12-09T14:00:00.000Z","start":{"dateTime":"2026-12-10T15:30:00-03:00"},"end":{"dateTime":"2026-12-10T16:00:00-03:00"}}""";

    [Fact]
    public async Task PedirToken_PideLosDosPermisos()
    {
        await _cliente.PedirTokenAsync(interactivo: true);
        var permisos = (string)_js.ArgumentosToken![1]!;
        Assert.Contains("https://www.googleapis.com/auth/calendar.readonly", permisos);
        Assert.Contains("https://www.googleapis.com/auth/calendar.app.created", permisos);
    }

    [Fact]
    public async Task ReemplazarEvento_HacePutEnElCalendarioYDevuelveElEtag()
    {
        await _cliente.PedirTokenAsync(interactivo: true);
        _http.Respuestas.Enqueue((HttpStatusCode.OK, RespuestaEvento));

        var e = await _cliente.ReemplazarEventoAsync("cal@group.calendar.google.com", "ev1", Deseado);

        Assert.Equal(HttpMethod.Put, _http.Metodos[0]);
        Assert.Contains("/calendars/cal%40group.calendar.google.com/events/ev1", _http.Pedidos[0].AbsoluteUri);
        Assert.Equal(("ev1", "\"e2\""), (e.Id, e.Etag));
    }

    [Fact]
    public async Task BorrarEvento_404_NoEsError()
    {
        _http.Respuestas.Enqueue((HttpStatusCode.NotFound, "{}"));
        await _cliente.BorrarEventoAsync("cal", "ev1");
        Assert.Equal(HttpMethod.Delete, _http.Metodos[0]);
    }

    [Fact]
    public async Task Cambios_SinToken_LecturaCompletaConBorrados_YConToken_UsaElToken()
    {
        _http.Respuestas.Enqueue((HttpStatusCode.OK, "{\"items\":[" + RespuestaEvento + "],\"nextPageToken\":\"p2\"}"));
        _http.Respuestas.Enqueue((HttpStatusCode.OK, "{\"items\":[],\"nextSyncToken\":\"s1\"}"));
        var (eventos, token) = await _cliente.CambiosAsync("cal", null);
        Assert.Single(eventos);
        Assert.Equal("s1", token);
        Assert.Contains("showDeleted=true", _http.Pedidos[0].AbsoluteUri);
        Assert.DoesNotContain("syncToken", _http.Pedidos[0].AbsoluteUri);
        Assert.Contains("pageToken=p2", _http.Pedidos[1].AbsoluteUri);

        _http.Respuestas.Enqueue((HttpStatusCode.OK, "{\"items\":[],\"nextSyncToken\":\"s2\"}"));
        var (_, token2) = await _cliente.CambiosAsync("cal", "s1");
        Assert.Contains("syncToken=s1", _http.Pedidos[2].AbsoluteUri);
        Assert.Equal("s2", token2);
    }

    [Fact]
    public async Task Cambios_410_LanzaErrorGoogle410()
    {
        _http.Respuestas.Enqueue((HttpStatusCode.Gone, "{}"));
        var e = await Assert.ThrowsAsync<ErrorGoogle>(() => _cliente.CambiosAsync("cal", "viejo"));
        Assert.Equal(410, e.Status);
    }

    private sealed class ManejadorFalso : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Status, string Cuerpo)> Respuestas { get; } = new();
        public List<Uri> Pedidos { get; } = [];
        public List<HttpMethod> Metodos { get; } = [];
        public List<string?> Autorizaciones { get; } = [];
        public Exception? Excepcion { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Pedidos.Add(request.RequestUri!);
            Metodos.Add(request.Method);
            Autorizaciones.Add(request.Headers.Authorization?.ToString());
            if (Excepcion is { } e) throw e;
            var (status, cuerpo) = Respuestas.Dequeue();
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(cuerpo) });
        }
    }

    /// <summary>IJSRuntime que devuelve un módulo cuyo pedirToken contesta el JSON configurado.</summary>
    private sealed class JsFalso : IJSRuntime, IJSObjectReference
    {
        public string RespuestaToken { get; set; } = """{"token":"tok","expiraEnSeg":3600}""";
        public object?[]? ArgumentosToken { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => identifier switch
        {
            "import" => new((TValue)(object)this),
            "pedirToken" => Token<TValue>(args),
            _ => new(default(TValue)!),
        };

        private ValueTask<TValue> Token<TValue>(object?[]? args)
        {
            ArgumentosToken = args;
            return new(JsonSerializer.Deserialize<TValue>(RespuestaToken, JsonSerializerOptions.Web)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
