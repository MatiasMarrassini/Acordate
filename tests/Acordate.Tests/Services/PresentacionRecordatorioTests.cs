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

    // ---- Resúmenes del diálogo con secciones ----

    private static readonly DateOnly HoyResumen = new(2026, 12, 9);

    [Fact]
    public void ResumenCuando_SinFechaNiHora_SinFecha() =>
        Assert.Equal("Sin fecha", PresentacionRecordatorio.ResumenCuando(null, null, HoyResumen));

    [Fact]
    public void ResumenCuando_ConFechaYHora() =>
        Assert.Equal("Mañana · 09:00", PresentacionRecordatorio.ResumenCuando(new DateOnly(2026, 12, 10), new TimeOnly(9, 0), HoyResumen));

    [Fact]
    public void ResumenCuando_SoloHora() =>
        Assert.Equal("A las 08:00", PresentacionRecordatorio.ResumenCuando(null, new TimeOnly(8, 0), HoyResumen));

    [Fact]
    public void TextoRepeticion_Casos()
    {
        Assert.Equal("No se repite", PresentacionRecordatorio.TextoRepeticion(null));
        Assert.Equal("Todos los días", PresentacionRecordatorio.TextoRepeticion(new Repeticion(FrecuenciaRepeticion.Diaria)));
        Assert.Equal("Los lunes, jueves", PresentacionRecordatorio.TextoRepeticion(new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Thursday])));
        Assert.Equal("Todos los meses, el 5", PresentacionRecordatorio.TextoRepeticion(new Repeticion(FrecuenciaRepeticion.Mensual, null, 5)));
    }

    [Fact]
    public void ResumenAvisos_Casos()
    {
        Assert.Equal("Sin aviso", PresentacionRecordatorio.ResumenAvisos(false, AvisoAnticipado.EnElMomento, false));
        Assert.Equal("1 hora antes · Google", PresentacionRecordatorio.ResumenAvisos(true, AvisoAnticipado.Hora1, true));
        Assert.Equal("Sin aviso · Google", PresentacionRecordatorio.ResumenAvisos(false, AvisoAnticipado.Hora1, true));
    }

    [Fact]
    public void TextoFecha_ConFin() =>
        Assert.Equal("Hoy · 18:00 – 20:00", PresentacionRecordatorio.TextoFecha(Hoy, new TimeOnly(18, 0), Hoy, new TimeOnly(20, 0)));

    [Fact]
    public void TextoFecha_FinSinHora_SeIgnora() =>
        Assert.Equal("Hoy", PresentacionRecordatorio.TextoFecha(Hoy, null, Hoy, new TimeOnly(20, 0)));

    [Fact]
    public void ResumenCuando_SinFechaConFin() =>
        Assert.Equal("De 18:00 a 20:00", PresentacionRecordatorio.ResumenCuando(null, new TimeOnly(18, 0), Hoy, new TimeOnly(20, 0)));

    [Fact]
    public void TextoHoras_ConSeparador() =>
        Assert.Equal("18:00–20:00", PresentacionRecordatorio.TextoHoras(new TimeOnly(18, 0), new TimeOnly(20, 0), "–"));

    [Fact]
    public void ResumenChecklist_SinItems_EsNull() =>
        Assert.Null(PresentacionRecordatorio.ResumenChecklist([]));

    [Fact]
    public void ResumenChecklist_CuentaLosHechos() =>
        Assert.Equal("1/3", PresentacionRecordatorio.ResumenChecklist(
            [new ItemChecklist { Hecho = true }, new ItemChecklist(), new ItemChecklist()]));

    // ---- Tanda E1, punto 8 ----

    [Fact]
    public void TextoRepeticion_MensualSinDia_UsaElDiaDeLaFecha() =>
        Assert.Equal("Todos los meses, el 15", PresentacionRecordatorio.TextoRepeticion(new Repeticion(FrecuenciaRepeticion.Mensual), new DateOnly(2026, 12, 15)));

    [Fact]
    public void ResumenCuando_RutinaSinHora_DiceSinHora() =>
        Assert.Equal("Sin hora", PresentacionRecordatorio.ResumenCuando(null, null, Hoy, rutina: true));

    [Theory]
    [InlineData(TipoRecordatorio.General, null, true, false)]
    [InlineData(TipoRecordatorio.General, "2026-12-10", true, true)]
    [InlineData(TipoRecordatorio.Rutina, null, true, true)]
    [InlineData(TipoRecordatorio.Importante, "2026-12-10", false, false)]
    public void SeMandaAGoogle(TipoRecordatorio tipo, string? fecha, bool enviar, bool esperado)
    {
        var r = RecordatorioFactory.Crear(tipo, "X", new DateTime(2026, 12, 9));
        r.Fecha = fecha is null ? null : DateOnly.Parse(fecha);
        r.EnviarAGoogle = enviar;
        Assert.Equal(esperado, PresentacionRecordatorio.SeMandaAGoogle(r));
    }

    // ---- Tanda E2, punto 10: formato de 12 horas ----

    [Theory]
    [InlineData("09:30", true, "9:30 a. m.")]
    [InlineData("00:30", true, "12:30 a. m.")]
    [InlineData("12:00", true, "12:00 p. m.")]
    [InlineData("18:05", true, "6:05 p. m.")]
    [InlineData("18:05", false, "18:05")]
    [InlineData("09:30", false, "09:30")]
    public void Hora_En12Y24(string hora, bool doce, string texto) =>
        Assert.Equal(texto, PresentacionRecordatorio.Hora(TimeOnly.Parse(hora), doce));

    [Fact]
    public void TextosConHora_En12()
    {
        var hoy = new DateOnly(2026, 12, 9);
        Assert.Equal("Hoy · 6:00 p. m.", PresentacionRecordatorio.TextoFecha(hoy, new TimeOnly(18, 0), hoy, doce: true));
        Assert.Equal("6:00 p. m. – 8:00 p. m.", PresentacionRecordatorio.TextoHoras(new TimeOnly(18, 0), new TimeOnly(20, 0), doce: true));
        Assert.Equal("A las 9:00 a. m.", PresentacionRecordatorio.ResumenCuando(null, new TimeOnly(9, 0), hoy, rutina: true, doce: true));
    }
}
