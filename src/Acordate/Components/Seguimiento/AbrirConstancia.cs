using Acordate.Services;
using MudBlazor;

namespace Acordate.Components.Seguimiento;

/// <summary>Abre el detalle de constancia de una rutina (desde la pestaña Constancia o el cuadro de rachas del Inicio).</summary>
public static class AbrirConstancia
{
    private static readonly DialogOptions Opciones = new()
    {
        MaxWidth = MaxWidth.Medium,
        FullWidth = true,
        CloseOnEscapeKey = true,
        CloseButton = true,
    };

    public static async Task DetalleAsync(IDialogService dialogos, Guid rutinaId, PeriodoConstancia periodo)
    {
        var d = await dialogos.ShowAsync<DetalleConstancia>("Constancia", new DialogParameters<DetalleConstancia>
        {
            { x => x.RutinaId, rutinaId },
            { x => x.Periodo, periodo },
        }, Opciones);
        await d.Result;
    }
}
