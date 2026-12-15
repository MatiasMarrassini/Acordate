using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class FiltroRecordatoriosTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 9);

    private static Recordatorio R(Importancia imp = Importancia.Media, DateOnly? fecha = null, EstadoTablero estado = EstadoTablero.Pendiente,
        TipoRecordatorio tipo = TipoRecordatorio.General)
    {
        var r = RecordatorioFactory.Crear(tipo, "x", new DateTime(2026, 12, 9, 10, 0, 0));
        r.Importancia = imp;
        r.Fecha = fecha;
        r.Estado = estado;
        return r;
    }

    [Fact]
    public void Ninguno_DejaPasarTodo()
    {
        Assert.True(FiltroRecordatorios.Ninguno.Coincide(R(), Hoy));
        Assert.Equal(0, FiltroRecordatorios.Ninguno.Activos);
    }

    [Fact]
    public void Importancias_SoloLasElegidas()
    {
        var f = FiltroRecordatorios.Ninguno.AlternarImportancia(Importancia.Alta).AlternarImportancia(Importancia.Urgente);

        Assert.True(f.Coincide(R(Importancia.Alta), Hoy));
        Assert.True(f.Coincide(R(Importancia.Urgente), Hoy));
        Assert.False(f.Coincide(R(Importancia.Baja), Hoy));
        Assert.Equal(1, f.Activos);
        Assert.Equal(FiltroRecordatorios.Ninguno.Importancias, f.AlternarImportancia(Importancia.Alta).AlternarImportancia(Importancia.Urgente).Importancias);
    }

    [Fact]
    public void Vencidos_FechaPasadaSinTerminar()
    {
        var f = FiltroRecordatorios.Ninguno with { Fecha = FiltroFecha.Vencidos };

        Assert.True(f.Coincide(R(fecha: Hoy.AddDays(-1)), Hoy));
        Assert.False(f.Coincide(R(fecha: Hoy), Hoy));
        Assert.False(f.Coincide(R(fecha: null), Hoy));
        Assert.False(f.Coincide(R(fecha: Hoy.AddDays(-1), estado: EstadoTablero.Finalizado), Hoy));
        Assert.False(f.Coincide(R(fecha: Hoy.AddDays(-1), tipo: TipoRecordatorio.Rutina), Hoy));
    }

    [Fact]
    public void SinFecha()
    {
        var f = FiltroRecordatorios.Ninguno with { Fecha = FiltroFecha.SinFecha };

        Assert.True(f.Coincide(R(fecha: null), Hoy));
        Assert.False(f.Coincide(R(fecha: Hoy), Hoy));
    }

    [Fact]
    public void Etiquetas_ComoAntes()
    {
        var tag = Guid.NewGuid();
        var f = FiltroRecordatorios.Ninguno with { Tags = new FiltroTags([tag]) };
        var con = R();
        con.Etiquetas = [tag];

        Assert.True(f.Coincide(con, Hoy));
        Assert.False(f.Coincide(R(), Hoy));
        Assert.Equal(1, f.Activos);
    }
}
