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
        Repeticion? repeticion = null, Importancia? importancia = null, IReadOnlyList<Guid>? etiquetas = null, TimeOnly? horaFin = null, Plantilla? plantilla = null,
        EstadoTablero? estado = null) =>
        MostrarAsync(d, "Nuevo recordatorio", new DialogParameters<DialogoRecordatorio>
        {
            { x => x.TipoInicial, tipo },
            { x => x.FechaInicial, fecha },
            { x => x.HoraInicial, hora },
            { x => x.HoraFinInicial, horaFin },
            { x => x.TituloInicial, titulo },
            { x => x.RepeticionInicial, repeticion },
            { x => x.ImportanciaInicial, importancia },
            { x => x.EtiquetasIniciales, etiquetas },
            { x => x.PlantillaInicial, plantilla },
            { x => x.EstadoInicial, estado },
        });

    /// <summary>
    /// Abre un recordatorio existente para leerlo. «Editar» abre el formulario y, al guardar o cancelar, vuelve a la vista.
    /// Devuelve true si se editó o se borró.
    /// </summary>
    public static async Task<bool> EditarAsync(IDialogService d, Guid id)
    {
        var cambio = false;
        string? uri = null;
        while (true)
        {
            var vista = await d.ShowAsync<VerRecordatorio>("Recordatorio",
                new DialogParameters<VerRecordatorio> { { x => x.Id, id }, { x => x.UriEsperada, uri } }, Opciones);
            var resultado = await vista.Result;
            if (resultado is not { Canceled: false } ok) return cambio;
            if (ok.Data is not PedidoEditar pedido) return true;   // borrado
            uri = pedido.Uri;
            cambio |= await EditarDirectoAsync(d, id);
        }
    }

    /// <summary>La vista pidió editar; <see cref="Uri"/> es la página en la que estaba.</summary>
    public sealed record PedidoEditar(string Uri);

    /// <summary>El formulario de edición, sin pasar por la vista.</summary>
    public static Task<bool> EditarDirectoAsync(IDialogService d, Guid id) =>
        MostrarAsync(d, "Editar recordatorio", new DialogParameters<DialogoRecordatorio> { { x => x.Id, id } });

    private static async Task<bool> MostrarAsync(IDialogService d, string titulo, DialogParameters<DialogoRecordatorio> parametros)
    {
        var dialogo = await d.ShowAsync<DialogoRecordatorio>(titulo, parametros, Opciones);
        var resultado = await dialogo.Result;
        return resultado is { Canceled: false };
    }
}
