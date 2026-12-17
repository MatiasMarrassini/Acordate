using Acordate.Services;

namespace Acordate.Tests.Services;

public class VersionAppTextoTests
{
    [Fact]
    public void ConFechaYCommit_MuestraAmbos() =>
        Assert.Equal("Versión del 17/12/2026 · 84c110b",
            VersionApp.Formatear("1.0.0+84c110b5f1e2d3c4", "2026-12-17"));

    [Fact]
    public void SinCommit_MuestraSoloLaFecha() =>
        Assert.Equal("Versión del 17/12/2026", VersionApp.Formatear("1.0.0", "2026-12-17"));

    [Fact]
    public void SinFecha_MuestraElNumero() =>
        Assert.Equal("Versión 1.0.0 · 84c110b", VersionApp.Formatear("1.0.0+84c110b5f1e2", null));
}
