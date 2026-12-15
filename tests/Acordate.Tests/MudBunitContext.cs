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
        // Compu, salvo que el test registre otra pantalla: la última registrada es la que se usa.
        Services.AddSingleton<IPantalla>(sp => new Acordate.Tests.Fakes.PantallaFija());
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
        Services.AddSingleton(sp => new Acordate.Services.Ia.IaService(
            sp.GetService<IAlmacenIa>() ?? new AlmacenIaEnMemoria(), sp.GetService<Acordate.Services.Ia.FabricaClienteIa>() ?? SinIa));
    }

    // La IA arranca desconectada salvo que el test registre su propio IaService.
    private static readonly Acordate.Services.Ia.FabricaClienteIa SinIa = _ => new Acordate.Tests.Fakes.ClienteIaFalso();

    private static ConfiguracionService NuevaConfiguracion()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        return cfg;
    }

    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

    Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();
}
