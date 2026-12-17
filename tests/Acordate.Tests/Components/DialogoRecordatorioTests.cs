using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Tests.Services;
using Acordate.Storage;
using AngleSharp.Dom;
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
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));

    public DialogoRecordatorioTests()
    {
        var cfg = _cfg;
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = _tiempo;
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        // Google conectado: el switch "Enviar a Google" se puede usar.
        var google = new GoogleCalendarService(new ClienteGoogleFalso(tiempo), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo);
        google.ConectarAsync().GetAwaiter().GetResult();
        Services.AddSingleton(google);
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
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.EditarDirectoAsync(Dialogos, id));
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

    // ---- Fase 6b: enviar a Google ----

    private sealed class OtroContexto : MudBunitContext;

    private static IElement? SwitchGoogle(IRenderedComponent<MudDialogProvider> p) =>
        p.FindAll("input[data-test=google], [data-test=google] input").FirstOrDefault();

    /// <summary>Abre «Nuevo recordatorio» en otro contexto, con un Google en el estado que se pida.</summary>
    private async Task SinSwitchGoogle(bool configurado)
    {
        var otro = new OtroContexto();
        otro.Services.AddSingleton<TimeProvider>(_tiempo);
        otro.Services.AddSingleton(_cfg);
        otro.Services.AddSingleton(new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), _cfg, _tiempo));
        otro.Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(_tiempo, configurado: configurado), new RepositorioEnMemoria<EventoExterno>(), _cfg, _tiempo));
        otro.Render<MudPopoverProvider>();
        var provider = otro.Render<MudDialogProvider>();
        var dialogos = otro.Services.GetRequiredService<IDialogService>();
        _ = provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(dialogos, TipoRecordatorio.Importante));
        provider.WaitForElement("input[data-test=titulo]");

        Assert.Null(SwitchGoogle(provider));
        Assert.NotNull(provider.Find("[data-test=seccion-avisos]"));   // el resumen de Avisos tampoco nombra a Google
        Assert.DoesNotContain("Google", provider.Markup);
        await ((IAsyncLifetime)otro).DisposeAsync();
    }

    [Fact]
    public Task Dialogo_SinClientId_NoMuestraGoogle() => SinSwitchGoogle(configurado: false);

    [Fact]
    public Task Dialogo_GoogleDesconectado_NoMuestraGoogle() => SinSwitchGoogle(configurado: true);

    [Fact]
    public void Dialogo_Conectado_ImportanteNuevo_SwitchGoogleActivado()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        var sw = SwitchGoogle(_provider)!;
        Assert.False(sw.HasAttribute("disabled"));
        Assert.True(sw.HasAttribute("checked") || ((AngleSharp.Html.Dom.IHtmlInputElement)sw).IsChecked);
        Assert.Contains("Se agrega al calendario «Acordate» de tu Google. Se mandan los que tienen fecha y las rutinas, aunque no la tengan.", _provider.Markup);
    }

    [Fact]
    public async Task Dialogo_DestildarGoogle_GuardaEnviarAGoogleFalse()
    {
        var tarea = AbrirNuevo(TipoRecordatorio.Importante);
        _provider.Find("input[data-test=titulo]").Change("Comida perro");
        SwitchGoogle(_provider)!.Change(false);
        Click("guardar");

        Assert.True(await tarea);
        Assert.False(Assert.Single(await _repo.ObtenerTodosAsync()).EnviarAGoogle);
    }

    [Fact]
    public void Card_ConEventoEnGoogle_MuestraIcono()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", Ahora);
        var sin = Render<CardRecordatorio>(p => p.Add(c => c.Recordatorio, r).Add(c => c.Hoy, new DateOnly(2026, 12, 9)));
        Assert.Empty(sin.FindAll("[data-test=en-google]"));

        r.GoogleEventId = "ev1";
        var con = Render<CardRecordatorio>(p => p.Add(c => c.Recordatorio, r).Add(c => c.Hoy, new DateOnly(2026, 12, 9)));
        Assert.Single(con.FindAll("[data-test=en-google]"));
    }

    // ---- Diálogo con secciones plegables ----

    private string Resumen(string clave) =>
        _provider.Find($"[data-test=seccion-{clave}] .resumen").TextContent.Trim();

    private bool Abierta(string clave) =>
        _provider.Find($"[data-test=seccion-{clave}]").GetAttribute("aria-expanded") == "true";

    [Fact]
    public void Nuevo_SoloTituloDescripcionEImportanciaALaVista()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);

        var claves = _provider.FindAll("[data-test^=seccion-]").Select(e => e.GetAttribute("data-test")).ToList();
        Assert.Equal(["seccion-cuando", "seccion-repeticion", "seccion-avisos", "seccion-tipo", "seccion-checklist"], claves);
        Assert.All(claves, c => Assert.False(Abierta(c!["seccion-".Length..])));
        // Fuera de las secciones: título, descripción e importancia.
        var visibles = _provider.FindAll(".detalle > *:not(.seccion-plegable) [data-test]")
            .Select(e => e.GetAttribute("data-test")!).Where(d => !d.StartsWith("seccion-")).ToList();
        Assert.Contains("titulo", visibles);
        Assert.Contains("descripcion", visibles);
        Assert.Contains("importancia-Urgente", visibles);
        Assert.DoesNotContain(visibles, d => d.StartsWith("tipo-") || d.StartsWith("repeticion-") || d is "fecha" or "hora" or "notificar");
    }

    [Fact]
    public async Task Editar_SeccionesCerradasConResumen()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", Ahora);
        r.Fecha = new DateOnly(2026, 12, 10);
        r.Hora = new TimeOnly(9, 0);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday]);
        r.Notificar = true;
        r.AvisoAnticipado = AvisoAnticipado.Hora1;
        r.EnviarAGoogle = false;
        r.Historial = [new Avance { Fecha = Ahora, Texto = "Llamé" }, new Avance { Fecha = Ahora, Texto = "Fui" }];
        await _repo.GuardarAsync(r);

        _ = AbrirEdicion(r.Id);

        Assert.False(Abierta("historial"));
        Assert.Equal("Mañana · 09:00", Resumen("cuando"));
        Assert.Equal("Los lunes", Resumen("repeticion"));
        Assert.Equal("1 hora antes", Resumen("avisos"));
        Assert.Equal("Importante", Resumen("tipo"));
        Assert.Equal("2 avances", Resumen("historial"));
    }

    [Fact]
    public void CambiarHora_ActualizaElResumen()
    {
        _ = AbrirNuevo(TipoRecordatorio.General);
        Click("seccion-cuando");
        ApagarTodoElDia();

        _provider.Find("input[data-test=hora]").Change("18:30");

        _provider.WaitForAssertion(() => Assert.Equal("A las 18:30", Resumen("cuando")));
        Assert.True(Abierta("cuando"));
    }

    [Fact]
    public void Guardar_RutinaSinHora_AbreCuandoConElError()
    {
        _ = AbrirNuevo(TipoRecordatorio.Rutina);
        _provider.Find("input[data-test=titulo]").Change("Regar");

        Click("guardar");

        _provider.WaitForAssertion(() => Assert.True(Abierta("cuando")));
        Assert.Contains("Las rutinas necesitan una hora", _provider.Markup);
    }

    [Fact]
    public void Guardar_SemanalSinDias_AbreRepeticion()
    {
        _ = AbrirNuevo(TipoRecordatorio.General);
        _provider.Find("input[data-test=titulo]").Change("Gimnasio");
        Click("seccion-repeticion");
        Click("repeticion-Semanal");
        foreach (var d in _provider.FindAll("[data-test^=dia-].elegida").Select(e => e.GetAttribute("data-test")).ToList())
            Click(d!);
        Click("seccion-repeticion");   // la cierra
        Assert.False(Abierta("repeticion"));

        Click("guardar");

        _provider.WaitForAssertion(() => Assert.True(Abierta("repeticion")));
        Assert.Contains("Elegí al menos un día", _provider.Markup);
    }

    // ---- Tags ----

    [Fact]
    public async Task Dialogo_GuardaEtiquetas()
    {
        var tarea = AbrirNuevo(TipoRecordatorio.General);
        _provider.Find("input[data-test=titulo]").Change("Examen");
        Click("agregar-etiqueta");
        var campo = _provider.Find("input[data-test=nueva-etiqueta]");
        campo.Input("Facultad");
        campo.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        _provider.WaitForElement("[data-test=chip-Facultad]");

        Click("guardar");

        Assert.True(await tarea);
        var etiqueta = Assert.Single(_cfg.Actual.Etiquetas);
        Assert.Equal([etiqueta.Id], Assert.Single(await _repo.ObtenerTodosAsync()).Etiquetas);
    }

    [Fact]
    public async Task Dialogo_EtiquetasIniciales()
    {
        var facu = await Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad");
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(Dialogos, TipoRecordatorio.General, titulo: "Examen", etiquetas: [facu!.Id]));
        _provider.WaitForElement("[data-test=chip-Facultad]");

        Click("guardar");

        Assert.True(await tarea);
        Assert.Equal([facu.Id], Assert.Single(await _repo.ObtenerTodosAsync()).Etiquetas);
    }

    // ---- Desde / Hasta ----

    private void ApagarTodoElDia() => _provider.Find("input[data-test=todo-el-dia], [data-test=todo-el-dia] input").Change(false);

    [Fact]
    public void TodoElDia_EncendidoPorDefectoSinHora()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        Click("seccion-cuando");

        Assert.True(_provider.Find("input[data-test=todo-el-dia], [data-test=todo-el-dia] input").HasAttribute("checked"));
        Assert.Empty(_provider.FindAll("input[data-test=hora]"));
    }

    [Fact]
    public void ApagarTodoElDia_MuestraDesdeYHasta()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        Click("seccion-cuando");

        ApagarTodoElDia();

        _provider.WaitForAssertion(() => Assert.NotNull(_provider.Find("input[data-test=hora]")));
        Assert.NotNull(_provider.Find("input[data-test=hora-fin]"));
        Assert.Contains("Desde", _provider.Markup);
        Assert.Contains("Hasta", _provider.Markup);
    }

    [Fact]
    public async Task Guardar_ConDesdeYHasta()
    {
        var tarea = AbrirNuevo(TipoRecordatorio.Importante);
        _provider.Find("input[data-test=titulo]").Change("Fiesta");
        Click("seccion-cuando");
        ApagarTodoElDia();
        _provider.Find("input[data-test=hora]").Change("1800");
        _provider.Find("input[data-test=hora-fin]").Change("2000");

        Click("guardar");

        Assert.True(await tarea);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal((new TimeOnly(18, 0), new TimeOnly(20, 0)), (r.Hora, r.HoraFin));
    }

    [Fact]
    public async Task Guardar_HastaAntesQueDesde_MuestraError()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        _provider.Find("input[data-test=titulo]").Change("Fiesta");
        Click("seccion-cuando");
        ApagarTodoElDia();
        _provider.Find("input[data-test=hora]").Change("20:00");
        _provider.Find("input[data-test=hora-fin]").Change("18:00");
        Click("seccion-cuando");   // se cierra: el error la tiene que volver a abrir

        Click("guardar");

        _provider.WaitForAssertion(() => Assert.Contains("Tiene que ser después de Desde", _provider.Markup));
        Assert.True(Abierta("cuando"));
        Assert.Empty(await _repo.ObtenerTodosAsync());
    }

    [Fact]
    public async Task TodoElDia_BorraDesdeYHasta()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Fiesta", Ahora);
        r.Fecha = new DateOnly(2026, 12, 17);
        r.Hora = new TimeOnly(18, 0);
        r.HoraFin = new TimeOnly(20, 0);
        await _repo.GuardarAsync(r);
        var tarea = AbrirEdicion(r.Id);
        Click("seccion-cuando");

        _provider.Find("input[data-test=todo-el-dia], [data-test=todo-el-dia] input").Change(true);
        Click("guardar");

        Assert.True(await tarea);
        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(((TimeOnly?)null, (TimeOnly?)null), (guardado.Hora, guardado.HoraFin));
    }

    [Fact]
    public void Rutina_SinSwitch()
    {
        _ = AbrirNuevo(TipoRecordatorio.Rutina);
        Click("seccion-cuando");

        Assert.Empty(_provider.FindAll("[data-test=todo-el-dia]"));
        Assert.NotNull(_provider.Find("input[data-test=hora]"));
        Assert.NotNull(_provider.Find("input[data-test=hora-fin]"));
    }

    [Fact]
    public async Task Guardar_ConHoraInvalida_NoGuarda()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        _provider.Find("input[data-test=titulo]").Change("Fiesta");
        Click("seccion-cuando");
        ApagarTodoElDia();
        _provider.Find("input[data-test=hora]").Change("2175");
        Click("seccion-cuando");

        Click("guardar");

        _provider.WaitForAssertion(() => Assert.True(Abierta("cuando")));
        Assert.Empty(await _repo.ObtenerTodosAsync());
    }

    [Fact]
    public async Task Editar_CambiarTipoIdaYVuelta_ElSwitchSigueLaHora()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Leer", Ahora);
        await _repo.GuardarAsync(r);
        _ = AbrirEdicion(r.Id);
        Click("seccion-tipo");
        Click("tipo-Rutina");
        Click("seccion-cuando");
        _provider.Find("input[data-test=hora]").Change("09:00");

        Click("tipo-General");

        Assert.False(_provider.Find("input[data-test=todo-el-dia], [data-test=todo-el-dia] input").HasAttribute("checked"));
        Assert.Equal("09:00", _provider.Find("input[data-test=hora]").GetAttribute("value"));
    }

    // ---- Checklist (tanda D) ----

    private void AgregarItem(string texto)
    {
        var campo = _provider.Find("input[data-test=nuevo-item]");
        campo.Input(texto);
        campo.KeyDown("Enter");
    }

    [Fact]
    public async Task Checklist_AgregarConEnter()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        _provider.Find("input[data-test=titulo]").Change("Cumple");
        Assert.Equal("Sin ítems", _provider.Find("[data-test=seccion-checklist]").TextContent.Contains("Sin ítems") ? "Sin ítems" : "");
        Click("seccion-checklist");

        AgregarItem("Reservar el salón");

        Assert.Equal("Reservar el salón", _provider.Find("input[data-test=item-texto]").GetAttribute("value"));
        Click("guardar");
        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        var r = (await _repo.ObtenerTodosAsync()).Single();
        Assert.Equal(["Reservar el salón"], r.Checklist.Select(i => i.Texto));
    }

    [Fact]
    public async Task Checklist_SubirYBorrar()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Cumple", Ahora);
        r.Checklist = [new ItemChecklist { Texto = "Salón", Hecho = true }, new ItemChecklist { Texto = "Torta" }, new ItemChecklist { Texto = "Globos" }];
        await _repo.GuardarAsync(r);
        _ = AbrirEdicion(r.Id);
        Assert.Contains("1/3", _provider.Find("[data-test=seccion-checklist]").TextContent);
        Click("seccion-checklist");

        _provider.FindAll("[data-test=item-subir]")[1].Click();
        _provider.FindAll("[data-test=item-borrar]")[2].Click();
        Click("guardar");

        _provider.WaitForAssertion(() =>
            Assert.Equal(["Torta", "Salón"], _repo.ObtenerAsync(r.Id).Result!.Checklist.Select(i => i.Texto)));
    }

    [Fact]
    public async Task Checklist_ItemVacio_NoSeGuarda()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Cumple", Ahora);
        r.Checklist = [new ItemChecklist { Texto = "Salón" }];
        await _repo.GuardarAsync(r);
        _ = AbrirEdicion(r.Id);
        Click("seccion-checklist");

        _provider.Find("input[data-test=item-texto]").Change("  ");
        Click("guardar");

        _provider.WaitForAssertion(() => Assert.Empty(_repo.ObtenerAsync(r.Id).Result!.Checklist));
    }

    // Lo escrito en «Agregar un paso» sin apretar Enter también se guarda.
    [Fact]
    public async Task Checklist_PasoSinAgregar_SeGuardaIgual()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        _provider.Find("input[data-test=titulo]").Change("Cumple");
        Click("seccion-checklist");
        _provider.Find("input[data-test=nuevo-item]").Input("Comprar la torta");

        Click("guardar");

        _provider.WaitForAssertion(() =>
            Assert.Equal(["Comprar la torta"], _repo.ObtenerTodosAsync().Result.Single().Checklist.Select(i => i.Texto)));
        await Task.CompletedTask;
    }

    // ---- Tanda E1, punto 1: cambiar el tipo de uno nuevo no borra lo escrito ----

    [Fact]
    public async Task Nuevo_CambiarTipo_ConservaImportanciaElegidaChecklistYEtiquetas()
    {
        var facu = await Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad");
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(Dialogos, TipoRecordatorio.Importante, titulo: "Examen", etiquetas: [facu!.Id]));
        _provider.WaitForElement("input[data-test=titulo]");

        Click("importancia-Urgente");
        var item = _provider.Find("input[data-test=nuevo-item]");
        item.Input("Repasar capítulo 3");
        item.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Click("tipo-General");
        Click("guardar");

        Assert.True(await tarea);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(TipoRecordatorio.General, r.Tipo);
        Assert.Equal(Importancia.Urgente, r.Importancia);
        Assert.Equal("Repasar capítulo 3", Assert.Single(r.Checklist).Texto);
        Assert.Equal([facu.Id], r.Etiquetas);
    }

    [Fact]
    public void Checklist_CadaCasillaSeAnunciaConSuTexto()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        var item = _provider.Find("input[data-test=nuevo-item]");
        item.Input("Comprar la torta");
        item.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        _provider.WaitForAssertion(() =>
            Assert.Contains(_provider.FindAll(".checklist [role=checkbox]"), c => c.GetAttribute("aria-label") == "Hecho: Comprar la torta"));
    }

    [Fact]
    public void Opciones_AnuncianCualEstaElegida()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);
        Assert.Equal("true", _provider.Find("[data-test=importancia-Alta]").GetAttribute("aria-checked"));
        Assert.Equal("false", _provider.Find("[data-test=importancia-Baja]").GetAttribute("aria-checked"));
        Assert.Equal("true", _provider.Find("[data-test=tipo-Importante]").GetAttribute("aria-checked"));
        Assert.Equal("false", _provider.Find("[data-test=tipo-General]").GetAttribute("aria-checked"));
    }

    // ---- Tanda E3, punto 19: varios días ----

    private Recordatorio ViajeGuardado(TimeOnly? hora = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Viaje", new DateTime(2026, 12, 9, 10, 0, 0));
        r.Fecha = new DateOnly(2026, 12, 17);
        r.FechaFin = new DateOnly(2026, 12, 20);
        r.Hora = hora;
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    [Fact]
    public async Task VariosDias_MuestraHastaElYLoConserva()
    {
        var r = ViajeGuardado();
        var tarea = AbrirEdicion(r.Id);

        Assert.NotNull(_provider.Find("[data-test=fecha-fin]"));
        Assert.Contains("17 dic – 20 dic", _provider.Markup);
        Click("guardar");

        Assert.True(await tarea);
        Assert.Equal(new DateOnly(2026, 12, 20), (await _repo.ObtenerAsync(r.Id))!.FechaFin);
    }

    [Fact]
    public async Task VariosDias_AlRepetir_SeBorraElFin()
    {
        var r = ViajeGuardado();
        var tarea = AbrirEdicion(r.Id);

        Click("repeticion-Diaria");
        Assert.Empty(_provider.FindAll("[data-test=fecha-fin]"));
        Click("guardar");

        Assert.True(await tarea);
        Assert.Null((await _repo.ObtenerAsync(r.Id))!.FechaFin);
    }

    [Fact]
    public void ConHora_NoHayHastaEl()
    {
        var r = ViajeGuardado(new TimeOnly(9, 0));
        _ = AbrirEdicion(r.Id);

        Assert.Empty(_provider.FindAll("[data-test=fecha-fin]"));
    }

    // ---- Tanda E4, punto 23: plantillas ----

    [Fact]
    public async Task NuevoDesdePlantilla_LlegaCargado()
    {
        var p = new Plantilla { Nombre = "Gym", Titulo = "Gimnasio", Importancia = Importancia.Alta, Tipo = TipoRecordatorio.General, Checklist = ["Agua"] };
        var tarea = _provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(Dialogos, TipoRecordatorio.Importante, plantilla: p));
        _provider.WaitForElement("input[data-test=titulo]");

        Assert.Equal("Gimnasio", _provider.Find("input[data-test=titulo]").GetAttribute("value"));
        Click("guardar");

        Assert.True(await tarea);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal((TipoRecordatorio.General, Importancia.Alta), (r.Tipo, r.Importancia));
        Assert.Equal("Agua", Assert.Single(r.Checklist).Texto);
    }

    // ---- Tanda E4, punto 24: descripción con formato ----

    [Fact]
    public async Task Descripcion_DesdeElEditor_GuardaFormatoYTexto()
    {
        var tarea = AbrirNuevo(TipoRecordatorio.Importante);
        _provider.Find("input[data-test=titulo]").Change("Banco");
        const string formato = """{"ops":[{"insert":"Llevar "},{"insert":"DNI","attributes":{"bold":true}},{"insert":"\n"}]}""";

        await _provider.InvokeAsync(() => _provider.FindComponent<Acordate.Components.Documento.EditorTexto>().Instance.AlCambiar(formato, "Llevar DNI\n"));
        Click("guardar");

        Assert.True(await tarea);
        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(("Llevar DNI", formato), (r.Descripcion, r.DescripcionFormato));
    }

    [Fact]
    public async Task Descripcion_EnTextoPlano_BorraElFormatoViejo()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", Ahora);
        r.Descripcion = "Llevar DNI";
        r.DescripcionFormato = """{"ops":[{"insert":"Llevar DNI","attributes":{"bold":true}},{"insert":"\n"}]}""";
        await _repo.GuardarAsync(r);
        var tarea = AbrirEdicion(r.Id);

        _provider.Find("[data-test=descripcion]").Change("Llevar pasaporte");
        Click("guardar");

        Assert.True(await tarea);
        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(("Llevar pasaporte", (string?)null), (guardado.Descripcion, guardado.DescripcionFormato));
    }

    [Fact]
    public async Task CambiarTipoAlCrear_ConservaElFormatoDeLaDescripcion()
    {
        var tarea = AbrirNuevo(TipoRecordatorio.General);
        _provider.Find("input[data-test=titulo]").Change("Banco");
        const string formato = """{"ops":[{"insert":"DNI","attributes":{"bold":true}},{"insert":"\n"}]}""";
        await _provider.InvokeAsync(() => _provider.FindComponent<Acordate.Components.Documento.EditorTexto>().Instance.AlCambiar(formato, "DNI\n"));

        Click("tipo-Importante");
        Click("guardar");

        Assert.True(await tarea);
        Assert.Equal(formato, Assert.Single(await _repo.ObtenerTodosAsync()).DescripcionFormato);
    }

    [Fact]
    public async Task Nuevo_ConImportanciaPedida_CambiarElTipoLaConserva()
    {
        // Tanda F2: la importancia que llega del filtro cuenta como elegida, aunque coincida con la del tipo.
        // General arranca en Baja: el filtro pide Baja, y al pasar a Importante tiene que seguir en Baja.
        _ = _provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(Dialogos, TipoRecordatorio.General, importancia: Importancia.Baja));
        _provider.WaitForElement("input[data-test=titulo]");

        Click("tipo-Importante");

        Assert.Equal("true", _provider.Find("[data-test=importancia-Baja]").GetAttribute("aria-checked"));
        await Task.CompletedTask;
    }

    // ---- Constancia: «Mostrar racha en el Inicio» ----

    private IElement? SwitchRacha() => _provider.FindAll("input[data-test=racha-inicio], [data-test=racha-inicio] input").FirstOrDefault();

    [Fact]
    public async Task Dialogo_Rutina_TieneInterruptorRachaEnInicio()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Gimnasio", Ahora);   // las rutinas nuevas piden hora: se edita una que ya la tiene
        r.Hora = new TimeOnly(19, 0);
        await _repo.GuardarAsync(r);
        _ = AbrirEdicion(r.Id);

        SwitchRacha()!.Change(true);
        Click("guardar");

        _provider.WaitForAssertion(() => Assert.True(_repo.ObtenerAsync(r.Id).GetAwaiter().GetResult()!.RachaEnInicio));
    }

    [Fact]
    public void Dialogo_NoRutina_NoLoTiene()
    {
        _ = AbrirNuevo(TipoRecordatorio.Importante);

        Assert.Null(SwitchRacha());
    }

    [Fact]
    public async Task Checklist_TildarConCheckRedondo()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Cumple", Ahora);
        r.Checklist = [new ItemChecklist { Texto = "Salón" }];
        await _repo.GuardarAsync(r);
        _ = AbrirEdicion(r.Id);
        Click("seccion-checklist");

        _provider.Find("[data-test=item-hecho][role=checkbox]").Click();
        Click("guardar");

        _provider.WaitForAssertion(() => Assert.True(_repo.ObtenerAsync(r.Id).Result!.Checklist[0].Hecho));
    }
}
