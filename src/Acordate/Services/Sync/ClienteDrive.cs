using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;

namespace Acordate.Services.Sync;

/// <summary>Cliente real: token con Google Identity Services (el mismo módulo que Calendar) y la API REST de Drive v3.</summary>
public sealed class ClienteDrive(IJSRuntime js, IConfiguration config, TimeProvider tiempo) : IClienteDrive
{
    public const string Permiso = "https://www.googleapis.com/auth/drive.appdata";
    public const string Nombre = "acordate.json";
    private const string Api = "https://www.googleapis.com/drive/v3";
    private const string Subida = "https://www.googleapis.com/upload/drive/v3";

    // Propio, con más espera que el compartido: el archivo puede llevar fotos de las notas.
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private Task<IJSObjectReference>? _modulo;
    private string? _token;

    private string? ClientId => config["Google:ClientId"] is { Length: > 0 } id ? id : null;

    public bool Configurado => ClientId is not null;
    public DateTime? TokenVenceEn { get; private set; }

    private Task<IJSObjectReference> Modulo() =>
        _modulo ??= js.InvokeAsync<IJSObjectReference>("import", "./js/acordate-google.js").AsTask();

    private sealed record RespuestaToken(string? Token, int ExpiraEnSeg, string? Error);

    public async Task<bool> PedirTokenAsync(bool interactivo)
    {
        if (ClientId is not { } clientId) return false;
        // Mientras el token siga vigente, no hace falta pedir otro.
        if (!interactivo && _token is not null && TokenVenceEn > tiempo.GetLocalNow().DateTime.AddMinutes(2)) return true;
        try
        {
            var r = await (await Modulo()).InvokeAsync<RespuestaToken?>("pedirToken", clientId, Permiso, interactivo);
            if (r?.Error == "red") throw new ErrorDrive(null, "No se pudo cargar Google Identity Services");
            if (r?.Token is null) return false;
            _token = r.Token;
            TokenVenceEn = tiempo.GetLocalNow().DateTime.AddSeconds(r.ExpiraEnSeg);
            return true;
        }
        catch (JSException e)
        {
            throw new ErrorDrive(null, e.Message);
        }
    }

    public async Task RevocarAsync()
    {
        if (_token is { } t) await (await Modulo()).InvokeVoidAsync("revocar", t);
        _token = null;
        TokenVenceEn = null;
    }

    public async Task<string> CuentaAsync()
    {
        using var doc = JsonDocument.Parse(await TextoAsync(HttpMethod.Get, $"{Api}/about?fields=user(emailAddress)"));
        return doc.RootElement.GetProperty("user").GetProperty("emailAddress").GetString() ?? "";
    }

    public async Task<(string? Id, string? Json, string? Version)> BajarAsync()
    {
        var q = Uri.EscapeDataString($"name = '{Nombre}' and trashed = false");
        using var lista = JsonDocument.Parse(await TextoAsync(HttpMethod.Get, $"{Api}/files?spaces=appDataFolder&q={q}&fields=files(id,version)"));
        var archivos = lista.RootElement.GetProperty("files");
        if (archivos.GetArrayLength() == 0) return (null, null, null);
        var archivo = archivos[0];
        var id = archivo.GetProperty("id").GetString()!;
        var version = archivo.GetProperty("version").GetString();
        var json = await TextoAsync(HttpMethod.Get, $"{Api}/files/{Uri.EscapeDataString(id)}?alt=media");
        return (id, json, version);
    }

    public async Task<string> SubirAsync(string? id, string json, string? versionEsperada)
    {
        if (id is null)
        {
            // Crear: metadatos (en la carpeta privada) y contenido en un solo pedido.
            var multipart = new MultipartContent("related", "acordate-limite");
            multipart.Add(new StringContent(JsonSerializer.Serialize(new { name = Nombre, parents = new[] { "appDataFolder" } }), Encoding.UTF8, "application/json"));
            multipart.Add(new StringContent(json, Encoding.UTF8, "application/json"));
            return Version(await TextoAsync(HttpMethod.Post, $"{Subida}/files?uploadType=multipart&fields=id,version", multipart));
        }

        // Drive v3 no tiene escritura condicional: se compara la versión justo antes de reemplazar.
        var actual = Version(await TextoAsync(HttpMethod.Get, $"{Api}/files/{Uri.EscapeDataString(id)}?fields=version"));
        if (actual != versionEsperada) throw new ErrorDrive(412, "Otro dispositivo cambió el archivo");
        return Version(await TextoAsync(HttpMethod.Patch, $"{Subida}/files/{Uri.EscapeDataString(id)}?uploadType=media&fields=version",
            new StringContent(json, Encoding.UTF8, "application/json")));
    }

    public async Task BorrarArchivoAsync(string id)
    {
        try { await TextoAsync(HttpMethod.Delete, $"{Api}/files/{Uri.EscapeDataString(id)}"); }
        catch (ErrorDrive e) when (e.Status == 404) { }
    }

    private static string Version(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("version").GetString() ?? "";
    }

    private async Task<string> TextoAsync(HttpMethod metodo, string url, HttpContent? cuerpo = null)
    {
        using var pedido = new HttpRequestMessage(metodo, url) { Content = cuerpo };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _http.SendAsync(pedido);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new ErrorDrive(null, e.Message);
        }
        using (respuesta)
        {
            var texto = await respuesta.Content.ReadAsStringAsync();
            if (!respuesta.IsSuccessStatusCode) throw new ErrorDrive((int)respuesta.StatusCode, $"Drive respondió {(int)respuesta.StatusCode}");
            return texto;
        }
    }
}
