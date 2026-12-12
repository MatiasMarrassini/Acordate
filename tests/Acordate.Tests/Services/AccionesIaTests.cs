using Acordate.Services.Ia;

namespace Acordate.Tests.Services;

public class AccionesIaTests
{
    [Theory]
    [InlineData(AccionIa.Corregir, "Corregir")]
    [InlineData(AccionIa.Aclarar, "Hacer más claro")]
    [InlineData(AccionIa.Resumir, "Resumir")]
    [InlineData(AccionIa.PasarALista, "Pasar a lista")]
    public void CadaAccion_TieneNombreEInstrucciones(AccionIa a, string nombre)
    {
        Assert.Equal(nombre, AccionesIa.Nombre(a));
        var instr = AccionesIa.Instrucciones(a);
        Assert.False(string.IsNullOrWhiteSpace(instr));
        Assert.Contains("solo con el texto", instr);
    }

    [Fact]
    public void PasarALista_PideUnaLineaPorItemSinVinetas()
    {
        var instr = AccionesIa.Instrucciones(AccionIa.PasarALista);

        Assert.Contains("una línea por ítem", instr);
        Assert.Contains("sin viñetas", instr);
    }
}
