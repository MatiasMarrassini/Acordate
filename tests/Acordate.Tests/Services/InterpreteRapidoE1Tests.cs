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

    // ---- Revisión final de E1 ----

    [Theory]
    [InlineData("mañana a las 9 vamos al médico", "Vamos al médico", "2026-12-10", "09:00")]
    [InlineData("hoy a las 20 los chicos al club", "Los chicos al club", "2026-12-09", "20:00")]
    [InlineData("a las 11 nos vemos", "Nos vemos", "2026-12-09", "11:00")]
    [InlineData("mañana 9 los chicos al dentista", "Los chicos al dentista", "2026-12-10", "09:00")]
    [InlineData("mañana a las 7 dos turnos", "Dos turnos", "2026-12-10", "07:00")]
    public void HoraSeguidaDeArticuloOVerbo_SigueSiendoHora(string texto, string titulo, string fecha, string hora)
    {
        var c = I(texto);
        Assert.Equal(titulo, c.Titulo);
        Assert.Equal(DateOnly.Parse(fecha), c.Fecha);
        Assert.Equal(TimeOnly.Parse(hora), c.Hora);
    }

    [Theory]
    [InlineData("estudiar capítulos 3 a 5", "Estudiar capítulos 3 a 5")]
    [InlineData("leer páginas 10 a 20", "Leer páginas 10 a 20")]
    [InlineData("comprar 3 a 4 kg de papa", "Comprar 3 a 4 kg de papa")]
    public void NumerosSueltos_NoSonUnRango(string texto, string titulo)
    {
        var c = I(texto);
        Assert.Equal(titulo, c.Titulo);
        Assert.Null(c.Hora);
        Assert.Null(c.Fecha);
    }

    [Theory]
    [InlineData("hoy 18 a 20 gimnasio", "Gimnasio", "18:00", "20:00")]
    [InlineData("desde 14 a 16 taller", "Taller", "14:00", "16:00")]
    public void RangoDespuesDelDiaOConDesde(string texto, string titulo, string desde, string hasta) =>
        Rangos(texto, titulo, desde, hasta);

    [Theory]
    [InlineData("reunión a las 8 pm", "Reunión", "20:00")]
    [InlineData("mañana a las 8 pm cena", "Cena", "20:00")]
    [InlineData("mañana a las 8 a.m. vuelo", "Vuelo", "08:00")]
    public void ALasConAmPm_NoDejaRestosEnElTitulo(string texto, string titulo, string hora)
    {
        var c = I(texto);
        Assert.Equal(titulo, c.Titulo);
        Assert.Equal(TimeOnly.Parse(hora), c.Hora);
    }
}
