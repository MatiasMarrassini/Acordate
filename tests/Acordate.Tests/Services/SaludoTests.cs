using Acordate.Services;

namespace Acordate.Tests.Services;

public class SaludoTests
{
    [Theory]
    [InlineData(5, 0, "Buen día, Matías")]
    [InlineData(12, 59, "Buen día, Matías")]
    [InlineData(13, 0, "Buenas tardes, Matías")]
    [InlineData(19, 59, "Buenas tardes, Matías")]
    [InlineData(20, 0, "Buenas noches, Matías")]
    [InlineData(4, 59, "Buenas noches, Matías")]
    public void Para_SegunHora(int h, int m, string esperado) =>
        Assert.Equal(esperado, Saludo.Para(new TimeOnly(h, m), "Matías"));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Para_SinNombre_NoDejaComaColgando(string nombre) =>
        Assert.Equal("Buenas tardes", Saludo.Para(new TimeOnly(15, 0), nombre));

    [Fact]
    public void FechaLarga_EnEspanolConDiaCapitalizado() =>
        Assert.Equal("Miércoles 9 de diciembre", Saludo.FechaLarga(new DateOnly(2026, 12, 9)));
}
