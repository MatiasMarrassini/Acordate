using Acordate.Services;

namespace Acordate.Tests.Services;

public class AtajosTests
{
    private static TeclaPresionada T(string tecla, bool ctrl = false, bool alt = false, bool meta = false, bool enCampo = false, bool hayDialogo = false) =>
        new(tecla, ctrl, alt, meta, enCampo, hayDialogo);

    [Theory]
    [InlineData("n", AccionAtajo.Nuevo)]
    [InlineData("N", AccionAtajo.Nuevo)]
    [InlineData("/", AccionAtajo.Buscar)]
    [InlineData("1", AccionAtajo.IrInicio)]
    [InlineData("2", AccionAtajo.IrCalendario)]
    [InlineData("3", AccionAtajo.IrRecordatorios)]
    [InlineData("4", AccionAtajo.IrNotas)]
    [InlineData("5", AccionAtajo.IrEtiquetas)]
    [InlineData("?", AccionAtajo.Ayuda)]
    public void Para_TeclasConocidas(string tecla, AccionAtajo accion) => Assert.Equal(accion, Atajos.Para(T(tecla)));

    [Fact]
    public void Para_TeclaDesconocida_NoHaceNada() => Assert.Null(Atajos.Para(T("x")));

    [Fact]
    public void Para_ConModificador_NoHaceNada()
    {
        Assert.Null(Atajos.Para(T("n", ctrl: true)));
        Assert.Null(Atajos.Para(T("n", alt: true)));
        Assert.Null(Atajos.Para(T("n", meta: true)));
    }

    [Fact]
    public void Para_EnCampoOConDialogo_NoHaceNada()
    {
        Assert.Null(Atajos.Para(T("n", enCampo: true)));
        Assert.Null(Atajos.Para(T("/", hayDialogo: true)));
    }

    [Fact]
    public void Lista_TieneUnaEntradaPorAtajo() =>
        Assert.Equal(["N", "/", "1", "2", "3", "4", "5", "?", "Esc"], Atajos.Lista.Select(a => a.Tecla));
}
