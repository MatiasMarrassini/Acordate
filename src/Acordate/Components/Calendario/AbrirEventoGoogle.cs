using Acordate.Components.Recordatorios;
using Acordate.Models;
using MudBlazor;

namespace Acordate.Components.Calendario;

/// <summary>Abre el detalle de un evento de Google; desde ahí se puede crear un recordatorio con sus datos.</summary>
public static class AbrirEventoGoogle
{
    private static readonly DialogOptions Opciones = new() { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true, CloseButton = true };

    public static async Task MostrarAsync(IDialogService d, EventoExterno evento, string? nombreCalendario, DateOnly hoy)
    {
        var dialogo = await d.ShowAsync<DetalleEventoGoogle>(evento.Titulo, new DialogParameters<DetalleEventoGoogle>
        {
            { x => x.Evento, evento },
            { x => x.NombreCalendario, nombreCalendario },
            { x => x.Hoy, hoy },
        }, Opciones);
        if (await dialogo.Result is not { Canceled: false }) return;

        await AbrirRecordatorio.NuevoAsync(d, TipoRecordatorio.Importante, evento.PrimerDia,
            evento.TodoElDia ? null : TimeOnly.FromDateTime(evento.Inicio), evento.Titulo);
    }
}
