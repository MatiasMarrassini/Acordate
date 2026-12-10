using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Components;

/// <summary>IndexedDB es asíncrona de verdad: la página se dibuja antes de que lleguen los datos.</summary>
public class CalendarioCargaLentaTests : MudBunitContext
{
    private sealed class RepositorioLento(IRepositorio<Recordatorio> interno, Task espera) : IRepositorio<Recordatorio>
    {
        public async Task<IReadOnlyList<Recordatorio>> ObtenerTodosAsync() { await espera; return await interno.ObtenerTodosAsync(); }
        public Task<Recordatorio?> ObtenerAsync(Guid id) => interno.ObtenerAsync(id);
        public Task GuardarAsync(Recordatorio entidad) => interno.GuardarAsync(entidad);
        public Task BorrarAsync(Guid id) => interno.BorrarAsync(id);
        public Task ReemplazarTodosAsync(IEnumerable<Recordatorio> entidades) => interno.ReemplazarTodosAsync(entidades);
    }

    private readonly TaskCompletionSource _datos = new();

    public CalendarioCargaLentaTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(new RepositorioLento(new RepositorioEnMemoria<Recordatorio>(), _datos.Task), cfg, tiempo));
    }

    [Fact]
    public void Pagina_AntesDeQueLleguenLosDatos_YaMuestraElPeriodoCorrecto()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("calendario?vista=semana&dia=2026-12-30");

        var cut = Render<Acordate.Pages.Calendario>();

        Assert.Equal("28 dic 2026 – 3 ene 2027", cut.Find("[data-test=titulo]").TextContent.Trim());
        _datos.SetResult();
    }

    [Fact]
    public void Pagina_SinQuery_AntesDeQueLleguenLosDatos_MuestraElMesDeHoy()
    {
        var cut = Render<Acordate.Pages.Calendario>();

        Assert.Equal("Diciembre 2026", cut.Find("[data-test=titulo]").TextContent.Trim());
        _datos.SetResult();
    }
}
