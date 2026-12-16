using Acordate.Models;
using Acordate.Services.Google;
using Acordate.Services.Sync;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class SesionGoogleTests
{
    private const string Drive = ClienteDrive.Permiso;
    private const string LecturaCalendar = "https://www.googleapis.com/auth/calendar.readonly";
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 14, 13, 0, 0, TimeSpan.Zero));
    private readonly PuertaGisFalsa _gis = new();
    private readonly AlmacenSyncEnMemoria _almacen = new();
    private readonly SesionGoogle _sesion;

    public SesionGoogleTests()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Google:ClientId"] = "id.apps.googleusercontent.com" }).Build();
        _sesion = new SesionGoogle(_gis, config, new RegistroBorrados(_almacen, _tiempo), _almacen, _tiempo);
    }

    [Fact]
    public async Task EntrarAsync_PideLosTresPermisosConVentana()
    {
        Assert.Equal(ResultadoSesion.Listo, await _sesion.EntrarAsync());

        var pedido = Assert.Single(_gis.Pedidos);
        Assert.Equal(SesionGoogle.Todos, pedido.Permisos);
        Assert.True(pedido.Interactivo);
        Assert.Contains(Drive, SesionGoogle.Todos);
        Assert.Contains(ClienteGoogle.Permisos, SesionGoogle.Todos);
    }

    [Fact]
    public async Task EntrarAsync_SinDrive_DevuelveFalse()
    {
        _gis.Respuesta = new("tok", 3600, null, LecturaCalendar);

        Assert.Equal(ResultadoSesion.SinDrive, await _sesion.EntrarAsync());
        Assert.False(await _sesion.TieneAsync(Drive));
    }

    [Fact]
    public async Task EntrarAsync_GuardaLosPermisosDados()
    {
        _gis.Respuesta = new("tok", 3600, null, $"{Drive} {LecturaCalendar}");

        Assert.Equal(ResultadoSesion.Listo, await _sesion.EntrarAsync());

        Assert.False(await _sesion.TieneAsync(ClienteGoogle.Permisos));
        Assert.True(await _sesion.TieneAsync(Drive));
        Assert.Equal(new[] { Drive, LecturaCalendar }.Order(), (await _almacen.LeerAsync()).PermisosGoogle.Order());
    }

    [Fact]
    public async Task TokenAsync_EnSilencio_PideSoloLosPermisosDados()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });

        Assert.Equal("tok", await _sesion.TokenAsync(Drive, interactivo: false));

        var pedido = Assert.Single(_gis.Pedidos);
        Assert.Equal(Drive, pedido.Permisos);
        Assert.False(pedido.Interactivo);
    }

    [Fact]
    public async Task TokenAsync_PermisoNoDado_EnSilencio_DevuelveNullSinPedir()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });

        Assert.Null(await _sesion.TokenAsync(ClienteGoogle.Permisos, interactivo: false));
        Assert.Empty(_gis.Pedidos);
    }

    [Fact]
    public async Task TokenAsync_PermisoNoDado_ConVentana_PideSoloEsos()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });

        Assert.Equal("tok", await _sesion.TokenAsync(ClienteGoogle.Permisos, interactivo: true));

        var pedido = Assert.Single(_gis.Pedidos);
        Assert.Equal(ClienteGoogle.Permisos, pedido.Permisos);
        Assert.True(pedido.Interactivo);
        Assert.True(await _sesion.TieneAsync(ClienteGoogle.Permisos));
        Assert.Contains(Drive, (await _almacen.LeerAsync()).PermisosGoogle);
    }

    [Fact]
    public async Task TokenAsync_TokenVigente_NoVuelveAPedir()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });

        await _sesion.TokenAsync(Drive, interactivo: false);
        await _sesion.TokenAsync(Drive, interactivo: false);

        Assert.Single(_gis.Pedidos);
    }

    [Fact]
    public async Task TokenAsync_DispositivoAnterior_SinPermisosAnotados_AsumeLosTres()
    {
        // Quien ya había entrado antes de la sesión única: tenía Drive y Calendar dados.
        await _almacen.GuardarAsync(new EstadoSync { Activa = true });

        Assert.Equal("tok", await _sesion.TokenAsync(ClienteGoogle.Permisos, interactivo: false));
        Assert.False(Assert.Single(_gis.Pedidos).Interactivo);
    }

    [Fact]
    public async Task GoogleNoCarga_LanzaErrorSesionGoogle()
    {
        _gis.Respuesta = new(null, 0, "red", null);
        await Assert.ThrowsAsync<ErrorSesionGoogle>(() => _sesion.EntrarAsync());
    }

    [Fact]
    public async Task RevocarAsync_BorraTokenYPermisos()
    {
        await _sesion.EntrarAsync();

        await _sesion.RevocarAsync();

        Assert.Equal(["tok"], _gis.Revocados);
        Assert.Null(_sesion.TokenActual);
        Assert.Empty((await _almacen.LeerAsync()).PermisosGoogle);
        Assert.False(await _sesion.TieneAsync(Drive));
    }

    [Fact]
    public async Task EntrarAsync_Cancelado()
    {
        _gis.Respuesta = null;
        Assert.Equal(ResultadoSesion.Cancelado, await _sesion.EntrarAsync());
    }

    [Fact]
    public async Task TokenAsync_DosALaVez_UnSoloPedido()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });
        var pausa = new TaskCompletionSource();
        _gis.Pausa = pausa;

        var a = _sesion.TokenAsync(Drive, interactivo: false);
        var b = _sesion.TokenAsync(Drive, interactivo: false);
        pausa.SetResult();

        Assert.Equal(["tok", "tok"], await Task.WhenAll(a, b));
        Assert.Single(_gis.Pedidos);
    }

    [Fact]
    public async Task TokenAsync_ConVentana_SugiereLaCuentaDeLaSesion()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com", PermisosGoogle = [Drive] });

        await _sesion.TokenAsync(ClienteGoogle.Permisos, interactivo: true);

        Assert.Equal("yo@example.com", Assert.Single(_gis.Pedidos).Hint);
    }
    [Fact]
    public async Task TokenAsync_EnSilencioFalla_PreparaRenovarEnElProximoClic()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive], Cuenta = "yo@gmail.com" });
        _gis.Respuesta = null;   // Google necesita un clic: el navegador bloqueó la ventanita

        Assert.Null(await _sesion.TokenAsync(Drive, interactivo: false));

        Assert.Equal(("id.apps.googleusercontent.com", Drive, "yo@gmail.com"), _gis.RenovacionPreparada);
    }

    [Fact]
    public async Task AlTocar_ConToken_LoUsaYAvisa()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });
        _gis.Respuesta = null;
        await _sesion.TokenAsync(Drive, interactivo: false);
        var avisos = 0;
        _sesion.Renovada += () => avisos++;

        _gis.Tocar(new RespuestaGis("nuevo", 3600, null, Drive));

        await WaitAsync(() => avisos == 1);
        Assert.Equal("nuevo", _sesion.TokenActual);
        _gis.Respuesta = null;
        Assert.Equal("nuevo", await _sesion.TokenAsync(Drive, interactivo: false));
    }

    [Fact]
    public async Task TokenAsync_EnSilencioFunciona_NoPreparaNada()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });

        await _sesion.TokenAsync(Drive, interactivo: false);

        Assert.Null(_gis.RenovacionPreparada);
    }

    [Fact]
    public async Task TokenAsync_PorVencer_PreparaRenovarAntesDeQueVenza()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });
        await _sesion.TokenAsync(Drive, interactivo: false);
        Assert.Null(_gis.RenovacionPreparada);

        _tiempo.Advance(TimeSpan.FromMinutes(52));   // quedan 8 minutos
        Assert.Equal("tok", await _sesion.TokenAsync(Drive, interactivo: false));

        Assert.NotNull(_gis.RenovacionPreparada);
        Assert.Single(_gis.Pedidos);   // todavía sirve: no se pidió otro
    }

    [Fact]
    public async Task Salir_CancelaLaRenovacionYNoVuelveAEntrar()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, PermisosGoogle = [Drive] });
        await _sesion.TokenAsync(Drive, interactivo: false);
        _tiempo.Advance(TimeSpan.FromMinutes(52));
        await _sesion.TokenAsync(Drive, interactivo: false);   // queda preparada
        var avisos = 0;
        _sesion.Renovada += () => avisos++;

        await _sesion.RevocarAsync();
        Assert.Null(_gis.RenovacionPreparada);
        // Si Google contesta igual (el clic fue en «Salir»), se ignora.
        _gis.Tocar(new RespuestaGis("nuevo", 3600, null, Drive));
        await Task.Delay(100);

        Assert.Null(_sesion.TokenActual);
        Assert.Equal(0, avisos);
        Assert.Empty((await _almacen.LeerAsync()).PermisosGoogle);
    }

    private static async Task WaitAsync(Func<bool> condicion)
    {
        for (var i = 0; i < 100 && !condicion(); i++) await Task.Delay(10);
        Assert.True(condicion());
    }

    // ---- Celular: la ventana de Google se abre en el toque mismo (Safari bloquea la que se abre después de esperar) ----

    [Fact]
    public async Task PrepararVentana_DejaListosClientIdTodosLosPermisosYLaCuenta()
    {
        await _almacen.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com" });

        await _sesion.PrepararVentanaAsync();

        Assert.Equal(("id.apps.googleusercontent.com", SesionGoogle.Todos, (string?)"yo@example.com"), _gis.VentanaPreparada);
    }

    [Fact]
    public async Task PrepararVentana_SinClientId_NoPreparaNada()
    {
        var sinId = new SesionGoogle(_gis, new ConfigurationBuilder().Build(), new RegistroBorrados(_almacen, _tiempo), _almacen, _tiempo);

        await sinId.PrepararVentanaAsync();

        Assert.Null(_gis.VentanaPreparada);
    }
}
