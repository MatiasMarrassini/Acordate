using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class DialogoRecordatorioTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly IRenderedComponent<MudDialogProvider> _provider;

    public DialogoRecordatorioTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    private IDialogService Dialogos => Services.GetRequiredService<IDialogService>();

    private Task<bool> AbrirNuevo(TipoRecordatorio tipo)
    {
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(Dialogos, tipo));
        _provider.WaitForElement("input[data-test=titulo]");
        return tarea;
    }

    private Task<bool> AbrirEdicion(Guid id)
    {
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.EditarAsync(Dialogos, id));
        _provider.WaitForElement("input[data-test=titulo]");
        return tarea;
    }

    private void Click(string dataTest) => _provider.Find($"[data-test={dataTest}]").Click();

    [Fact]
    public async Task Nuevo_GuardarSinTitulo_MuestraErrorYNoGuarda()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);

        Click("guardar");

        _provider.WaitForAssertion(() => Assert.Contains("Poné un título", _provider.Markup));
        Assert.Empty(await _repo.ObtenerTodosAsync());
        Assert.NotNull(_provider.Find("input[data-test=titulo]"));   // el diálogo sigue abierto
    }

    [Fact]
    public async Task Nuevo_Importante_GuardaConValoresPorDefecto()
    {
        var tarea = AbrirNuevo(TipoRecordatorio.Importante);

        _provider.Find("input[data-test=titulo]").Change("Comida perro");
        Click("guardar");

        Assert.True(await tarea);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal("Comida perro", r.Titulo);
        Assert.Equal(TipoRecordatorio.Importante, r.Tipo);
        Assert.Equal(Importancia.Alta, r.Importancia);
        Assert.True(r.Notificar);
        Assert.Equal(new DateOnly(2026, 12, 9), r.Fecha);
    }

    [Fact]
    public async Task Dialogo_NuevoConFechaYHora_LasConservaAlCambiarDeTipo()
    {
        var tarea = _provider.InvokeAsync(() =>
            AbrirRecordatorio.NuevoAsync(Dialogos, TipoRecordatorio.Importante, new DateOnly(2026, 12, 15), new TimeOnly(15, 0)));
        _provider.WaitForElement("input[data-test=titulo]");

        Click("tipo-General");
        _provider.Find("input[data-test=titulo]").Change("Turno dentista");
        Click("guardar");

        Assert.True(await tarea);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(TipoRecordatorio.General, r.Tipo);
        Assert.Equal(new DateOnly(2026, 12, 15), r.Fecha);
        Assert.Equal(new TimeOnly(15, 0), r.Hora);
    }

    [Fact]
    public void Nuevo_CambiarTipoARutina_AplicaDefaultsDeRutina()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);

        Click("tipo-Rutina");

        _provider.WaitForAssertion(() =>
        {
            Assert.Contains("elegida", _provider.Find("[data-test=importancia-Baja]").ClassName);
            Assert.Contains("elegida", _provider.Find("[data-test=repeticion-Diaria]").ClassName);
            Assert.True(_provider.Find("[data-test=repeticion-Ninguna]").HasAttribute("disabled"));
        });
    }

    [Fact]
    public async Task Rutina_SinHora_NoSeGuarda()
    {
        _ = AbrirNuevo(TipoRecordatorio.Rutina);

        _provider.Find("input[data-test=titulo]").Change("Sacar la basura");
        Click("guardar");

        _provider.WaitForAssertion(() => Assert.Contains("Las rutinas necesitan una hora", _provider.Markup));
        Assert.Empty(await _repo.ObtenerTodosAsync());
    }

    [Fact]
    public async Task Editar_AgregarAvance_ApareceEnElHistorial()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", Ahora);
        await _repo.GuardarAsync(r);
        _ = AbrirEdicion(r.Id);

        var avance = _provider.Find("input[data-test=avance]");
        avance.Input("Se realizó la compra");
        avance.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        _provider.WaitForAssertion(() =>
            Assert.Contains("Se realizó la compra", _provider.Find("[data-test=historial]").TextContent));
        Assert.Equal("Se realizó la compra", Assert.Single((await _repo.ObtenerAsync(r.Id))!.Historial).Texto);
    }

    [Fact]
    public async Task Editar_CambiarTipo_NoPisaLaImportancia()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", Ahora);
        r.Importancia = Importancia.Urgente;
        await _repo.GuardarAsync(r);
        var tarea = AbrirEdicion(r.Id);

        Click("tipo-General");
        Click("guardar");

        Assert.True(await tarea);
        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(TipoRecordatorio.General, guardado.Tipo);
        Assert.Equal(Importancia.Urgente, guardado.Importancia);
    }
}
