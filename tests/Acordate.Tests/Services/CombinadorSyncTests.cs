using Acordate.Models;
using Acordate.Services.Sync;

namespace Acordate.Tests.Services;

/// <summary>Sincronización con Drive, tarea 2: juntar la copia local con la de Drive.</summary>
public class CombinadorSyncTests
{
    private static readonly DateTime Ahora = new(2026, 12, 13, 12, 0, 0);
    private static readonly DateTime T1 = new(2026, 12, 13, 9, 0, 0);
    private static readonly DateTime T2 = new(2026, 12, 13, 10, 0, 0);

    private static Recordatorio R(Guid id, string titulo, DateTime modificado) =>
        new() { Id = id, Titulo = titulo, ModificadoEn = modificado, ActualizadoEn = modificado, CreadoEn = T1 };

    private static Nota N(Guid id, string titulo, DateTime modificado) =>
        new() { Id = id, Titulo = titulo, ModificadoEn = modificado, ActualizadoEn = modificado, CreadoEn = T1 };

    private static ArchivoSync A(IEnumerable<Recordatorio>? r = null, IEnumerable<Nota>? n = null,
        Configuracion? c = null, IEnumerable<Borrado>? b = null) =>
        new(ArchivoSync.VersionActual, [.. r ?? []], [.. n ?? []], c ?? new Configuracion(), [.. b ?? []]);

    [Fact]
    public void SoloLocal_Queda()
    {
        var id = Guid.NewGuid();
        var j = CombinadorSync.Juntar(A(r: [R(id, "Banco", T1)]), A(), Ahora);
        Assert.Equal("Banco", Assert.Single(j.Recordatorios).Titulo);
    }

    [Fact]
    public void SoloRemoto_Queda()
    {
        var id = Guid.NewGuid();
        var j = CombinadorSync.Juntar(A(), A(n: [N(id, "Compras", T1)]), Ahora);
        Assert.Equal("Compras", Assert.Single(j.Notas).Titulo);
    }

    [Fact]
    public void EnLosDos_GanaElModificadoMasNuevo()
    {
        var id = Guid.NewGuid();
        var nid = Guid.NewGuid();
        var j = CombinadorSync.Juntar(
            A(r: [R(id, "Viejo", T1)], n: [N(nid, "Nueva", T2)]),
            A(r: [R(id, "Nuevo", T2)], n: [N(nid, "Vieja", T1)]), Ahora);
        Assert.Equal("Nuevo", Assert.Single(j.Recordatorios).Titulo);
        Assert.Equal("Nueva", Assert.Single(j.Notas).Titulo);
    }

    [Fact]
    public void Empate_SeResuelveIgualEnLosDosSentidos()
    {
        var id = Guid.NewGuid();
        var a = A(r: [R(id, "Uno", T1)]);
        var b = A(r: [R(id, "Dos", T1)]);
        Assert.Equal(CombinadorSync.Juntar(a, b, Ahora).Recordatorios[0].Titulo, CombinadorSync.Juntar(b, a, Ahora).Recordatorios[0].Titulo);
    }

    [Fact]
    public void BorradoPosterior_GanaSobreElItem()
    {
        var id = Guid.NewGuid();
        var j = CombinadorSync.Juntar(A(r: [R(id, "Banco", T1)]), A(b: [new Borrado(TipoBorrado.Recordatorio, id, T2)]), Ahora);
        Assert.Empty(j.Recordatorios);
        Assert.Single(j.Borrados);
    }

    [Fact]
    public void ItemModificadoDespuesDelBorrado_Gana()
    {
        var id = Guid.NewGuid();
        var j = CombinadorSync.Juntar(A(n: [N(id, "Restaurada", T2)]), A(b: [new Borrado(TipoBorrado.Nota, id, T1)]), Ahora);
        Assert.Equal("Restaurada", Assert.Single(j.Notas).Titulo);
        Assert.Empty(j.Borrados);
    }

    [Fact]
    public void Borrados_DeMasDe90Dias_SeDescartan()
    {
        var viejo = new Borrado(TipoBorrado.Nota, Guid.NewGuid(), new DateTime(2026, 9, 13, 11, 0, 0));
        var reciente = new Borrado(TipoBorrado.Nota, Guid.NewGuid(), new DateTime(2026, 9, 15));
        var j = CombinadorSync.Juntar(A(b: [viejo]), A(b: [reciente]), Ahora);
        Assert.Equal(reciente, Assert.Single(j.Borrados));
    }

    [Fact]
    public void Etiquetas_SeJuntanPorId_YLaConfigMasNuevaGana()
    {
        var e1 = new Etiqueta(Guid.NewGuid(), "Facultad", "azul", T1);
        var e2 = new Etiqueta(Guid.NewGuid(), "Casa", "verde", T1);
        var local = new Configuracion { Tema = Tema.Claro, Etiquetas = [e1], ModificadoEn = T1 };
        var remota = new Configuracion { Tema = Tema.Oscuro, Etiquetas = [e2], ModificadoEn = T2 };

        var j = CombinadorSync.Juntar(A(c: local), A(c: remota), Ahora);

        Assert.Equal(Tema.Oscuro, j.Configuracion.Tema);
        Assert.Equal(T2, j.Configuracion.ModificadoEn);
        Assert.Equal(new[] { "Casa", "Facultad" }, j.Configuracion.Etiquetas.Select(e => e.Nombre).Order());
    }

    [Fact]
    public void EtiquetaRenombradaEnLosDos_GanaLaMasNueva()
    {
        var id = Guid.NewGuid();
        var j = CombinadorSync.Juntar(
            A(c: new Configuracion { Etiquetas = [new Etiqueta(id, "Facu", "azul", T2)] }),
            A(c: new Configuracion { Etiquetas = [new Etiqueta(id, "Facultad", "azul", T1)] }), Ahora);
        Assert.Equal("Facu", Assert.Single(j.Configuracion.Etiquetas).Nombre);
    }

    [Fact]
    public void EtiquetaBorrada_NoVuelve()
    {
        var e = new Etiqueta(Guid.NewGuid(), "Facultad", "azul", T1);
        var j = CombinadorSync.Juntar(
            A(c: new Configuracion { Etiquetas = [e] }),
            A(b: [new Borrado(TipoBorrado.Etiqueta, e.Id, T2)]), Ahora);
        Assert.Empty(j.Configuracion.Etiquetas);
    }

    [Fact]
    public void PlantillaBorrada_NoVuelve()
    {
        var p = new Plantilla { Nombre = "Banco", ModificadoEn = T1 };
        var j = CombinadorSync.Juntar(
            A(b: [new Borrado(TipoBorrado.Plantilla, p.Id, T2)]),
            A(c: new Configuracion { Plantillas = [p] }), Ahora);
        Assert.Empty(j.Configuracion.Plantillas);
    }

    [Fact]
    public void CamposDeGoogle_GanaUltimaSyncMasNueva()
    {
        var id = Guid.NewGuid();
        var local = R(id, "Banco", T2);
        local.GoogleEventId = "e1"; local.GoogleEtag = "viejo"; local.UltimaSync = T1;
        var remoto = R(id, "Banco viejo", T1);
        remoto.GoogleEventId = "e1"; remoto.GoogleEtag = "nuevo"; remoto.UltimaSync = T2;

        var r = Assert.Single(CombinadorSync.Juntar(A(r: [local]), A(r: [remoto]), Ahora).Recordatorios);

        Assert.Equal("Banco", r.Titulo);
        Assert.Equal("nuevo", r.GoogleEtag);
        Assert.Equal(T2, r.UltimaSync);
    }

    [Fact]
    public void GoogleEventId_NuncaSeVuelveVacio()
    {
        var id = Guid.NewGuid();
        var local = R(id, "Banco", T2);
        var remoto = R(id, "Banco", T1);
        remoto.GoogleEventId = "e1"; remoto.UltimaSync = T1;

        var r = Assert.Single(CombinadorSync.Juntar(A(r: [local]), A(r: [remoto]), Ahora).Recordatorios);

        Assert.Equal("e1", r.GoogleEventId);
    }

    [Fact]
    public void UsarCalendarGoogle_Viaja()
    {
        Assert.True(ConfigViajera.Extraer(new Configuracion { UsarCalendarGoogle = true }).UsarCalendarGoogle);
        Assert.True(ConfigViajera.Aplicar(new Configuracion(), new Configuracion { UsarCalendarGoogle = true }).UsarCalendarGoogle);
    }

    [Fact]
    public void BienvenidaCompletada_NoViaja()
    {
        Assert.False(ConfigViajera.Extraer(new Configuracion { BienvenidaCompletada = true }).BienvenidaCompletada);
        Assert.False(ConfigViajera.Aplicar(new Configuracion(), new Configuracion { BienvenidaCompletada = true }).BienvenidaCompletada);
        Assert.True(ConfigViajera.Aplicar(new Configuracion { BienvenidaCompletada = true }, new Configuracion()).BienvenidaCompletada);
    }

    [Fact]
    public void ConfigViajera_NoLlevaLoDelDispositivo()
    {
        var local = new Configuracion { GoogleConectado = true, SyncTokenAcordate = "tok", EventosGoogleABorrar = ["x"], Tema = Tema.Claro };

        var extraida = ConfigViajera.Extraer(local);
        Assert.False(extraida.GoogleConectado);
        Assert.Null(extraida.SyncTokenAcordate);
        Assert.Empty(extraida.EventosGoogleABorrar);

        var aplicada = ConfigViajera.Aplicar(local, new Configuracion { Tema = Tema.Oscuro });
        Assert.Equal(Tema.Oscuro, aplicada.Tema);
        Assert.True(aplicada.GoogleConectado);
        Assert.Equal("tok", aplicada.SyncTokenAcordate);
        Assert.Equal(["x"], aplicada.EventosGoogleABorrar);
    }

    [Fact]
    public void EventosGoogleDeBorrados_DevuelveLosIdsDeLoBorrado()
    {
        var id = Guid.NewGuid();
        var antes = R(id, "Banco", T1);
        antes.GoogleEventId = "e1";
        var despues = A(b: [new Borrado(TipoBorrado.Recordatorio, id, T2)]);

        Assert.Equal(["e1"], CombinadorSync.EventosGoogleDeBorrados(A(r: [antes, R(Guid.NewGuid(), "Otro", T1)]), despues));
    }
}
