using Acordate.Models;
using Acordate.Services.Ia;
using Acordate.Storage;
using Acordate.Tests.Fakes;

namespace Acordate.Tests.Services;

public class IaServiceTests
{
    private readonly AlmacenIaEnMemoria _almacen = new();
    private readonly ClienteIaFalso _cliente = new();
    private readonly IaService _ia;

    public IaServiceTests() => _ia = new IaService(_almacen, _ => _cliente);

    private static ConexionIa Conexion(string clave = "abc") =>
        new() { Proveedor = ProveedorIa.Gemini, Clave = clave, Modelo = "m" };

    [Fact]
    public async Task Probar_BienGuarda_YQuedaConectada()
    {
        Assert.Null(await _ia.ProbarYGuardarAsync(Conexion()));

        Assert.True(_ia.Conectada);
        var guardada = await _almacen.CargarAsync();
        Assert.True(guardada!.Probada);
    }

    [Fact]
    public async Task Probar_Error_NoGuarda()
    {
        _cliente.Error = new ErrorIa(ErrorIa.ClaveInvalida);

        Assert.Equal(ErrorIa.ClaveInvalida, await _ia.ProbarYGuardarAsync(Conexion()));

        Assert.False(_ia.Conectada);
        Assert.Null(await _almacen.CargarAsync());
    }

    [Fact]
    public async Task Probar_ClaveConEspacios_SeRecorta()
    {
        await _ia.ProbarYGuardarAsync(Conexion("  abc\n"));

        Assert.Equal("abc", (await _almacen.CargarAsync())!.Clave);
    }

    [Fact]
    public async Task Desconectar_BorraClaveYUsos()
    {
        await _ia.ProbarYGuardarAsync(Conexion());

        await _ia.DesconectarAsync();

        Assert.Null(_ia.Actual);
        Assert.False(_ia.UsoMejorarNotas);
        Assert.Null(await _almacen.CargarAsync());
    }

    [Fact]
    public async Task GuardarUsos_ApagaMejorarNotas()
    {
        await _ia.ProbarYGuardarAsync(Conexion());
        Assert.True(_ia.UsoMejorarNotas);

        await _ia.GuardarUsosAsync(mejorarNotas: false);

        Assert.False(_ia.UsoMejorarNotas);
        Assert.False((await _almacen.CargarAsync())!.MejorarNotas);
    }

    [Fact]
    public async Task Completar_SinConexion_Lanza()
    {
        await Assert.ThrowsAsync<ErrorIa>(() => _ia.CompletarAsync("i", "t", CancellationToken.None));
    }

    [Fact]
    public async Task Inicializar_LeeLaConexionGuardada()
    {
        await _almacen.GuardarAsync(Conexion() with { Probada = true });

        await _ia.InicializarAsync();

        Assert.True(_ia.Conectada);
    }

    [Fact]
    public void ModeloSugerido_PorProveedor()
    {
        Assert.Equal("claude-opus-5-5", IaService.ModeloSugerido(ProveedorIa.Claude));
        Assert.Equal("gemini-3.5-flash-lite", IaService.ModeloSugerido(ProveedorIa.Gemini));
        Assert.Equal("gpt-6-luna", IaService.ModeloSugerido(ProveedorIa.OpenAi));
    }

    // Revisión final: una respuesta ilegible no puede llegar como excepción cruda a la pantalla.
    [Fact]
    public async Task Completar_RespuestaIlegible_EsErrorIa()
    {
        await _ia.ProbarYGuardarAsync(Conexion());
        _cliente.Excepcion = new System.Text.Json.JsonException("no es json");

        var e = await Assert.ThrowsAsync<ErrorIa>(() => _ia.CompletarAsync("i", "t", CancellationToken.None));

        Assert.Equal(ErrorIa.Ilegible, e.Message);
    }

    [Fact]
    public async Task Probar_RespuestaIlegible_DevuelveElMensaje()
    {
        _cliente.Excepcion = new KeyNotFoundException();

        Assert.Equal(ErrorIa.Ilegible, await _ia.ProbarYGuardarAsync(Conexion()));
    }

    // Tanda C2: los usos nuevos arrancan apagados y cada uno se prende solo.
    [Fact]
    public async Task UsosNuevos_ArrancanApagados()
    {
        await _ia.ProbarYGuardarAsync(Conexion());

        Assert.False(_ia.UsoCargaRapida);
        Assert.False(_ia.UsoSugerirPasos);
        Assert.False(_ia.UsoFechasNotas);
    }

    [Fact]
    public async Task GuardarUsos_PrendeUno()
    {
        await _ia.ProbarYGuardarAsync(Conexion());

        await _ia.GuardarUsosAsync(c => c with { SugerirPasos = true });

        Assert.True(_ia.UsoSugerirPasos);
        Assert.False(_ia.UsoCargaRapida);
        Assert.True((await _almacen.CargarAsync())!.SugerirPasos);
    }
}
