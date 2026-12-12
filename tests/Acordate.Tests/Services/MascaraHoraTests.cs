using Acordate.Services;

namespace Acordate.Tests.Services;

public class MascaraHoraTests
{
    [Theory]
    [InlineData("2359", 23, 59)]
    [InlineData("930", 9, 30)]
    [InlineData("9", 9, 0)]
    [InlineData("18", 18, 0)]
    [InlineData("7:5", 7, 5)]
    [InlineData("18:30", 18, 30)]
    [InlineData("0", 0, 0)]
    [InlineData(" 1830 ", 18, 30)]
    public void Interpreta(string texto, int h, int m)
    {
        Assert.True(MascaraHora.Interpretar(texto, out var hora));
        Assert.Equal(new TimeOnly(h, m), hora);
    }

    [Theory]
    [InlineData("2575")]
    [InlineData("24")]
    [InlineData("2400")]
    [InlineData("abc")]
    [InlineData("12:60")]
    [InlineData("12345")]
    [InlineData("1:2:3")]
    public void Rechaza(string texto) => Assert.False(MascaraHora.Interpretar(texto, out _));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Vacio_EsSinHora(string? texto)
    {
        Assert.True(MascaraHora.Interpretar(texto, out var hora));
        Assert.Null(hora);
    }
}
