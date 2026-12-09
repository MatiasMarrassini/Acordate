using Bunit;
using MudBlazor.Services;

namespace Acordate.Tests;

/// <summary>Contexto bUnit con MudBlazor. Libera de forma asíncrona (PopoverService solo es IAsyncDisposable).</summary>
public abstract class MudBunitContext : BunitContext, IAsyncLifetime
{
    protected MudBunitContext()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
    }

    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

    Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();
}
