using Acordate.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Acordate.Tests;

/// <summary>Contexto bUnit con MudBlazor. Libera de forma asíncrona (PopoverService solo es IAsyncDisposable).</summary>
public abstract class MudBunitContext : BunitContext, IAsyncLifetime
{
    protected MudBunitContext()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        // Los tags se arman con lo que cada test registró; solo se crean si un componente los pide.
        Services.AddSingleton(sp => new EtiquetasService(
            sp.GetRequiredService<ConfiguracionService>(), sp.GetRequiredService<RecordatoriosService>(), sp.GetRequiredService<NotasService>()));
    }

    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

    Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();
}
