using Acordate.Models;
using Acordate.Services.Sync;
using Acordate.Storage;
using Microsoft.Extensions.Configuration;

namespace Acordate.Services.Google;

/// <summary>No se pudo llegar a Google (sin red o el script no cargó).</summary>
public sealed class ErrorSesionGoogle(string mensaje) : Exception(mensaje);

public enum ResultadoSesion { Listo, Cancelado, SinDrive }

/// <summary>
/// La única sesión de Google del dispositivo: un solo token para Drive y Calendar. Recuerda qué permisos se dieron,
/// porque renovar en silencio pidiendo uno que no se dio falla (Google necesitaría un clic).
/// </summary>
public sealed class SesionGoogle(IPuertaGis gis, IConfiguration config, RegistroBorrados registro, IAlmacenSync almacen, TimeProvider tiempo)
{
    public const string Todos = ClienteDrive.Permiso + " " + ClienteGoogle.Permisos;
    private static readonly TimeSpan Margen = TimeSpan.FromMinutes(2);
    // En los últimos minutos, un clic renueva antes de que venza (así no llega a aparecer «Reconectar»).
    private static readonly TimeSpan Anticipo = TimeSpan.FromMinutes(10);
    private DateTime? _preparadaPara;

    private HashSet<string>? _dados;
    private bool _escuchando;

    /// <summary>Se renovó el permiso con un clic del usuario: Drive y Calendar pueden volver solos.</summary>
    public event Action? Renovada;
    // Drive y Calendar renuevan con el mismo vencimiento: un solo pedido a Google a la vez.
    private readonly SemaphoreSlim _pedido = new(1, 1);

    private string? ClientId => config["Google:ClientId"] is { Length: > 0 } id ? id : null;

    public bool Configurado => ClientId is not null;
    public string? TokenActual { get; private set; }
    public DateTime? VenceEn { get; private set; }

    private DateTime Ahora => tiempo.GetLocalNow().DateTime;

    /// <summary>«Entrar con Google»: los tres permisos en una sola ventana. False si se canceló o no se dio Drive.</summary>
    public async Task<ResultadoSesion> EntrarAsync()
    {
        await _pedido.WaitAsync();
        try
        {
            if (!await PedirAsync(Todos, interactivo: true, sumar: false)) return ResultadoSesion.Cancelado;
            return await TieneAsync(ClienteDrive.Permiso) ? ResultadoSesion.Listo : ResultadoSesion.SinDrive;
        }
        finally
        {
            _pedido.Release();
        }
    }

    /// <summary>
    /// Al arrancar: los botones de Google abren su ventana en el toque mismo (en el iPhone, si se abre después de esperar, Safari la bloquea).
    /// </summary>
    public async Task PrepararVentanaAsync()
    {
        if (ClientId is not { } clientId) return;
        await gis.PrepararVentanaAsync(clientId, Todos, (await almacen.LeerAsync()).Cuenta);
    }

    /// <summary>Un token que sirve para <paramref name="permisos"/>, o null si no se dieron (o se canceló).</summary>
    public async Task<string?> TokenAsync(string permisos, bool interactivo)
    {
        await _pedido.WaitAsync();
        try
        {
            return await TokenUnoPorVezAsync(permisos, interactivo);
        }
        finally
        {
            _pedido.Release();
        }
    }

    private async Task<string?> TokenUnoPorVezAsync(string permisos, bool interactivo)
    {
        var pedidos = Separar(permisos);
        var dados = await DadosAsync();
        var todosDados = pedidos.IsSubsetOf(dados);

        if (todosDados && TokenActual is not null && VenceEn > Ahora + Margen)
        {
            if (VenceEn < Ahora + Anticipo && _preparadaPara != VenceEn)
            {
                _preparadaPara = VenceEn;
                await PrepararRenovacionAsync(dados);
            }
            return TokenActual;
        }
        if (!interactivo)
        {
            // En silencio solo se pide lo que ya se dio: pedir algo nuevo necesita la ventana.
            if (!todosDados) return null;
            if (!await PedirAsync(string.Join(' ', dados), interactivo: false, sumar: true))
            {
                await PrepararRenovacionAsync(dados);
                return null;
            }
        }
        else if (!await PedirAsync(permisos, interactivo: true, sumar: true))
        {
            return null;
        }

        return pedidos.IsSubsetOf(await DadosAsync()) ? TokenActual : null;
    }

    // En silencio no se pudo (el navegador bloquea la ventanita de Google sin un clic): se renueva en el próximo clic.
    private async Task PrepararRenovacionAsync(HashSet<string> dados)
    {
        if (ClientId is not { } clientId || dados.Count == 0) return;
        if (!_escuchando)
        {
            _escuchando = true;
            gis.Renovado += r => _ = AlRenovarSeguroAsync(r);
        }
        await gis.RenovarAlTocarAsync(clientId, string.Join(' ', dados.Order()), (await almacen.LeerAsync()).Cuenta);
    }

    private async Task AlRenovarSeguroAsync(RespuestaGis r)
    {
        try { await AlRenovarAsync(r); }
        catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo guardar el permiso renovado de Google: {e.Message}"); }
    }

    private async Task AlRenovarAsync(RespuestaGis r)
    {
        if (r.Token is null) return;
        await _pedido.WaitAsync();
        try
        {
            // Si mientras tanto se tocó «Salir», no se vuelve a entrar.
            if ((await DadosAsync()).Count == 0) return;
            TokenActual = r.Token;
            VenceEn = Ahora.AddSeconds(r.ExpiraEnSeg);
            var dados = Separar(r.Scope ?? "");
            dados.UnionWith(await DadosAsync());
            await GuardarDadosAsync(dados);
        }
        finally
        {
            _pedido.Release();
        }
        if (TokenActual == r.Token) Renovada?.Invoke();
    }

    public async Task<bool> TieneAsync(string permisos) => Separar(permisos).IsSubsetOf(await DadosAsync());

    /// <summary>Revoca el permiso entero y olvida los permisos dados («Salir»).</summary>
    public async Task RevocarAsync()
    {
        if (TokenActual is { } t)
            try { await gis.RevocarAsync(t); }
            catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo revocar el token de Google: {e.Message}"); }
        TokenActual = null;
        VenceEn = null;
        _preparadaPara = null;
        await gis.CancelarRenovacionAsync();
        await GuardarDadosAsync([]);
    }

    private async Task<bool> PedirAsync(string permisos, bool interactivo, bool sumar)
    {
        if (ClientId is not { } clientId) return false;
        // Con ventana se sugiere la cuenta de la sesión, para no cambiar de cuenta sin querer.
        var hint = interactivo ? (await almacen.LeerAsync()).Cuenta : null;
        var r = await gis.PedirAsync(clientId, permisos, interactivo, hint);
        if (r?.Error == "red") throw new ErrorSesionGoogle("No se pudo cargar Google Identity Services");
        if (r?.Token is null) return false;

        TokenActual = r.Token;
        VenceEn = Ahora.AddSeconds(r.ExpiraEnSeg);
        var dados = Separar(r.Scope ?? permisos);
        if (sumar) dados.UnionWith(await DadosAsync());
        await GuardarDadosAsync(dados);
        return true;
    }

    private async Task<HashSet<string>> DadosAsync()
    {
        if (_dados is not null) return _dados;
        var e = await almacen.LeerAsync();
        // Quien entró antes de la sesión única no tiene los permisos anotados: había dado Drive y Calendar.
        _dados = e.PermisosGoogle.Count == 0 && e.Activa ? Separar(Todos) : [.. e.PermisosGoogle];
        return _dados;
    }

    private async Task GuardarDadosAsync(HashSet<string> dados)
    {
        _dados = dados;
        await registro.ActualizarAsync(e => e with { PermisosGoogle = [.. dados.Order()] });
    }

    private static HashSet<string> Separar(string permisos) =>
        [.. permisos.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
}
