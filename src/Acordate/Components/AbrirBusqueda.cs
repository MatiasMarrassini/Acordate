using MudBlazor;

namespace Acordate.Components;

/// <summary>Abre la búsqueda global (tanda A).</summary>
public static class AbrirBusqueda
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

    public static async Task MostrarAsync(IDialogService d) =>
        await (await d.ShowAsync<BuscarDialogo>("Buscar", Opciones)).Result;
}
