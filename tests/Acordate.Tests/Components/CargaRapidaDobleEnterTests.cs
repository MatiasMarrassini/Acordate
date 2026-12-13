using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Acordate.Tests.Services;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

/// <summary>Tanda E1, punto 3: un doble Enter mientras se guarda crea un solo recordatorio.</summary>
public class CargaRapidaDobleEnterTests : MudBunitContext
{
    private sealed class RepositorioTrabado(IRepositorio<Recordatorio> interno) : IRepositorio<Recordatorio>
    {
        public TaskCompletionSource? Trabar { get; set; }
        public Task<IReadOnlyList<Recordatorio>> ObtenerTodosAsync() => interno.ObtenerTodosAsync();
        public Task<Recordatorio?> ObtenerAsync(Guid id) => interno.ObtenerAsync(id);
        public async Task GuardarAsync(Recordatorio entidad)
        {
            if (Trabar is { } t) await t.Task;
            await interno.GuardarAsync(entidad);
        }
        public Task BorrarAsync(Guid id) => interno.BorrarAsync(id);
        public Task ReemplazarTodosAsync(IEnumerable<Recordatorio> entidades) => interno.ReemplazarTodosAsync(entidades);
    }

    private readonly RepositorioEnMemoria<Recordatorio> _interno = new();
    private readonly RepositorioTrabado _repo;
    private readonly IRenderedComponent<MudDialogProvider> _provider;

    public CargaRapidaDobleEnterTests()
    {
        _repo = new RepositorioTrabado(_interno);
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    [Fact]
    public async Task DobleEnter_CreaUnoSolo()
    {
        _ = _provider.InvokeAsync(() => AbrirCargaRapida.NuevaAsync(Services.GetRequiredService<IDialogService>()));
        var input = _provider.WaitForElement("input[data-test=texto-rapido]");
        input.Input("mañana 9 banco");
        _repo.Trabar = new TaskCompletionSource();

        var primero = input.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        var segundo = input.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        _repo.Trabar.SetResult();
        await primero;
        await segundo;

        Assert.Single(await _interno.ObtenerTodosAsync());
    }
}
