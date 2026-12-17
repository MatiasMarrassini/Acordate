using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Components.Recordatorios;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;
using RecordatoriosPage = Acordate.Pages.Recordatorios;

namespace Acordate.Tests.Components;

public class RutinasYArchivoTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);
    private static readonly DateOnly Hoy = new(2026, 12, 9);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public RutinasYArchivoTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private Recordatorio Rutina(string titulo, Repeticion repeticion)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, titulo, Ahora);
        r.Hora = new TimeOnly(8, 0);
        r.Repeticion = repeticion;
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    private Recordatorio Archivado(string titulo, string? avance = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, titulo, Ahora);
        r.Estado = EstadoTablero.Finalizado;
        r.FinalizadoEn = new DateTime(2026, 11, 20);
        r.Archivado = true;
        if (avance is not null) r.Historial.Add(new Avance { Fecha = Ahora, Texto = avance });
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    [Fact]
    public void Rutinas_TildarHoy_GuardaElDiaYTacha()
    {
        var r = Rutina("Sacar la basura", new Repeticion(FrecuenciaRepeticion.Diaria));
        var cut = Render<ListaRutinas>();

        var check = cut.Find($"[data-test=hecha-{r.Id}]");
        Assert.Contains("check-hecho", check.ClassList);
        check.Click();

        cut.WaitForAssertion(() => Assert.Contains("hecha", cut.Find($"[data-rutina='{r.Id}'] .rutina-titulo").ClassName));
        Assert.Contains(Hoy, r.DiasCompletados);
    }

    [Fact]
    public void Rutinas_ResumenDeRepeticion()
    {
        Rutina("Gimnasio", new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]));
        var mensual = Rutina("Pagar alquiler", new Repeticion(FrecuenciaRepeticion.Mensual));
        mensual.Fecha = new DateOnly(2026, 12, 5);

        var cut = Render<ListaRutinas>();

        var resumenes = cut.FindAll(".resumen").Select(e => e.TextContent.Trim()).ToList();
        Assert.Contains("Lun, Mié, Vie", resumenes);
        Assert.Contains("Todos los meses, día 5", resumenes);
    }

    [Fact]
    public void Rutinas_Vacio_MuestraInvitacion()
    {
        var cut = Render<ListaRutinas>();

        Assert.Contains("Todavía no tenés rutinas", cut.Markup);
    }

    [Fact]
    public void Archivo_BuscarFiltra()
    {
        Archivado("Compras", "comida del perro");
        Archivado("Banco");
        var cut = Render<VistaArchivo>();
        Assert.Equal(2, cut.FindAll("[data-archivado]").Count);

        cut.Find("input[data-test=buscar-archivo]").Input("perro");

        cut.WaitForAssertion(() => Assert.Equal("Compras", cut.Find("[data-archivado] .archivo-titulo").TextContent.Trim()));
        Assert.Single(cut.FindAll("[data-archivado]"));
    }

    [Fact]
    public void Archivo_Restaurar_LaSacaDeLaLista()
    {
        var r = Archivado("Compras");
        var cut = Render<VistaArchivo>();

        cut.Find($"[data-test=restaurar-{r.Id}]").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-archivado]")));
        Assert.False(r.Archivado);
    }

    [Fact]
    public async Task Archivo_BorrarConfirmado_LaEliminaDelRepo()
    {
        var r = Archivado("Compras");
        var cut = Render<VistaArchivo>();

        var avisos = Render<MudSnackbarProvider>();
        cut.Find($"[data-test=borrar-{r.Id}]").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-archivado]")));
        Assert.Null(await _repo.ObtenerAsync(r.Id));

        avisos.WaitForAssertion(() => avisos.FindAll("button").Single(b => b.TextContent.Contains("Deshacer")).Click());

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-archivado]")));
        Assert.True((await _repo.ObtenerAsync(r.Id))!.Archivado);
    }

    [Fact]
    public void Pagina_AbrirDesdeNotificacion_YNavegarAOtraPagina_NoVuelveARecordatorios()
    {
        var r = Archivado("Comida perro");
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo($"recordatorios?abrir={r.Id}");
        Render<RecordatoriosPage>();
        _dialogos.WaitForElement("[data-test=ver-recordatorio]");

        nav.NavigateTo("configuracion");

        _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll(".mud-dialog")));
        Assert.EndsWith("/configuracion", nav.Uri);
    }

    [Fact]
    public void Pagina_ConVistaArchivo_ArrancaEnElArchivo()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("recordatorios?vista=archivo");

        var cut = Render<RecordatoriosPage>();

        Assert.NotNull(cut.Find("input[data-test=buscar-archivo]"));
    }

    // ---- Filtro por etiqueta ----

    [Fact]
    public void Recordatorios_FiltroEtiqueta_FiltraTableroYRutinas()
    {
        var facu = Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad").GetAwaiter().GetResult()!;
        var examen = RecordatorioFactory.Crear(TipoRecordatorio.General, "Examen", Ahora);
        examen.Etiquetas = [facu.Id];
        _repo.GuardarAsync(examen).GetAwaiter().GetResult();
        _repo.GuardarAsync(RecordatorioFactory.Crear(TipoRecordatorio.General, "Banco", Ahora)).GetAwaiter().GetResult();
        var clases = Rutina("Clases", new Repeticion(FrecuenciaRepeticion.Diaria));
        clases.Etiquetas = [facu.Id];
        _repo.GuardarAsync(clases).GetAwaiter().GetResult();
        Rutina("Regar", new Repeticion(FrecuenciaRepeticion.Diaria));
        var cut = Render<RecordatoriosPage>();
        Assert.Contains("Banco", cut.Markup);

        FiltroUi.Tildar(cut, "Facultad");

        cut.WaitForAssertion(() => Assert.DoesNotContain("Banco", cut.Markup));
        Assert.Contains("Examen", cut.Markup);
        Assert.Contains("Clases", cut.Markup);
        Assert.DoesNotContain("Regar", cut.Markup);

        FiltroUi.Tildar(cut, "Facultad");
        Assert.Contains("Regar", cut.Markup);
    }

    [Fact]
    public void Recordatorios_SinEtiquetas_ElFiltroNoTieneSeccionDeEtiquetas()
    {
        // Tanda F2: «Filtros» aparece siempre (importancia y fecha); las etiquetas, solo si hay.
        var cut = Render<RecordatoriosPage>();

        cut.Find("[data-test=abrir-filtro-etiquetas]").Click();

        Assert.Empty(cut.FindAll("input[data-test^=filtro-tag-]"));
        Assert.NotNull(cut.Find("[data-test=filtro-importancia-Alta]"));
    }

    [Fact]
    public void Recordatorios_ConFiltro_ElNuevoLlevaElTag()
    {
        var facu = Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad").GetAwaiter().GetResult()!;
        var cut = Render<RecordatoriosPage>();
        FiltroUi.Tildar(cut, "Facultad");

        cut.Find("[data-test=nuevo]").Click();

        _dialogos.WaitForElement("[data-test=chip-Facultad]");
    }

    // ---- Rachas (tanda D) ----

    private Recordatorio RutinaConRacha(params int[] diasDeDiciembre)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Leer", Ahora);
        r.Hora = new TimeOnly(8, 0);
        r.Fecha = new DateOnly(2026, 12, 1);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        foreach (var d in diasDeDiciembre) r.DiasCompletados.Add(new DateOnly(2026, 12, d));
        _repo.GuardarAsync(r).GetAwaiter().GetResult();
        return r;
    }

    [Fact]
    public void Rutinas_ConRacha_MuestraFueguito()
    {
        var r = RutinaConRacha(6, 7, 8);
        var cut = Render<ListaRutinas>();

        cut.WaitForAssertion(() =>
        {
            var racha = cut.Find($"[data-test=racha-{r.Id}]");
            Assert.Equal("🔥 3", racha.TextContent.Trim());
            Assert.Equal("Racha: 3 seguidas", racha.GetAttribute("aria-label"));
        });
    }

    [Fact]
    public void Rutinas_RachaDeUno_NoMuestraNada()
    {
        var r = RutinaConRacha(8);
        var cut = Render<ListaRutinas>();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll($"[data-rutina='{r.Id}']")));
        Assert.Empty(cut.FindAll($"[data-test=racha-{r.Id}]"));
    }

    [Fact]
    public void RutinaDeHoy_ConRacha_MuestraFueguito()
    {
        var r = RutinaConRacha(6, 7, 8);
        var cut = Render<Acordate.Components.Inicio.PanelRutinaHoy>(p => p.Add(c => c.Recordatorios, [r]).Add(c => c.Hoy, Hoy));

        Assert.Equal("🔥 3", cut.Find($"[data-test=racha-{r.Id}]").TextContent.Trim());
    }

    // ---- Tanda E2, punto 16: varias etiquetas ----

    [Fact]
    public void Recordatorios_VariasEtiquetas_CualquieraOTodas()
    {
        var tags = Services.GetRequiredService<EtiquetasService>();
        var facu = tags.ObtenerOCrearAsync("Facultad").GetAwaiter().GetResult()!;
        var urgente = tags.ObtenerOCrearAsync("Urgente").GetAwaiter().GetResult()!;
        void Card(string titulo, params Guid[] etiquetas)
        {
            var r = RecordatorioFactory.Crear(TipoRecordatorio.General, titulo, Ahora);
            r.Etiquetas = [.. etiquetas];
            _repo.GuardarAsync(r).GetAwaiter().GetResult();
        }
        Card("Examen", facu.Id, urgente.Id);
        Card("Apuntes", facu.Id);
        Card("Banco", urgente.Id);
        Card("Regar");
        var cut = Render<RecordatoriosPage>();

        FiltroUi.Tildar(cut, "Facultad");
        FiltroUi.Tildar(cut, "Urgente");

        cut.WaitForAssertion(() => Assert.DoesNotContain("Regar", cut.Markup));
        Assert.Contains("Apuntes", cut.Markup);
        Assert.Contains("Banco", cut.Markup);

        FiltroUi.Modo(cut, "todas");

        cut.WaitForAssertion(() => Assert.DoesNotContain("Apuntes", cut.Markup));
        Assert.DoesNotContain("Banco", cut.Markup);
        Assert.Contains("Examen", cut.Markup);
        Assert.Equal("Filtros (1) ▾", cut.Find("[data-test=abrir-filtro-etiquetas]").TextContent.Trim());
    }

    [Fact]
    public void Recordatorios_ConVariasEnElFiltro_ElNuevoLlevaTodas()
    {
        var tags = Services.GetRequiredService<EtiquetasService>();
        tags.ObtenerOCrearAsync("Facultad").GetAwaiter().GetResult();
        tags.ObtenerOCrearAsync("Urgente").GetAwaiter().GetResult();
        var cut = Render<RecordatoriosPage>();
        FiltroUi.Tildar(cut, "Facultad");
        FiltroUi.Tildar(cut, "Urgente");

        cut.Find("[data-test=nuevo]").Click();

        _dialogos.WaitForElement("[data-test=chip-Facultad]");
        Assert.NotNull(_dialogos.Find("[data-test=chip-Urgente]"));
    }

    [Fact]
    public void Recordatorios_ConVariasImportancias_ElNuevoLlevaLaMasAlta()
    {
        var cut = Render<RecordatoriosPage>();
        cut.Find("[data-test=abrir-filtro-etiquetas]").Click();
        cut.Find("[data-test=filtro-importancia-Media]").Click();
        cut.Find("[data-test=filtro-importancia-Urgente]").Click();

        cut.Find("[data-test=nuevo]").Click();

        _dialogos.WaitForAssertion(() =>
            Assert.Equal("true", _dialogos.Find("[data-test=importancia-Urgente]").GetAttribute("aria-checked")));
    }

    [Fact]
    public void Recordatorios_ConFiltro_LaNuevaRutinaLlevaLaEtiquetaYLaImportancia()
    {
        var tags = Services.GetRequiredService<EtiquetasService>();
        tags.ObtenerOCrearAsync("Facultad").GetAwaiter().GetResult();
        var cut = Render<RecordatoriosPage>();
        FiltroUi.Tildar(cut, "Facultad");
        cut.Find("[data-test=filtro-importancia-Baja]").Click();

        cut.Find("[data-test=nueva-rutina]").Click();

        _dialogos.WaitForElement("[data-test=chip-Facultad]");
        Assert.Equal("true", _dialogos.Find("[data-test=importancia-Baja]").GetAttribute("aria-checked"));
    }

    // ---- Tanda E3, punto 22 ----

    [Fact]
    public void Rutinas_MuestranSuResumen()
    {
        RutinaConRacha(7, 8);
        var cut = Render<RecordatoriosPage>();


        Assert.Contains("Esta semana", cut.Find("[data-test=resumen-rutina]").TextContent);
    }

    // ---- Tanda E4, punto 23 ----

    [Fact]
    public void Tablero_DesdePlantilla()
    {
        var cfg = Services.GetRequiredService<ConfiguracionService>();
        cfg.ActualizarAsync(c => c with { Plantillas = [new Plantilla { Nombre = "Gym", Titulo = "Gimnasio", Tipo = TipoRecordatorio.General }] }).GetAwaiter().GetResult();
        var cut = Render<RecordatoriosPage>();

        cut.Find("[data-test=desde-plantilla] button").Click();
        cut.WaitForElement("[data-test=usar-plantilla-Gym]").Click();

        _dialogos.WaitForAssertion(() => Assert.Equal("Gimnasio", _dialogos.Find("input[data-test=titulo]").GetAttribute("value")));
    }

    [Fact]
    public void Tablero_SinPlantillas_NoHayMenu()
    {
        var cut = Render<RecordatoriosPage>();
        Assert.Empty(cut.FindAll("[data-test=desde-plantilla]"));
    }

    // ---- Tanda F2 ----

    [Fact]
    public void Pagina_PorDefecto_MuestraTableroYRutinasJuntos()
    {
        _repo.GuardarAsync(RecordatorioFactory.Crear(TipoRecordatorio.General, "Banco", Ahora)).GetAwaiter().GetResult();
        Rutina("Regar", new Repeticion(FrecuenciaRepeticion.Diaria));

        var cut = Render<RecordatoriosPage>();

        Assert.Contains("Banco", cut.Find("[data-columna=Pendiente]").TextContent);
        Assert.Contains("Regar", cut.Find("[data-test=seccion-rutinas]").TextContent);
        Assert.Empty(cut.FindAll("[data-test=vista-rutinas]"));
    }

    [Fact]
    public void Filtros_PorImportancia()
    {
        var alta = RecordatorioFactory.Crear(TipoRecordatorio.General, "Pagar la luz", Ahora);
        alta.Importancia = Importancia.Alta;
        _repo.GuardarAsync(alta).GetAwaiter().GetResult();
        var baja = RecordatorioFactory.Crear(TipoRecordatorio.General, "Ordenar fotos", Ahora);
        baja.Importancia = Importancia.Baja;
        _repo.GuardarAsync(baja).GetAwaiter().GetResult();
        var cut = Render<RecordatoriosPage>();

        cut.Find("[data-test=abrir-filtro-etiquetas]").Click();
        cut.Find("[data-test=filtro-importancia-Alta]").Click();

        cut.WaitForAssertion(() => Assert.DoesNotContain("Ordenar fotos", cut.Markup));
        Assert.Contains("Pagar la luz", cut.Markup);
        Assert.Contains("1", cut.Find("[data-test=abrir-filtro-etiquetas]").TextContent);
    }

    [Fact]
    public void Filtros_SinEtiquetas_IgualSeVen()
    {
        var cut = Render<RecordatoriosPage>();

        Assert.NotNull(cut.Find("[data-test=abrir-filtro-etiquetas]"));
    }

    [Fact]
    public void Filtros_Vencidos()
    {
        var vencido = RecordatorioFactory.Crear(TipoRecordatorio.General, "Renovar DNI", Ahora);
        vencido.Fecha = DateOnly.FromDateTime(Ahora).AddDays(-3);
        _repo.GuardarAsync(vencido).GetAwaiter().GetResult();
        _repo.GuardarAsync(RecordatorioFactory.Crear(TipoRecordatorio.General, "Sin apuro", Ahora)).GetAwaiter().GetResult();
        var cut = Render<RecordatoriosPage>();

        cut.Find("[data-test=abrir-filtro-etiquetas]").Click();
        cut.Find("[data-test=filtro-fecha-Vencidos]").Click();

        cut.WaitForAssertion(() => Assert.DoesNotContain("Sin apuro", cut.Markup));
        Assert.Contains("Renovar DNI", cut.Markup);
    }
}
