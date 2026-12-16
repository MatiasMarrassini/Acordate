using System.Text.Json;
using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services.Sync;

public enum EstadoDrive { SinConfigurar, Desactivada, Sincronizando, Sincronizada, SinConexion, Reconectar, Error, VersionNueva }

public enum ResultadoEntrar { Listo, Cancelado, OtraCuenta, HayDatosParaJuntar, SinPermisoDrive }

/// <summary>
/// Sincroniza todo con el archivo <c>acordate.json</c> de Drive (diseño de Drive): baja, junta con lo local, aplica y sube.
/// Es opcional: sin haber entrado con Google no hace ninguna llamada.
/// </summary>
public sealed class SincronizacionDrive : IDisposable
{
    public static readonly TimeSpan EsperaTrasCambio = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    private readonly IClienteDrive _drive;
    private readonly IAlmacenSync _almacen;
    private readonly IRepositorio<Recordatorio> _recordatorios;
    private readonly IRepositorio<Nota> _notas;
    private readonly ConfiguracionService _cfg;
    private readonly RecordatoriosService _svcR;
    private readonly NotasService _svcN;
    private readonly TimeProvider _tiempo;
    private readonly RegistroBorrados _borrados;
    private Task _ronda = Task.CompletedTask;

    private bool _sincronizando;
    private bool _pedido;
    private bool _aplicando;
    private ITimer? _espera;
    private DateTime _marcaCfg;
    private string? _cuentaPendiente;

    public SincronizacionDrive(IClienteDrive drive, IAlmacenSync almacen, IRepositorio<Recordatorio> recordatorios, IRepositorio<Nota> notas,
        ConfiguracionService cfg, RecordatoriosService svcR, NotasService svcN, RegistroBorrados borrados, TimeProvider tiempo)
    {
        _drive = drive;
        _almacen = almacen;
        _recordatorios = recordatorios;
        _notas = notas;
        _cfg = cfg;
        _svcR = svcR;
        _svcN = svcN;
        _tiempo = tiempo;
        _borrados = borrados;
        Estado = drive.Configurado ? EstadoDrive.Desactivada : EstadoDrive.SinConfigurar;
        _marcaCfg = cfg.Actual.ModificadoEn;

        svcR.Cambio += AlCambiarAlgo;
        svcN.Cambio += AlCambiarAlgo;
        borrados.Cambio += AlCambiarAlgo;
        cfg.Cambio += () =>
        {
            // Solo lo que viaja: los cambios de este dispositivo (el token de Calendar, etc.) no disparan nada.
            if (_cfg.Actual.ModificadoEn == _marcaCfg) return;
            _marcaCfg = _cfg.Actual.ModificadoEn;
            AlCambiarAlgo();
        };
    }

    public EstadoDrive Estado { get; private set; }
    public string? Cuenta { get; private set; }
    /// <summary>El nombre de la cuenta de Google, la última vez que se leyó (no se guarda).</summary>
    public string? NombreCuenta { get; private set; }
    public DateTime? UltimaSync { get; private set; }
    /// <summary>Cuánto pesa (en bytes UTF-8) el archivo que se subió la última vez. Null hasta la primera subida.</summary>
    public long? BytesArchivo { get; private set; }
    public string? MensajeError { get; private set; }
    /// <summary>El archivo de Drive no se pudo leer: no se sube nada encima hasta que el usuario elija reemplazarlo.</summary>
    public bool ArchivoDanado { get; private set; }

    public event Action? Cambio;

    private DateTime Ahora => _tiempo.GetLocalNow().DateTime;
    // Las marcas y los borrados se comparan en UTC (dispositivos en distintas zonas horarias).
    private DateTime AhoraUtc => _tiempo.GetUtcNow().UtcDateTime;

    public static string Serializar(ArchivoSync archivo) => JsonSerializer.Serialize(archivo, Opciones);

    /// <summary>null si el texto no es un archivo de Acordate.</summary>
    public static ArchivoSync? Leer(string json)
    {
        try
        {
            var a = JsonSerializer.Deserialize<ArchivoSync>(json, Opciones);
            if (a is null || a.Version < 1) return null;
            return a with
            {
                Recordatorios = a.Recordatorios ?? [],
                Notas = a.Notas ?? [],
                Configuracion = a.Configuracion ?? new Configuracion(),
                Borrados = a.Borrados ?? [],
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // ---- Entrar y salir ----

    /// <summary>Al abrir la app: si había cuenta, renueva el token en silencio y sincroniza.</summary>
    public async Task IniciarAsync()
    {
        var e = await _almacen.LeerAsync();
        Cuenta = e.Cuenta;
        UltimaSync = e.UltimaSync;
        if (!_drive.Configurado) { CambiarEstado(EstadoDrive.SinConfigurar); return; }
        if (!e.Activa) { CambiarEstado(EstadoDrive.Desactivada); return; }
        await SincronizarAsync();
    }

    public async Task<ResultadoEntrar> EntrarAsync()
    {
        if (!_drive.Configurado) return ResultadoEntrar.Cancelado;
        try
        {
            if (!await _drive.PedirTokenAsync(interactivo: true)) return ResultadoEntrar.Cancelado;
            var datos = await _drive.CuentaAsync();
            var cuenta = datos.Correo;
            NombreCuenta = datos.Nombre;
            var e = await _almacen.LeerAsync();
            var hayLocal = (await _recordatorios.ObtenerTodosAsync()).Count > 0 || (await _notas.ObtenerTodosAsync()).Count > 0;
            _cuentaPendiente = cuenta;

            if (hayLocal && e.Cuenta is { } anterior && anterior != cuenta) return ResultadoEntrar.OtraCuenta;
            var (_, json, _) = await _drive.BajarAsync();
            if (hayLocal && json is not null) return ResultadoEntrar.HayDatosParaJuntar;

            await ActivarAsync(cuenta, mismaCuenta: e.Cuenta == cuenta);
            // Dispositivo vacío: se baja lo de Drive tal cual (también la configuración), sin juntar.
            if (json is not null && Leer(json) is { } remoto && remoto.Version <= ArchivoSync.VersionActual) await BajarTodoAsync(remoto);
            await SincronizarAsync();
            return ResultadoEntrar.Listo;
        }
        catch (ErrorDrive ex) when (ex.Status == 403)
        {
            // Se destildó el permiso de Drive en la pantalla de Google: no se entra.
            return ResultadoEntrar.SinPermisoDrive;
        }
        catch (ErrorDrive ex)
        {
            AnotarError(ex);
            return ResultadoEntrar.Cancelado;
        }
    }

    /// <summary>Después de <see cref="ResultadoEntrar.OtraCuenta"/> o <see cref="ResultadoEntrar.HayDatosParaJuntar"/>.</summary>
    public async Task ConfirmarEntrarAsync(bool sumarLocal)
    {
        if (_cuentaPendiente is not { } cuenta) return;
        var e = await _almacen.LeerAsync();
        try
        {
            if (!sumarLocal)
            {
                // Empezar solo con lo de esta cuenta: lo local se reemplaza con lo de Drive (o queda vacío).
                var (_, json, _) = await _drive.BajarAsync();
                await BajarTodoAsync(json is null ? null : Leer(json));
            }
            await ActivarAsync(cuenta, mismaCuenta: e.Cuenta == cuenta);
            await SincronizarAsync();
        }
        catch (ErrorDrive ex)
        {
            AnotarError(ex);
        }
    }

    public async Task ReconectarAsync()
    {
        try
        {
            if (!await _drive.PedirTokenAsync(interactivo: true)) return;
            // En la ventana de Google se puede elegir otra cuenta: entonces no se sincroniza contra esa.
            if (Cuenta is { } cuenta && (await _drive.CuentaAsync()).Correo is var otra && otra != cuenta)
            {
                try { await _drive.RevocarAsync(); } catch (Exception) { /* sin red: el token vence solo */ }
                MensajeError = $"Elegiste otra cuenta de Google ({otra}). Volvé a conectar con {cuenta}.";
                CambiarEstado(EstadoDrive.Reconectar);
                return;
            }
            await SincronizarAsync();
        }
        catch (ErrorDrive ex)
        {
            AnotarError(ex);
        }
    }

    /// <summary>Deja de sincronizar. No borra nada, ni local ni en Drive.</summary>
    public async Task SalirAsync()
    {
        _espera?.Dispose();
        await _borrados.ActualizarAsync(e => e with { Activa = false, ReemplazarRemoto = false });
        // La sesión de Google es una sola (Drive y Calendar): salir es salir de todo en este dispositivo.
        try { await _drive.RevocarAsync(); } catch (Exception) { /* sin red: el token vence solo */ }
        ArchivoDanado = false;
        CambiarEstado(EstadoDrive.Desactivada);
    }

    /// <summary>Borra la copia de Drive (desde «Borrar todos los datos»).</summary>
    public async Task BorrarArchivoRemotoAsync()
    {
        if (!await _drive.PedirTokenAsync(interactivo: false)) throw new ErrorDrive(401, "No hay permiso de Google para borrar la copia en Drive.");
        // Primero se deja de sincronizar y se espera la ronda en curso: si no, podría volver a crear el archivo.
        _espera?.Dispose();
        await _borrados.ActualizarAsync(e => e with { Activa = false, ReemplazarRemoto = false });
        await _ronda;
        if ((await _drive.BajarAsync()).Id is { } id) await _drive.BorrarArchivoAsync(id);
        await _borrados.ActualizarAsync(e => e with { ArchivoId = null, VersionRemota = null });
        CambiarEstado(EstadoDrive.Desactivada);
    }

    /// <summary>
    /// «Borrar todos los datos»: este dispositivo olvida la cuenta, los borrados anotados y lo sincronizado.
    /// Al volver a entrar se comporta como un dispositivo nuevo (baja todo de Drive, sin borrar nada allá).
    /// </summary>
    public async Task OlvidarDispositivoAsync()
    {
        _espera?.Dispose();
        await _borrados.ActualizarAsync(_ => new EstadoSync());
        Cuenta = null;
        UltimaSync = null;
        BytesArchivo = null;
        ArchivoDanado = false;
        MensajeError = null;
        CambiarEstado(_drive.Configurado ? EstadoDrive.Desactivada : EstadoDrive.SinConfigurar);
    }

    /// <summary>Con el archivo de Drive dañado: lo reemplaza con lo de este dispositivo.</summary>
    public async Task ReemplazarRemotoConLocalAsync()
    {
        await _borrados.ActualizarAsync(e => e with { ReemplazarRemoto = true });
        ArchivoDanado = false;
        await SincronizarAsync();
    }

    private async Task ActivarAsync(string cuenta, bool mismaCuenta)
    {
        await _borrados.ActualizarAsync(e => e with
        {
            Activa = true,
            Cuenta = cuenta,
            ArchivoId = mismaCuenta ? e.ArchivoId : null,
            VersionRemota = mismaCuenta ? e.VersionRemota : null,
        });
        Cuenta = cuenta;
        _cuentaPendiente = null;
    }

    // ---- Cuándo ----

    private void AlCambiarAlgo()
    {
        if (_aplicando || Estado is EstadoDrive.SinConfigurar or EstadoDrive.Desactivada) return;
        ProgramarTrasCambio();
    }

    /// <summary>Varios cambios seguidos salen en una sola ronda, unos segundos después del último.</summary>
    public void ProgramarTrasCambio()
    {
        _espera?.Dispose();
        _espera = _tiempo.CreateTimer(_ => _ = SincronizarSeguroAsync(), null, EsperaTrasCambio, Timeout.InfiniteTimeSpan);
    }

    public async Task SincronizarSiTocaAsync()
    {
        if (Estado is EstadoDrive.SinConfigurar or EstadoDrive.Desactivada) return;
        if (UltimaSync is { } u && Ahora - u < Intervalo && Estado == EstadoDrive.Sincronizada) return;
        await SincronizarAsync();
    }

    private async Task SincronizarSeguroAsync()
    {
        try { await SincronizarAsync(); }
        catch (Exception e) { Console.Error.WriteLine($"Acordate: falló la sincronización con Drive: {e}"); }
    }

    /// <summary>Nunca dos a la vez: un pedido durante una ronda hace otra al terminar.</summary>
    public Task SincronizarAsync()
    {
        if (_sincronizando) { _pedido = true; return Task.CompletedTask; }
        _ronda = BucleAsync();
        return _ronda;
    }

    private async Task BucleAsync()
    {
        _sincronizando = true;
        try
        {
            do
            {
                _pedido = false;
                await RondaAsync();
            } while (_pedido && Estado == EstadoDrive.Sincronizada);
        }
        finally
        {
            _sincronizando = false;
        }
    }

    // ---- Una ronda ----

    private async Task RondaAsync()
    {
        var e = await _almacen.LeerAsync();
        if (!e.Activa || !_drive.Configurado) return;
        if (ArchivoDanado && !e.ReemplazarRemoto) return;
        CambiarEstado(EstadoDrive.Sincronizando);
        try
        {
            if (!await _drive.PedirTokenAsync(interactivo: false)) { CambiarEstado(EstadoDrive.Reconectar); return; }

            for (var intento = 0; ; intento++)
            {
                e = await _almacen.LeerAsync();
                var borradosAlEmpezar = e.Borrados;
                var local = await LocalAsync(e.Borrados);
                var (id, json, version) = await _drive.BajarAsync();

                ArchivoSync resultado;
                if (json is null || e.ReemplazarRemoto) resultado = local;
                else
                {
                    if (Leer(json) is not { } remoto)
                    {
                        ArchivoDanado = true;
                        MensajeError = "No se pudo leer tu copia en Drive.";
                        CambiarEstado(EstadoDrive.Error);
                        return;
                    }
                    if (remoto.Version > ArchivoSync.VersionActual) { CambiarEstado(EstadoDrive.VersionNueva); return; }
                    resultado = CombinadorSync.Juntar(local, remoto, AhoraUtc);
                }

                await AplicarLocalAsync(local, resultado);
                // Lo que se borró (o se deshizo) mientras se esperaba a Drive no se pisa: va en esta lista y en la próxima ronda.
                await _borrados.ActualizarAsync(actual => actual with { Borrados = FusionarBorrados(resultado.Borrados, borradosAlEmpezar, actual.Borrados), ArchivoId = id });
                if (Inactivo(await _almacen.LeerAsync())) return;

                try
                {
                    var subido = Serializar(resultado);
                    var nueva = await _drive.SubirAsync(id, subido, version);
                    UltimaSync = Ahora;
                    BytesArchivo = System.Text.Encoding.UTF8.GetByteCount(subido);
                    await _borrados.ActualizarAsync(x => x with
                    {
                        VersionRemota = nueva,
                        UltimaSync = UltimaSync,
                        ReemplazarRemoto = false,
                    });
                    MensajeError = null;
                    CambiarEstado(EstadoDrive.Sincronizada);
                    return;
                }
                catch (ErrorDrive ex) when (ex.Status == 412 && intento == 0)
                {
                    // Otro dispositivo subió en el medio: se vuelve a bajar y juntar.
                }
            }
        }
        catch (ErrorDrive ex)
        {
            AnotarError(ex);
        }
    }

    // Se salió de la cuenta o se borró la copia de Drive durante la ronda: no se sube nada.
    private static bool Inactivo(EstadoSync e) => !e.Activa;

    /// <summary>Lo juntado, más los borrados anotados durante la ronda, menos los que se deshicieron durante la ronda.</summary>
    public static List<Borrado> FusionarBorrados(IEnumerable<Borrado> juntados, IReadOnlyList<Borrado> alEmpezar, IReadOnlyList<Borrado> ahora)
    {
        var antes = alEmpezar.Select(b => b.Id).ToHashSet();
        var siguen = ahora.Select(b => b.Id).ToHashSet();
        var nuevos = ahora.Where(b => !antes.Contains(b.Id) || !alEmpezar.Contains(b)).ToList();
        var deshechos = antes.Where(id => !siguen.Contains(id)).ToHashSet();
        var idsNuevos = nuevos.Select(b => b.Id).ToHashSet();
        return [.. juntados.Where(b => !deshechos.Contains(b.Id) && !idsNuevos.Contains(b.Id)), .. nuevos];
    }

    private async Task<ArchivoSync> LocalAsync(IReadOnlyList<Borrado> borrados) => new(
        ArchivoSync.VersionActual,
        [.. await _recordatorios.ObtenerTodosAsync()],
        [.. await _notas.ObtenerTodosAsync()],
        ConfigViajera.Extraer(_cfg.Actual),
        [.. borrados]);

    // Aplica lo juntado, salvo lo que el usuario cambió mientras tanto (eso queda y va en la próxima ronda).
    private async Task AplicarLocalAsync(ArchivoSync antes, ArchivoSync resultado)
    {
        _aplicando = true;
        try
        {
            var recordatorios = Combinar(antes.Recordatorios, resultado.Recordatorios, await _recordatorios.ObtenerTodosAsync(), r => r.Id, r => r.ModificadoEn);
            var notas = Combinar(antes.Notas, resultado.Notas, await _notas.ObtenerTodosAsync(), n => n.Id, n => n.ModificadoEn);
            await _recordatorios.ReemplazarTodosAsync(recordatorios);
            await _notas.ReemplazarTodosAsync(notas);

            var eventos = CombinadorSync.EventosGoogleDeBorrados(antes, resultado);
            if (_cfg.Actual.ModificadoEn != antes.Configuracion.ModificadoEn) _pedido = true;
            await _cfg.ReemplazarDesdeSyncAsync(c =>
            {
                var aplicada = c.ModificadoEn == antes.Configuracion.ModificadoEn ? ConfigViajera.Aplicar(c, resultado.Configuracion) : c;
                return eventos.Count == 0 ? aplicada : aplicada with { EventosGoogleABorrar = [.. aplicada.EventosGoogleABorrar, .. eventos] };
            });
            _marcaCfg = _cfg.Actual.ModificadoEn;

            _svcR.AvisarCambio();
            _svcN.AvisarCambio();
        }
        finally
        {
            _aplicando = false;
        }
    }

    private List<T> Combinar<T>(IEnumerable<T> antes, IEnumerable<T> resultado, IEnumerable<T> ahora, Func<T, Guid> id, Func<T, DateTime> marca)
    {
        var previos = antes.ToDictionary(id);
        var juntados = resultado.ToDictionary(id);
        var final = new List<T>();
        var actuales = ahora.ToList();
        foreach (var actual in actuales)
        {
            var i = id(actual);
            if (!previos.TryGetValue(i, out var previo) || marca(previo) != marca(actual))
            {
                // Nuevo o cambiado durante la ronda: gana lo del usuario.
                final.Add(actual);
                _pedido = true;
            }
            else if (juntados.TryGetValue(i, out var j)) final.Add(j);
        }
        var yaEstan = actuales.Select(id).ToHashSet();
        // Lo que llegó de Drive (y no se borró acá durante la ronda).
        final.AddRange(juntados.Values.Where(j => !yaEstan.Contains(id(j)) && !previos.ContainsKey(id(j))));
        return final;
    }

    private async Task BajarTodoAsync(ArchivoSync? remoto)
    {
        await ReemplazarLocalAsync(remoto);
        await _borrados.ActualizarAsync(x => x with { Borrados = remoto?.Borrados ?? [] });
    }

    private async Task ReemplazarLocalAsync(ArchivoSync? remoto)
    {
        _aplicando = true;
        try
        {
            await _recordatorios.ReemplazarTodosAsync(remoto?.Recordatorios ?? []);
            await _notas.ReemplazarTodosAsync(remoto?.Notas ?? []);
            await _cfg.ReemplazarDesdeSyncAsync(c => ConfigViajera.Aplicar(c, remoto?.Configuracion ?? new Configuracion()));
            _marcaCfg = _cfg.Actual.ModificadoEn;
            _svcR.AvisarCambio();
            _svcN.AvisarCambio();
        }
        finally
        {
            _aplicando = false;
        }
    }

    private void AnotarError(ErrorDrive ex)
    {
        switch (ex.Status)
        {
            case null:
                MensajeError = null;
                CambiarEstado(EstadoDrive.SinConexion);
                break;
            case 401 or 403:
                MensajeError = null;
                CambiarEstado(EstadoDrive.Reconectar);
                break;
            case 412:
                MensajeError = "Otro dispositivo está sincronizando. Se va a reintentar en unos minutos.";
                CambiarEstado(EstadoDrive.Error);
                break;
            default:
                MensajeError = $"Google Drive respondió {ex.Status}. Se va a reintentar en unos minutos.";
                CambiarEstado(EstadoDrive.Error);
                break;
        }
    }

    private void CambiarEstado(EstadoDrive estado)
    {
        Estado = estado;
        Cambio?.Invoke();
    }

    public void Dispose() => _espera?.Dispose();
}
