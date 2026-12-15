using Acordate.Services;
using Bunit;

namespace Acordate.Tests.Services;

public class PantallaTests
{
    [Fact]
    public void PantallaJs_AlCambiarAncho_ActualizaYAvisa()
    {
        using var ctx = new BunitContext();
        var pantalla = new PantallaJs(ctx.JSInterop.JSRuntime);
        var avisos = 0;
        pantalla.Cambio += () => avisos++;

        pantalla.AlCambiarAncho(true);
        pantalla.AlCambiarAncho(true);

        Assert.True(pantalla.EsCelular);
        Assert.Equal(1, avisos);
    }

    [Fact]
    public async Task PantallaJs_AlIniciar_TomaElAnchoActual()
    {
        using var ctx = new BunitContext();
        var modulo = ctx.JSInterop.SetupModule("./js/acordate-util.js");
        modulo.Setup<bool>("observarAncho", _ => true).SetResult(true);
        var pantalla = new PantallaJs(ctx.JSInterop.JSRuntime);

        await pantalla.InicializarAsync();

        Assert.True(pantalla.EsCelular);
    }

    // Si el JS no carga, la app tiene que arrancar igual (como compu) en vez de quedarse en «Cargando».
    [Fact]
    public async Task PantallaJs_SiFallaElJs_ArrancaComoCompu()
    {
        using var ctx = new BunitContext();
        var modulo = ctx.JSInterop.SetupModule("./js/acordate-util.js");
        modulo.Setup<bool>("observarAncho", _ => true).SetException(new Microsoft.JSInterop.JSException("no cargó"));
        var pantalla = new PantallaJs(ctx.JSInterop.JSRuntime);

        await pantalla.InicializarAsync();

        Assert.False(pantalla.EsCelular);
    }
}
