using Acordate.Services.Sync;
using Acordate.Tests.Fakes;

namespace Acordate.Tests.Services;

/// <summary>El Drive simulado cumple lo que pide <see cref="IClienteDrive"/> (sincronización con Drive, tarea 3).</summary>
public class ClienteDriveFalsoTests
{
    private readonly ClienteDriveFalso _drive = new();

    [Fact]
    public async Task Bajar_SinArchivo_DevuelveNulos()
    {
        Assert.Equal((null, null, null), await _drive.BajarAsync());
    }

    [Fact]
    public async Task Subir_SinId_LoCrea_YBajarLoDevuelve()
    {
        var version = await _drive.SubirAsync(null, "{\"a\":1}", null);

        var (id, json, v) = await _drive.BajarAsync();
        Assert.NotNull(id);
        Assert.Equal("{\"a\":1}", json);
        Assert.Equal(version, v);
    }

    [Fact]
    public async Task Subir_ConVersionVieja_Lanza412()
    {
        var v1 = await _drive.SubirAsync(null, "uno", null);
        var (id, _, _) = await _drive.BajarAsync();
        _drive.CambiarVersionPorOtroDispositivo();

        var e = await Assert.ThrowsAsync<ErrorDrive>(() => _drive.SubirAsync(id, "dos", v1));
        Assert.Equal(412, e.Status);
    }

    [Fact]
    public async Task Subir_ActualizaLaVersion()
    {
        var v1 = await _drive.SubirAsync(null, "uno", null);
        var (id, _, _) = await _drive.BajarAsync();

        var v2 = await _drive.SubirAsync(id, "dos", v1);

        Assert.NotEqual(v1, v2);
        Assert.Equal(("dos", v2), ((await _drive.BajarAsync()).Json, (await _drive.BajarAsync()).Version));
    }
}
