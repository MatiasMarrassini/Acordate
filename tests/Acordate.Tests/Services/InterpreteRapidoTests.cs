using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class InterpreteRapidoTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 9); // miércoles

    [Theory]
    [InlineData("mañana 9 pagar la tarjeta", "Pagar la tarjeta", "2026-12-10", "09:00")]
    [InlineData("hoy a las 21 sacar la basura", "Sacar la basura", "2026-12-09", "21:00")]
    [InlineData("pasado mañana llamar al banco", "Llamar al banco", "2026-12-11", null)]
    [InlineData("viernes 18hs turno médico", "Turno médico", "2026-12-11", "18:00")]
    [InlineData("el próximo lunes 9:30 dentista", "Dentista", "2026-12-14", "09:30")]
    [InlineData("en 3 días renovar el DNI", "Renovar el DNI", "2026-12-12", null)]
    [InlineData("en 2 semanas vacuna", "Vacuna", "2026-12-23", null)]
    [InlineData("el 15 pagar expensas", "Pagar expensas", "2026-12-15", null)]
    [InlineData("el 5 pagar expensas", "Pagar expensas", "2027-01-05", null)]
    [InlineData("20/12 cumple de Juan", "Cumple de Juan", "2026-12-20", null)]
    [InlineData("3/1/2027 a la 1 viaje", "Viaje", "2027-01-03", "01:00")]
    [InlineData("15 de enero renovar seguro", "Renovar seguro", "2027-01-15", null)]
    [InlineData("mañana 8 de la noche cena", "Cena", "2026-12-10", "20:00")]
    [InlineData("mañana al mediodía almuerzo", "Almuerzo", "2026-12-10", "12:00")]
    [InlineData("Mañana 9.30 Reunión", "Reunión", "2026-12-10", "09:30")]
    public void Interpretar_FechaYHora(string texto, string titulo, string? fecha, string? hora)
    {
        var c = InterpreteRapido.Interpretar(texto, Hoy);
        Assert.Equal(titulo, c.Titulo);
        Assert.Equal(fecha is null ? (DateOnly?)null : DateOnly.Parse(fecha), c.Fecha);
        Assert.Equal(hora is null ? (TimeOnly?)null : TimeOnly.Parse(hora), c.Hora);
    }

    [Fact]
    public void Interpretar_SinNadaReconocible_EsGeneralConTodoElTexto()
    {
        var c = InterpreteRapido.Interpretar("comprar yerba", Hoy);
        Assert.Equal(new CargaRapida("Comprar yerba", TipoRecordatorio.General, null, null, null, null), c);
    }

    [Fact]
    public void Interpretar_ConFecha_EsImportante() =>
        Assert.Equal(TipoRecordatorio.Importante, InterpreteRapido.Interpretar("mañana pagar luz", Hoy).Tipo);

    [Fact]
    public void Interpretar_Urgente_EsImportanteUrgente()
    {
        var c = InterpreteRapido.Interpretar("urgente llamar a mamá", Hoy);
        Assert.Equal((TipoRecordatorio.Importante, (Importancia?)Importancia.Urgente, "Llamar a mamá", (DateOnly?)null),
            (c.Tipo, c.Importancia, c.Titulo, c.Fecha));
    }

    [Fact]
    public void Interpretar_ImportanteSinFecha_EsAlta()
    {
        var c = InterpreteRapido.Interpretar("importante revisar contrato", Hoy);
        Assert.Equal((TipoRecordatorio.Importante, (Importancia?)Importancia.Alta, "Revisar contrato"), (c.Tipo, c.Importancia, c.Titulo));
    }

    [Fact]
    public void Interpretar_TodosLosDias_EsRutinaDiaria()
    {
        var c = InterpreteRapido.Interpretar("todos los días 8 sacar al perro", Hoy);
        Assert.Equal(TipoRecordatorio.Rutina, c.Tipo);
        Assert.Equal(FrecuenciaRepeticion.Diaria, c.Repeticion!.Frecuencia);
        Assert.Equal(new TimeOnly(8, 0), c.Hora);
        Assert.Null(c.Fecha);
        Assert.Equal("Sacar al perro", c.Titulo);
    }

    [Fact]
    public void Interpretar_LosLunesYJueves_EsRutinaSemanal()
    {
        var c = InterpreteRapido.Interpretar("los lunes y jueves 19 gimnasio", Hoy);
        Assert.Equal(TipoRecordatorio.Rutina, c.Tipo);
        Assert.Equal(FrecuenciaRepeticion.Semanal, c.Repeticion!.Frecuencia);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Thursday], c.Repeticion.Dias!);
        Assert.Equal(new TimeOnly(19, 0), c.Hora);
        Assert.Equal("Gimnasio", c.Titulo);
    }

    [Fact]
    public void Interpretar_TodosLosLunesMiercolesYViernes_EsSemanalConTresDias()
    {
        var c = InterpreteRapido.Interpretar("todos los lunes, miércoles y viernes correr", Hoy);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], c.Repeticion!.Dias!);
        Assert.Equal("Correr", c.Titulo);
    }

    [Fact]
    public void Interpretar_CadaMesEl5_EsRutinaMensual()
    {
        var c = InterpreteRapido.Interpretar("cada mes el 5 pagar alquiler", Hoy);
        Assert.Equal(TipoRecordatorio.Rutina, c.Tipo);
        Assert.Equal(new Repeticion(FrecuenciaRepeticion.Mensual, null, 5), c.Repeticion);
        Assert.Null(c.Fecha);
        Assert.Equal("Pagar alquiler", c.Titulo);
    }

    [Fact]
    public void Interpretar_ALaManana_NoEsUnaFecha()
    {
        var c = InterpreteRapido.Interpretar("llamar a la mañana", Hoy);
        Assert.Null(c.Fecha);
        Assert.Equal("Llamar a la mañana", c.Titulo);
    }

    [Fact]
    public void Interpretar_NumeroSuelto_QuedaEnElTitulo()
    {
        var c = InterpreteRapido.Interpretar("pagar 2 facturas", Hoy);
        Assert.Null(c.Hora);
        Assert.Equal("Pagar 2 facturas", c.Titulo);
    }

    [Fact]
    public void Interpretar_DiaDeLaSemanaDeHoy_EsLaProxima() =>
        Assert.Equal(new DateOnly(2026, 12, 16), InterpreteRapido.Interpretar("miércoles pagar", Hoy).Fecha);

    [Fact]
    public void Interpretar_DiaDelMesQueNoExiste_PasaAlProximoQueLoTiene() =>
        Assert.Equal(new DateOnly(2027, 3, 31), InterpreteRapido.Interpretar("el 31 pagar", new DateOnly(2027, 2, 10)).Fecha);

    [Fact]
    public void Interpretar_FechaPasadaDelAño_EsElAñoQueViene() =>
        Assert.Equal(new DateOnly(2027, 3, 3), InterpreteRapido.Interpretar("3 de marzo dentista", Hoy).Fecha);

    [Fact]
    public void Interpretar_SinTildesNiMayusculas()
    {
        var c = InterpreteRapido.Interpretar("MANANA a las 9 Banco", Hoy);
        Assert.Equal((new DateOnly(2026, 12, 10), new TimeOnly(9, 0), "Banco"), (c.Fecha!.Value, c.Hora!.Value, c.Titulo));
    }

    [Fact]
    public void Interpretar_SoloFecha_TituloVacio() =>
        Assert.Equal("", InterpreteRapido.Interpretar("mañana 9", Hoy).Titulo);

    // ---- Correcciones de la revisión final ----

    [Theory]
    [InlineData("regalo 👍", "Regalo 👍")]
    [InlineData("cumple 🎂 de Juan", "Cumple 🎂 de Juan")]
    public void Interpretar_ConEmoji_NoFallaYLoDejaEnElTitulo(string texto, string titulo) =>
        Assert.Equal(titulo, InterpreteRapido.Interpretar(texto, Hoy).Titulo);

    [Fact]
    public void Interpretar_EmojiConFecha_EntiendeLaFecha()
    {
        var c = InterpreteRapido.Interpretar("cumple 🎂 de Juan mañana", Hoy);
        Assert.Equal(("Cumple 🎂 de Juan", (DateOnly?)new DateOnly(2026, 12, 10)), (c.Titulo, c.Fecha));
    }

    [Theory]
    [InlineData("transferir 12.000 a Juan", "Transferir 12.000 a Juan")]
    [InlineData("pagar 1.500 de luz", "Pagar 1.500 de luz")]
    [InlineData("pagar $1.200,50 de gas", "Pagar $1.200,50 de gas")]
    public void Interpretar_MontoConSeparadorDeMiles_NoEsHora(string texto, string titulo)
    {
        var c = InterpreteRapido.Interpretar(texto, Hoy);
        Assert.Equal((titulo, (TimeOnly?)null), (c.Titulo, c.Hora));
    }

    [Fact]
    public void Interpretar_MontoConFecha_SoloEntiendeLaFecha()
    {
        var c = InterpreteRapido.Interpretar("pagar $1.200,50 mañana", Hoy);
        Assert.Equal(("Pagar $1.200,50", (DateOnly?)new DateOnly(2026, 12, 10), (TimeOnly?)null), (c.Titulo, c.Fecha, c.Hora));
    }

    [Fact]
    public void Interpretar_HoraSinDia_EsHoySiTodaviaNoPaso()
    {
        var c = InterpreteRapido.Interpretar("ir al banco a las 15hs", Hoy, new TimeOnly(10, 0));
        Assert.Equal(("Ir al banco", TipoRecordatorio.Importante, (DateOnly?)Hoy, (TimeOnly?)new TimeOnly(15, 0)), (c.Titulo, c.Tipo, c.Fecha, c.Hora));
    }

    [Fact]
    public void Interpretar_HoraSinDia_EsMananaSiYaPaso() =>
        Assert.Equal(new DateOnly(2026, 12, 10), InterpreteRapido.Interpretar("18:30 reunión", Hoy, new TimeOnly(19, 0)).Fecha);

    [Fact]
    public void Interpretar_RutinaConHora_SigueSinFecha() =>
        Assert.Null(InterpreteRapido.Interpretar("todos los días 8 sacar al perro", Hoy, new TimeOnly(10, 0)).Fecha);

    [Theory]
    [InlineData("a las 9 y media banco", "09:30")]
    [InlineData("mañana 9 y cuarto banco", "09:15")]
    [InlineData("mañana 9 y 30 banco", "09:30")]
    [InlineData("mañana 9 menos cuarto banco", "08:45")]
    public void Interpretar_YMediaYCuarto(string texto, string hora)
    {
        var c = InterpreteRapido.Interpretar(texto, Hoy);
        Assert.Equal(("Banco", (TimeOnly?)TimeOnly.Parse(hora)), (c.Titulo, c.Hora));
    }

    [Fact]
    public void Interpretar_ElPorcentaje_NoEsFecha()
    {
        var c = InterpreteRapido.Interpretar("pagar el 10% de la deuda", Hoy);
        Assert.Equal(("Pagar el 10% de la deuda", (DateOnly?)null), (c.Titulo, c.Fecha));
    }

    // ---- Tanda B: ¿se nombró un día? (para sugerir desde las notas) ----

    [Theory]
    [InlineData("mañana pagar", true)]
    [InlineData("viernes 18 turno", true)]
    [InlineData("20/12 luz", true)]
    [InlineData("el 15 cumple de Ana", true)]
    [InlineData("a las 9 llamar", false)]
    [InlineData("comprar pan", false)]
    [InlineData("todos los días regar", false)]
    public void DiaExplicito(string texto, bool esperado) =>
        Assert.Equal(esperado, InterpreteRapido.Interpretar(texto, Hoy, new TimeOnly(10, 0)).DiaExplicito);

    // ---- Tags: «#facultad» ----

    [Theory]
    [InlineData("#facultad examen", "facultad", "Examen")]
    [InlineData("examen #Facu #2do-año", "Facu|2do-año", "Examen")]
    [InlineData("#Casa limpiar #casa", "Casa", "Limpiar")]
    [InlineData("precio #2", "", "Precio #2")]
    [InlineData("curso de C# online", "", "Curso de C# online")]
    [InlineData("a#b", "", "A#b")]
    [InlineData("# suelto", "", "# suelto")]
    public void Etiquetas_SoloPalabrasConNumeral(string texto, string etiquetas, string titulo)
    {
        var c = InterpreteRapido.Interpretar(texto, Hoy);

        Assert.Equal(etiquetas.Length == 0 ? [] : etiquetas.Split('|'), c.Etiquetas);
        Assert.Equal(titulo, c.Titulo);
    }

    [Fact]
    public void Etiquetas_ConFecha()
    {
        var c = InterpreteRapido.Interpretar("#facultad examen el viernes", Hoy);

        Assert.Equal(["facultad"], c.Etiquetas);
        Assert.Equal(("Examen", (DateOnly?)new DateOnly(2026, 12, 11)), (c.Titulo, c.Fecha));
    }
}
