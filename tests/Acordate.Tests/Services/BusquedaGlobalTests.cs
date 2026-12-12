using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class BusquedaGlobalTests
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);

    private static Recordatorio R(string titulo, TipoRecordatorio tipo = TipoRecordatorio.General, DateOnly? fecha = null,
        string? descripcion = null, string? avance = null, bool archivado = false)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, Ahora);
        r.Fecha = fecha;
        r.Descripcion = descripcion;
        if (avance is not null) r.Historial.Add(new Avance { Fecha = Ahora, Texto = avance });
        r.Archivado = archivado;
        if (archivado) r.FinalizadoEn = Ahora;
        return r;
    }

    private static Nota N(string titulo, string cuerpo = "") =>
        new() { Id = Guid.NewGuid(), Titulo = titulo, Cuerpo = cuerpo, CreadoEn = Ahora, ActualizadoEn = Ahora };

    [Fact]
    public void Buscar_TextoVacio_NoDevuelveNada()
    {
        var res = BusquedaGlobal.Buscar("  ", [R("Banco")], [N("Banco")]);
        Assert.Empty(res.Recordatorios);
        Assert.Empty(res.Notas);
        Assert.Empty(res.Archivo);
    }

    [Fact]
    public void Buscar_EncuentraEnTituloDescripcionEHistorial()
    {
        var res = BusquedaGlobal.Buscar("banco", [R("Ir al banco"), R("Trámite", descripcion: "en el banco"), R("Otro", avance: "llamé al banco"), R("Nada")], []);
        Assert.Equal(3, res.Recordatorios.Count);
    }

    [Fact]
    public void Buscar_SinTildesNiMayusculas() =>
        Assert.Single(BusquedaGlobal.Buscar("REUNION", [R("Reunión de equipo")], []).Recordatorios);

    [Fact]
    public void Buscar_SeparaArchivados()
    {
        var res = BusquedaGlobal.Buscar("banco", [R("Banco viejo", archivado: true)], []);
        Assert.Empty(res.Recordatorios);
        Assert.Equal("Banco viejo", Assert.Single(res.Archivo).Titulo);
    }

    [Fact]
    public void Buscar_EncuentraNotasPorTituloYCuerpo()
    {
        var res = BusquedaGlobal.Buscar("yerba", [], [N("Compras", "- yerba"), N("Yerba mate"), N("Otra")]);
        Assert.Equal(2, res.Notas.Count);
    }

    [Fact]
    public void Buscar_OrdenRecordatorios()
    {
        var res = BusquedaGlobal.Buscar("x", [
            R("x rutina", TipoRecordatorio.Rutina),
            R("x 12", TipoRecordatorio.Importante, new DateOnly(2026, 12, 12)),
            R("x sin fecha"),
            R("x 10", TipoRecordatorio.Importante, new DateOnly(2026, 12, 10)),
        ], []);
        Assert.Equal(["x 10", "x 12", "x sin fecha", "x rutina"], res.Recordatorios.Select(r => r.Titulo));
    }
}
