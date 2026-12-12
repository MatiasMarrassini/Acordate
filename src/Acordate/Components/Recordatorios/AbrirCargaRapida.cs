using MudBlazor;

namespace Acordate.Components.Recordatorios;

/// <summary>Abre la carga rápida (tanda A). Devuelve true si se creó un recordatorio.</summary>
public static class AbrirCargaRapida
{
    private static readonly DialogOptions Opciones = new()
    {
        MaxWidth = MaxWidth.Small,
        FullWidth = true,
        CloseOnEscapeKey = true,
        CloseButton = true,
        BackdropClick = true,
        Position = DialogPosition.TopCenter,
    };

    public static async Task<bool> NuevaAsync(IDialogService d)
    {
        var dialogo = await d.ShowAsync<CargaRapidaDialogo>("Carga rápida", Opciones);
        var resultado = await dialogo.Result;
        return resultado is { Canceled: false };
    }
}
