using Acordate.Services;

namespace Acordate.Tests.Services;

/// <summary>Publicar, tarea 2: la ruta que manda el 404.html tiene que quedarse dentro de la app.</summary>
public class RutaInicialTests
{
    [Theory]
    [InlineData("notas", "notas")]
    [InlineData("calendario?vista=semana&dia=2026-12-18", "calendario?vista=semana&dia=2026-12-18")]
    [InlineData("/notas", "notas")]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("//evil.com", null)]
    [InlineData("https://evil.com", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("\\\\evil.com", null)]
    [InlineData("/\\evil.com", null)]
    [InlineData("\t//evil.com", null)]
    [InlineData(" //evil.com", null)]
    [InlineData("\n//evil.com", null)]
    [InlineData("../../Otro/", null)]
    [InlineData("notas/../../Otro", null)]
    public void Limpiar(string? ruta, string? esperada) => Assert.Equal(esperada, RutaInicial.Limpiar(ruta));
}
