using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Acordate.Tests.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class VerRecordatorioTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));
    private readonly IRenderedComponent<MudDialogProvider> _provider;
    private readonly IRenderedComponent<MudPopoverProvider> _popovers;

    public VerRecordatorioTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, _cfg, _tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(_tiempo), new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo));
        _popovers = Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    private IDialogService Dialogos => Services.GetRequiredService<IDialogService>();

    private async Task<Recordatorio> Guardado(string? descripcion = "En Villa Martelli", string? google = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Fiesta Lula", Ahora);
        r.Descripcion = descripcion;
        r.Fecha = new DateOnly(2026, 12, 17);
        r.Hora = new TimeOnly(18, 0);
        r.HoraFin = new TimeOnly(20, 0);
        r.Notificar = true;
        r.AvisoAnticipado = AvisoAnticipado.Dia1;
        r.GoogleEventId = google;
        await _repo.GuardarAsync(r);
        return r;
    }

    private Task<bool> Abrir(Guid id)
    {
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.EditarAsync(Dialogos, id));
        _provider.WaitForElement("[data-test=ver-recordatorio]");
        return tarea;
    }

    private void Click(string dataTest) => _provider.Find($"[data-test={dataTest}]").Click();

    // Plantilla y borrar están en el menú «⋮» del título.
    private void ClickMenu(string dataTest)
    {
        _provider.Find("[data-test=mas-acciones] button").Click();
        _popovers.WaitForElement($"[data-test={dataTest}]").Click();
    }

    // El del cartel de confirmación es el último: la vista también tiene un botón «Borrar».
    private void ClickBoton(string texto) =>
        _provider.FindAll("button").Last(b => b.TextContent.Trim() == texto).Click();

    [Fact]
    public async Task Ver_MuestraTituloDescripcionYResumen()
    {
        var r = await Guardado();

        _ = Abrir(r.Id);

        var markup = _provider.Find("[data-test=ver-recordatorio]").TextContent;
        Assert.Contains("Fiesta Lula", markup);
        Assert.Contains("En Villa Martelli", markup);
        Assert.Contains("18:00 – 20:00", markup);
        Assert.Contains("1 día antes", markup);
        Assert.Contains("Importante", markup);
        Assert.Empty(_provider.FindAll("[data-test=guardar]"));
    }

    [Fact]
    public async Task Ver_SinDescripcion_NoMuestraElBloque()
    {
        var r = await Guardado(descripcion: null);

        _ = Abrir(r.Id);

        Assert.Empty(_provider.FindAll("[data-test=ver-descripcion]"));
    }

    [Fact]
    public async Task Ver_AgregarAvance()
    {
        var r = await Guardado();
        _ = Abrir(r.Id);

        _provider.Find("input[data-test=nuevo-avance]").Input("Compré el regalo");
        Click("agregar-avance");

        _provider.WaitForAssertion(() => Assert.Contains("Compré el regalo", _provider.Find("[data-test=historial]").TextContent));
        Assert.Single((await _repo.ObtenerAsync(r.Id))!.Historial);
    }

    [Fact]
    public async Task Ver_Editar_AbreElFormularioYVuelve()
    {
        var r = await Guardado();
        _ = Abrir(r.Id);

        Click("editar");
        _provider.WaitForElement("input[data-test=titulo]");
        _provider.Find("input[data-test=titulo]").Change("Fiesta de Lula");
        Click("guardar");

        _provider.WaitForAssertion(() => Assert.Contains("Fiesta de Lula", _provider.Find("[data-test=ver-recordatorio]").TextContent));
        Assert.Equal("Fiesta de Lula", (await _repo.ObtenerAsync(r.Id))!.Titulo);
    }

    [Fact]
    public async Task Ver_Borrar_SinConfirmar_YSePuedeDeshacer()
    {
        var avisos = Render<MudSnackbarProvider>();
        var r = await Guardado();
        r.Etiquetas = [Guid.NewGuid()];
        r.Checklist = [new ItemChecklist { Texto = "Torta", Hecho = true }];
        r.Historial = [new Avance { Fecha = Ahora, Texto = "Llamé" }];
        await _repo.GuardarAsync(r);
        var tarea = Abrir(r.Id);

        ClickMenu("borrar");

        Assert.True(await tarea);
        Assert.Null(await _repo.ObtenerAsync(r.Id));
        avisos.WaitForAssertion(() => Assert.Contains("Se borró «Fiesta Lula»", avisos.Markup));

        avisos.FindAll("button").Single(b => b.TextContent.Contains("Deshacer")).Click();

        avisos.WaitForAssertion(() => Assert.NotNull(_repo.ObtenerAsync(r.Id).Result));
        var vuelto = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(("Fiesta Lula", r.Etiquetas[0], "Torta", "Llamé"), (vuelto.Titulo, vuelto.Etiquetas[0], vuelto.Checklist[0].Texto, vuelto.Historial[0].Texto));
    }

    [Fact]
    public async Task Ver_Borrar_ConGoogle_LoAnota_YDeshacerLoVuelveAMandar()
    {
        var avisos = Render<MudSnackbarProvider>();
        var r = await Guardado(google: "ev1");
        _ = Abrir(r.Id);

        ClickMenu("borrar");

        _provider.WaitForAssertion(() => Assert.Contains("ev1", _cfg.Actual.EventosGoogleABorrar));
        avisos.WaitForAssertion(() => avisos.FindAll("button").Single(b => b.TextContent.Contains("Deshacer")).Click());

        avisos.WaitForAssertion(() => Assert.NotNull(_repo.ObtenerAsync(r.Id).Result));
        var vuelto = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Null(vuelto.GoogleEventId);
        Assert.Null(vuelto.UltimaSync);
    }

    [Fact]
    public async Task Ver_NoExiste_SeCierra()
    {
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.EditarAsync(Dialogos, Guid.NewGuid()));

        Assert.False(await tarea);
        Assert.Empty(_provider.FindAll("[data-test=ver-recordatorio]"));
    }

    [Fact]
    public void Nuevo_AbreDirectoElFormulario()
    {
        _ = _provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(Dialogos, TipoRecordatorio.Importante));

        _provider.WaitForElement("input[data-test=titulo]");
        Assert.Empty(_provider.FindAll("[data-test=ver-recordatorio]"));
    }

    [Fact]
    public async Task Ver_SinGoogleConectado_NoDiceGoogle()
    {
        var r = await Guardado();
        r.EnviarAGoogle = true;
        await _repo.GuardarAsync(r);

        _ = Abrir(r.Id);

        Assert.DoesNotContain("Google", _provider.Find("[data-test=ver-recordatorio]").TextContent);
    }

    // Si se navega con el formulario abierto (atrás, o una notificación), no vuelve a aparecer la vista.
    [Fact]
    public async Task Editar_YNavegar_NoReabreLaVista()
    {
        var r = await Guardado();
        var tarea = Abrir(r.Id);
        Click("editar");
        _provider.WaitForElement("input[data-test=titulo]");

        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("configuracion");

        await tarea;
        Assert.Empty(_provider.FindAll("[data-test=ver-recordatorio]"));
    }

    // ---- Checklist (tanda D) ----

    [Fact]
    public async Task Ver_TildarItem()
    {
        var r = await Guardado();
        r.Checklist = [new ItemChecklist { Texto = "Salón" }, new ItemChecklist { Texto = "Torta" }];
        await _repo.GuardarAsync(r);
        _ = Abrir(r.Id);

        _provider.Find($"[data-test=item-{r.Checklist[1].Id}][role=checkbox]").Click();

        _provider.WaitForAssertion(() => Assert.True(_repo.ObtenerAsync(r.Id).Result!.Checklist[1].Hecho));
        Assert.NotEmpty(_provider.FindAll("[data-test=ver-recordatorio]"));
    }

    [Fact]
    public async Task Ver_SinChecklist_NoMuestraLaLista()
    {
        var r = await Guardado();
        _ = Abrir(r.Id);

        Assert.Empty(_provider.FindAll("[data-test=ver-checklist]"));
    }

    // ---- Rachas (tanda D) ----

    [Fact]
    public async Task Ver_Rutina_MuestraRachaYGrilla()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Leer", Ahora);
        r.Hora = new TimeOnly(8, 0);
        r.Fecha = new DateOnly(2026, 11, 1);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        foreach (var d in new[] { 10, 11, 12, 13, 14 }) r.DiasCompletados.Add(new DateOnly(2026, 11, d));
        foreach (var d in new[] { 6, 7, 8 }) r.DiasCompletados.Add(new DateOnly(2026, 12, d));
        await _repo.GuardarAsync(r);
        _ = Abrir(r.Id);

        Assert.Equal("Racha actual: 3 · Mejor: 5", _provider.Find("[data-test=racha-resumen]").TextContent.Trim());
        Assert.Equal(28, _provider.FindAll("[data-test=grilla-racha] [data-dia]").Count);
    }

    [Fact]
    public async Task Ver_NoRutina_SinRacha()
    {
        var r = await Guardado();
        _ = Abrir(r.Id);

        Assert.Empty(_provider.FindAll("[data-test=racha-resumen]"));
        Assert.Empty(_provider.FindAll("[data-test=grilla-racha]"));
    }

    // ---- Tanda E4, punto 23 ----

    [Fact]
    public async Task GuardarComoPlantilla_LaAgregaEnConfiguracion()
    {
        var avisos = Render<MudSnackbarProvider>();
        var r = await Guardado();
        _ = Abrir(r.Id);

        ClickMenu("guardar-plantilla");

        _provider.WaitForAssertion(() => Assert.Equal("Fiesta Lula", Assert.Single(_cfg.Actual.Plantillas).Nombre));
        avisos.WaitForAssertion(() => Assert.Contains("Plantilla guardada", avisos.Markup));
    }

    // ---- Tanda E4, punto 24 ----

    [Fact]
    public async Task Ver_DescripcionConFormato_SeVeConFormato()
    {
        var r = await Guardado("Llevar DNI");
        r.DescripcionFormato = """{"ops":[{"insert":"Llevar "},{"insert":"DNI","attributes":{"bold":true}},{"insert":"\n"}]}""";
        await _repo.GuardarAsync(r);

        _ = Abrir(r.Id);

        Assert.Equal("DNI", _provider.Find("[data-test=ver-recordatorio] strong").TextContent);
    }

    [Fact]
    public async Task SinPie_NoHayCerrar()
    {
        var r = await Guardado();
        _ = Abrir(r.Id);

        Assert.Empty(_provider.FindAll("[data-test=cerrar]"));
        Assert.Empty(_provider.FindAll(".mud-dialog-actions"));
    }

    [Fact]
    public async Task Editar_EstaEnElTitulo()
    {
        var r = await Guardado();
        _ = Abrir(r.Id);

        Assert.NotNull(_provider.Find(".mud-dialog-title [data-test=editar]"));
        Assert.NotNull(_provider.Find(".mud-dialog-title [data-test=mas-acciones]"));
    }

    [Fact]
    public async Task Ver_TocarElTextoDelItem_LoTilda()
    {
        var r = await Guardado();
        r.Checklist = [new ItemChecklist { Texto = "Salón" }];
        await _repo.GuardarAsync(r);
        _ = Abrir(r.Id);

        _provider.Find(".checklist .item .texto-item").Click();

        _provider.WaitForAssertion(() => Assert.True(_repo.ObtenerAsync(r.Id).Result!.Checklist[0].Hecho));
    }
}
