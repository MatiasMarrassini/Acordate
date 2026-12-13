using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

/// <summary>Tanda E1, puntos 2, 12 y 13: rutina sin hora, frases que se entendían mal y rangos.</summary>
public class InterpreteRapidoE1Tests
{
    private static readonly DateOnly Hoy = new(2026, 12, 9); // miércoles
    private static readonly TimeOnly Ahora = new(10, 0);

    private static CargaRapida I(string texto) => InterpreteRapido.Interpretar(texto, Hoy, Ahora);

    [Fact]
    public void RutinaSinHora_TomaLas9()
    {
        var c = I("todos los lunes gimnasio");
        Assert.Equal(TipoRecordatorio.Rutina, c.Tipo);
        Assert.Equal(new TimeOnly(9, 0), c.Hora);
        Assert.Equal("Gimnasio", c.Titulo);
    }

    [Theory]
    [InlineData("el lunes a la mañana dentista", "Dentista", "2026-12-14", "09:00")]
    [InlineData("mañana a la tarde café", "Café", "2026-12-10", "16:00")]
    [InlineData("hoy a la noche cine", "Cine", "2026-12-09", "20:00")]
    [InlineData("a las 12 de la noche llamar", "Llamar", "2026-12-10", "00:00")]
    [InlineData("cena 8 pm", "Cena", "2026-12-09", "20:00")]
    [InlineData("cena 8pm", "Cena", "2026-12-09", "20:00")]
    [InlineData("cena 8 p. m.", "Cena", "2026-12-09", "20:00")]
    [InlineData("mañana gym 9 am", "Gym", "2026-12-10", "09:00")]
    [InlineData("mañana 12 am tomar remedio", "Tomar remedio", "2026-12-10", "00:00")]
    [InlineData("mañana 8:30 pm cena", "Cena", "2026-12-10", "20:30")]
    public void FrasesQueSeEntendianMal(string texto, string titulo, string fecha, string hora)
    {
        var c = I(texto);
        Assert.Equal(titulo, c.Titulo);
        Assert.Equal(DateOnly.Parse(fecha), c.Fecha);
        Assert.Equal(TimeOnly.Parse(hora), c.Hora);
    }

    [Theory]
    [InlineData("invitar a las 2 primas", "Invitar a las 2 primas", null)]
    [InlineData("hoy 2 pastillas", "2 pastillas", "2026-12-09")]
    [InlineData("comprar a las 3 chicas un regalo", "Comprar a las 3 chicas un regalo", null)]
    public void CantidadNoEsHora(string texto, string titulo, string? fecha)
    {
        var c = I(texto);
        Assert.Null(c.Hora);
        Assert.Equal(titulo, c.Titulo);
        Assert.Equal(fecha is null ? (DateOnly?)null : DateOnly.Parse(fecha), c.Fecha);
    }

    [Theory]
    [InlineData("29 de febrero cumple", "29 de febrero cumple")]
    [InlineData("31/02 algo", "31/02 algo")]
    [InlineData("el 31 de febrero algo", "El 31 de febrero algo")]
    public void FechaInexistente_QuedaEnElTitulo(string texto, string titulo)
    {
        var c = I(texto);
        Assert.Null(c.Fecha);
        Assert.Equal(titulo, c.Titulo);
    }

    [Theory]
    [InlineData("La Plata viaje", "La Plata viaje")]
    [InlineData("A la pasada comprar pan", "A la pasada comprar pan")]
    [InlineData("Mañana: llamar", "Llamar")]
    [InlineData("llamar - mañana", "Llamar")]
    public void Titulo_NoPierdePalabrasNiQuedaConSignos(string texto, string titulo) =>
        Assert.Equal(titulo, I(texto).Titulo);

    [Theory]
    [InlineData("mañana de 18 a 20 reunión", "Reunión", "18:00", "20:00")]
    [InlineData("mañana reunión 18 a 20hs", "Reunión", "18:00", "20:00")]
    [InlineData("mañana de 9:30 a 11 clase", "Clase", "09:30", "11:00")]
    [InlineData("el viernes de 10 a 12 taller", "Taller", "10:00", "12:00")]
    public void Rangos(string texto, string titulo, string desde, string hasta)
    {
        var c = I(texto);
        Assert.Equal(titulo, c.Titulo);
        Assert.Equal(TimeOnly.Parse(desde), c.Hora);
        Assert.Equal(TimeOnly.Parse(hasta), c.HoraFin);
    }

    [Fact]
    public void RangoAlReves_NoEsRango()
    {
        var c = I("mañana de 20 a 18 algo");
        Assert.Null(c.HoraFin);
    }
}
