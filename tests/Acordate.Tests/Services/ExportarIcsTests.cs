using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

/// <summary>Tanda E4, punto 25: exportar el calendario a .ics.</summary>
public class ExportarIcsTests
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private static readonly DateTime AhoraUtc = new(2026, 12, 9, 13, 0, 0, DateTimeKind.Utc);

    private static Recordatorio R(string titulo, DateOnly? fecha, TimeOnly? hora = null, TipoRecordatorio tipo = TipoRecordatorio.Importante)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, Ahora);
        r.Fecha = fecha;
        r.Hora = hora;
        return r;
    }

    private static string[] Lineas(string ics) => ics.Split("\r\n");

    [Fact]
    public void Envoltorio_YFinesDeLinea()
    {
        var ics = ExportarIcs.Generar([], AhoraUtc);

        Assert.StartsWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
        Assert.DoesNotContain("BEGIN:VEVENT", ics);
    }

    [Fact]
    public void TodoElDia_FinExclusivo_YVariosDias()
    {
        var viaje = R("Viaje", new DateOnly(2026, 12, 17));
        viaje.FechaFin = new DateOnly(2026, 12, 20);

        var l = Lineas(ExportarIcs.Generar([viaje], AhoraUtc));

        Assert.Contains("DTSTART;VALUE=DATE:20261217", l);
        Assert.Contains("DTEND;VALUE=DATE:20261221", l);
        Assert.Contains($"UID:{viaje.Id}@acordate", l);
        Assert.Contains("DTSTAMP:20261209T130000Z", l);
    }

    [Fact]
    public void ConHora_HoraLocal_YDuracion()
    {
        var turno = R("Turno", new DateOnly(2026, 12, 17), new TimeOnly(18, 0));
        var otro = R("Clase", new DateOnly(2026, 12, 18), new TimeOnly(9, 0));
        otro.HoraFin = new TimeOnly(11, 0);

        var l = Lineas(ExportarIcs.Generar([turno, otro], AhoraUtc));

        Assert.Contains("DTSTART:20261217T180000", l);
        Assert.Contains("DTEND:20261217T183000", l);
        Assert.Contains("DTEND:20261218T110000", l);
    }

    [Fact]
    public void Rutina_ConRrule_SinFecha_EmpiezaCuandoSeCreo()
    {
        var r = R("Gimnasio", null, new TimeOnly(7, 0), TipoRecordatorio.Rutina);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Thursday]);

        var l = Lineas(ExportarIcs.Generar([r], AhoraUtc));

        Assert.Contains("RRULE:FREQ=WEEKLY;BYDAY=MO,TH", l);
        Assert.Contains("DTSTART:20261210T070000", l);   // el primer jueves desde el 9/12
    }

    [Fact]
    public void SinFecha_ArchivadoYFinalizado_NoVan()
    {
        var sinFecha = R("Algún día", null);
        var archivado = R("Viejo", new DateOnly(2026, 12, 1));
        archivado.Archivado = true;
        var hecho = R("Hecho", new DateOnly(2026, 12, 2));
        hecho.Estado = EstadoTablero.Finalizado;

        Assert.DoesNotContain("BEGIN:VEVENT", ExportarIcs.Generar([sinFecha, archivado, hecho], AhoraUtc));
    }

    [Fact]
    public void Escapa_YPliegaLineasLargas()
    {
        var r = R("Pagar luz, gas; agua", new DateOnly(2026, 12, 17));
        r.Descripcion = "Línea 1\nLínea 2 \\ con barra " + new string('x', 120);

        var ics = ExportarIcs.Generar([r], AhoraUtc);

        Assert.Contains("SUMMARY:Pagar luz\\, gas\\; agua", ics);
        Assert.Contains("DESCRIPTION:Línea 1\\nLínea 2 \\\\ con barra", ics);
        Assert.All(Lineas(ics), l => Assert.True(System.Text.Encoding.UTF8.GetByteCount(l) <= 75, l));
        Assert.Contains("\r\n x", ics);   // las líneas plegadas siguen con un espacio
    }
}
