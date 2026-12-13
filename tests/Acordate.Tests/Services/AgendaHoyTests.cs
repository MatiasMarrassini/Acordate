using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

/// <summary>Tanda E3, punto 21: lo que muestra la pestaña «Hoy».</summary>
public class AgendaHoyTests
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private static readonly DateOnly Hoy = new(2026, 12, 9);

    private static Recordatorio R(string titulo, int? dia, int? hora = null, TipoRecordatorio tipo = TipoRecordatorio.Importante)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, Ahora);
        r.Fecha = dia is { } d ? new DateOnly(2026, 12, d) : null;
        r.Hora = hora is { } h ? new TimeOnly(h, 0) : null;
        return r;
    }

    [Fact]
    public void SeparaAtrasadosConHoraTodoElDiaYRutinas()
    {
        var rutina = R("Regar", 9, 8, TipoRecordatorio.Rutina);
        rutina.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        var finalizado = R("Hecho", 8);
        finalizado.Estado = EstadoTablero.Finalizado;
        var viaje = R("Viaje", 7);
        viaje.FechaFin = new DateOnly(2026, 12, 10);

        var a = AgendaHoy.Armar([R("Banco", 8), R("Dentista", 9, 18), R("Médico", 9, 9), R("Cumple", 9), R("Mañana", 10), rutina, finalizado, viaje], Hoy);

        Assert.Equal(["Banco"], a.Atrasados.Select(r => r.Titulo));
        Assert.Equal(["Médico", "Dentista"], a.ConHora.Select(r => r.Titulo));
        Assert.Equal(["Cumple", "Viaje"], a.TodoElDia.Select(r => r.Titulo).Order());
        Assert.Equal(["Regar"], a.Rutinas.Select(r => r.Titulo));
    }

    [Fact]
    public void RutinaConFechaHoy_NoApareceDosVeces()
    {
        var rutina = R("Gimnasio", 9, 7, TipoRecordatorio.Rutina);
        rutina.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);

        var a = AgendaHoy.Armar([rutina], Hoy);

        Assert.Empty(a.ConHora);
        Assert.Single(a.Rutinas);
    }

    [Fact]
    public void RepetidaAtrasada_NoApareceDosVeces()
    {
        var pastilla = R("Pastilla", 8, 9, TipoRecordatorio.General);
        pastilla.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);

        var a = AgendaHoy.Armar([pastilla], Hoy);

        Assert.Single(a.Atrasados);
        Assert.Empty(a.ConHora);
    }
}
