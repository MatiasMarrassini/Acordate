using Acordate.Models;
using MudBlazor;

namespace Acordate.Components.Recordatorios;

/// <summary>Abre el diálogo de detalle para crear o editar un recordatorio. Devuelve true si se guardó.</summary>
public static class AbrirRecordatorio
{
    private static readonly DialogOptions Opciones = new()
    {
        MaxWidth = MaxWidth.Small,
        FullWidth = true,
        CloseOnEscapeKey = true,
        CloseButton = true,
    };

    public static Task<bool> NuevoAsync(IDialogService d, TipoRecordatorio tipo, DateOnly? fecha = null, TimeOnly? hora = null, string? titulo = null,
        Repeticion? repeticion = null, Importancia? importancia = null, IReadOnlyList<Guid>? etiquetas = null) =>
        MostrarAsync(d, "Nuevo recordatorio", new DialogParameters<DialogoRecordatorio>
        {
            { x => x.TipoInicial, tipo },
            { x => x.FechaInicial, fecha },
            { x => x.HoraInicial, hora },
            { x => x.TituloInicial, titulo },
            { x => x.RepeticionInicial, repeticion },
            { x => x.ImportanciaInicial, importancia },
            { x => x.EtiquetasIniciales, etiquetas },
        });

    public static Task<bool> EditarAsync(IDialogService d, Guid id) =>
        MostrarAsync(d, "Recordatorio", new DialogParameters<DialogoRecordatorio> { { x => x.Id, id } });

    private static async Task<bool> MostrarAsync(IDialogService d, string titulo, DialogParameters<DialogoRecordatorio> parametros)
    {
        var dialogo = await d.ShowAsync<DialogoRecordatorio>(titulo, parametros, Opciones);
        var resultado = await dialogo.Result;
        return resultado is { Canceled: false };
    }
}
