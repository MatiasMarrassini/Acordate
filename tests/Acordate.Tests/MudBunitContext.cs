using Acordate.Storage;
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
        // Los tags se arman con lo que cada test registró (o con servicios vacíos si no lo registró);
        // solo se crean si un componente los pide.
        Services.AddSingleton(sp =>
        {
            var tiempo = sp.GetService<TimeProvider>() ?? TimeProvider.System;
            var cfg = sp.GetService<ConfiguracionService>() ?? NuevaConfiguracion();
            return new EtiquetasService(cfg,
                sp.GetService<RecordatoriosService>() ?? new RecordatoriosService(new RepositorioEnMemoria<Acordate.Models.Recordatorio>(), cfg, tiempo),
                sp.GetService<NotasService>() ?? new NotasService(new RepositorioEnMemoria<Acordate.Models.Nota>(), tiempo));
        });
    }

    private static ConfiguracionService NuevaConfiguracion()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        return cfg;
    }

    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

    Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();
}
