using MudBlazor;

namespace Acordate.Components.Notas;

/// <summary>Abre el editor de notas. Se guarda solo: no hay resultado que devolver.</summary>
public static class AbrirNota
{
    private static readonly DialogOptions Opciones = new()
    {
        MaxWidth = MaxWidth.Small,
        FullWidth = true,
        CloseOnEscapeKey = true,
        CloseButton = true,
        BackdropClick = true,
    };

    public static Task NuevaAsync(IDialogService d, string? titulo = null, IReadOnlyList<Guid>? etiquetas = null) =>
        MostrarAsync(d, "Nueva nota", new DialogParameters<EditorNota>
        {
            { x => x.TituloInicial, titulo },
            { x => x.EtiquetasIniciales, etiquetas },
        });

    public static Task EditarAsync(IDialogService d, Guid id) =>
        MostrarAsync(d, "Nota", new DialogParameters<EditorNota> { { x => x.Id, id } });

    private static async Task MostrarAsync(IDialogService d, string titulo, DialogParameters parametros)
    {
        var dialogo = await d.ShowAsync<EditorNota>(titulo, parametros, Opciones);
        await dialogo.Result;
    }
}
