using Acordate.Components;
using MudBlazor;

namespace Acordate.Tests.Components;

public class DeshacerTests
{
    [Fact]
    public void Configurar_SeVaSoloALosSeisSegundos()
    {
        var opciones = new SnackbarOptions(Severity.Normal, new SnackbarConfiguration());

        Deshacer.Configurar(opciones, () => Task.CompletedTask);

        // MudBlazor deja fijo un aviso con botón de acción, salvo que se diga lo contrario.
        Assert.False(opciones.RequireInteraction);
        Assert.Equal(6000, opciones.VisibleStateDuration);
        Assert.Equal("Deshacer", opciones.Action);
    }
}
