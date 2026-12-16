using Acordate.Services;

namespace Acordate.Tests.Services;

public class TextoTamanoTests
{
    [Theory]
    [InlineData(500, "500 bytes")]
    [InlineData(1536, "1,5 KB")]
    [InlineData(48 * 1024, "48 KB")]
    [InlineData(3L * 1024 * 1024, "3 MB")]
    public void TamanoLegible_RedondeaAUnDecimal(long bytes, string esperado) =>
        Assert.Equal(esperado, Texto.TamanoLegible(bytes));
}
