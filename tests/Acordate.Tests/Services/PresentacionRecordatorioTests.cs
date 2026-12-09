using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class PresentacionRecordatorioTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 9);

    [Theory]
    [InlineData(null, EstadoFecha.SinFecha)]
    [InlineData("2026-12-10", EstadoFecha.Futura)]
    [InlineData("2026-12-09", EstadoFecha.HoyOVencida)]
    [InlineData("2026-11-30", EstadoFecha.HoyOVencida)]
    public void EstadoDe(string? fecha, EstadoFecha esperado)
    {
        DateOnly? f = fecha is null ? null : DateOnly.Parse(fecha);
        Assert.Equal(esperado, PresentacionRecordatorio.EstadoDe(f, Hoy));
    }

    [Theory]
    [InlineData("2026-12-09", null, "Hoy")]
    [InlineData("2026-12-10", "10:30", "Mañana · 10:30")]
    [InlineData("2026-12-08", null, "Ayer")]
    [InlineData("2026-12-12", null, "12 dic")]
    [InlineData("2027-01-03", null, "3 ene 2027")]
    public void TextoFecha(string fecha, string? hora, string esperado)
    {
        TimeOnly? h = hora is null ? null : TimeOnly.Parse(hora);
        Assert.Equal(esperado, PresentacionRecordatorio.TextoFecha(DateOnly.Parse(fecha), h, Hoy));
    }

    [Fact]
    public void TextoFecha_SinFecha_Vacio() =>
        Assert.Equal("", PresentacionRecordatorio.TextoFecha(null, new TimeOnly(10, 0), Hoy));

    [Fact]
    public void VariableColor_Urgente() =>
        Assert.Equal("var(--ac-imp-urgente)", PresentacionRecordatorio.VariableColor(Importancia.Urgente));
}
