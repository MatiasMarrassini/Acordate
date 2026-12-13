using MudBlazor;

namespace Acordate.Components;

/// <summary>«Se borró … · Deshacer» abajo durante 6 segundos (tanda E3, punto 20).</summary>
public static class Deshacer
{
    public static void Ofrecer(ISnackbar snackbar, string texto, Func<Task> deshacer) =>
        snackbar.Add(texto, Severity.Normal, c =>
        {
            c.Action = "Deshacer";
            c.ActionColor = Color.Primary;
            c.VisibleStateDuration = 6000;
            c.OnClick = async _ => await deshacer();
        });
}
