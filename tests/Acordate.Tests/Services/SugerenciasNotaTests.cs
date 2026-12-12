using Acordate.Services;

namespace Acordate.Tests.Services;

public class SugerenciasNotaTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 9); // miércoles

    [Fact]
    public void Sugerencias_SoloLineasConDia()
    {
        var texto = "Semana\nviernes 18 turno médico\na las 9 llamar\n\n20/12 pagar la luz\n" + new string('x', 200) + " mañana";

        var s = SugerenciasNota.Buscar(texto, Hoy, new TimeOnly(10, 0));

        Assert.Equal([1, 4], s.Select(x => x.Linea));
        Assert.Equal("Turno médico", s[0].Carga.Titulo);
        Assert.Equal(new DateOnly(2026, 12, 11), s[0].Carga.Fecha);
        Assert.Equal(new TimeOnly(18, 0), s[0].Carga.Hora);
        Assert.Equal("20/12 pagar la luz", s[1].TextoLinea);
    }

    [Fact]
    public void Sugerencias_TextoVacio_Ninguna() =>
        Assert.Empty(SugerenciasNota.Buscar("", Hoy, new TimeOnly(10, 0)));
}
