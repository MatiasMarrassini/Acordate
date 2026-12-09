using Acordate.Models;
using Acordate.Services;
using Microsoft.AspNetCore.Components;

namespace Acordate.Components.Configuracion;

/// <summary>Base de las secciones de Configuración: acceso a la configuración y re-render al cambiar.</summary>
public abstract class SeccionBase : ComponentBase, IDisposable
{
    [Inject] protected ConfiguracionService Cfg { get; set; } = default!;

    protected Acordate.Models.Configuracion Actual => Cfg.Actual;

    protected override void OnInitialized() => Cfg.Cambio += AlCambiar;

    private void AlCambiar() => InvokeAsync(StateHasChanged);

    public void Dispose() => Cfg.Cambio -= AlCambiar;
}
