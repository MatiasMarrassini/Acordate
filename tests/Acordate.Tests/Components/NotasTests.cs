using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Acordate.Components.Notas;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class NotasTests : MudBunitContext
{
    private readonly RepositorioEnMemoria<Nota> _repo = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly NotasService _svc;
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public NotasTests()
    {
        _svc = new NotasService(_repo, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(_svc);
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private Nota Guardar(string titulo, string cuerpo = "", bool fijada = false, string? color = null, int diasAtras = 1)
    {
        var fecha = new DateTime(2026, 12, 9, 10, 0, 0).AddDays(-diasAtras);
        var n = new Nota { Id = Guid.NewGuid(), Titulo = titulo, Cuerpo = cuerpo, Fijada = fijada, Color = color, CreadoEn = fecha, ActualizadoEn = fecha };
        _repo.GuardarAsync(n).GetAwaiter().GetResult();
        return n;
    }

    // ---- TarjetaNota ----

    [Fact]
    public void Tarjeta_MuestraViñetasYTitulo()
    {
        var n = Guardar("Películas", "- Uncharted\n- La La Land");
        var cut = Render<TarjetaNota>(p => p.Add(x => x.Nota, n));
        Assert.Equal(2, cut.FindAll(".vineta").Count);
        Assert.Equal("Películas", cut.Find(".nota-titulo").TextContent.Trim());
    }

    [Fact]
    public void Tarjeta_ColorConocido_AplicaClase_DesconocidoNo()
    {
        var verde = Render<TarjetaNota>(p => p.Add(x => x.Nota, Guardar("A", color: "verde")));
        Assert.Contains("color-verde", verde.Find("article").ClassList);
        var raro = Render<TarjetaNota>(p => p.Add(x => x.Nota, Guardar("B", color: "fucsia")));
        Assert.DoesNotContain(raro.Find("article").ClassList, c => c.StartsWith("color-"));
    }

    [Fact]
    public void Tarjeta_Fijar_NoAbre()
    {
        var n = Guardar("A");
        int abrir = 0, fijar = 0;
        var cut = Render<TarjetaNota>(p => p.Add(x => x.Nota, n)
            .Add(x => x.AlAbrir, () => abrir++)
            .Add(x => x.AlFijar, () => fijar++));
        cut.Find($"[data-test=fijar-{n.Id}]").Click();
        Assert.Equal((0, 1), (abrir, fijar));
    }

    // ---- EditorNota ----

    private void AbrirNueva() =>
        _ = _dialogos.InvokeAsync(() => AbrirNota.NuevaAsync(Services.GetRequiredService<IDialogService>()));

    private void AbrirExistente(Guid id) =>
        _ = _dialogos.InvokeAsync(() => AbrirNota.EditarAsync(Services.GetRequiredService<IDialogService>(), id));

    /// <summary>Lo que hace Quill al escribir: avisa el documento nuevo y su texto plano.</summary>
    private void EscribirCuerpo(string formato, string texto)
    {
        En("cuerpo-nota");
        var editor = _dialogos.FindComponent<EditorNota>();
        editor.InvokeAsync(() => editor.Instance.AlCambiar(formato, texto));
    }

    private AngleSharp.Dom.IElement En(string dataTest) => _dialogos.WaitForElement($"[data-test={dataTest}]");

    private IReadOnlyList<Nota> Repo() => _repo.ObtenerTodosAsync().GetAwaiter().GetResult();

    private void SinDialogo() => _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll(".mud-dialog")));

    [Fact]
    public void Editor_Nueva_CerrarSinEscribir_NoGuarda()
    {
        AbrirNueva();
        En("listo").Click();
        SinDialogo();
        Assert.Empty(Repo());
    }

    [Fact]
    public void Editor_EscribirYEsperarLaPausa_Guarda()
    {
        AbrirNueva();
        En("titulo-nota").Input("Películas");
        Assert.Empty(Repo());

        _tiempo.Advance(EditorNota.Pausa);

        _dialogos.WaitForAssertion(() => Assert.Equal("Películas", Assert.Single(Repo()).Titulo));
        Assert.Single(_dialogos.FindAll(".mud-dialog"));
    }

    [Fact]
    public void Editor_EscribirYCerrarEnseguida_Guarda()
    {
        AbrirNueva();
        EscribirCuerpo(DocumentoNota.DesdeTextoPlano("- Uncharted"), "Uncharted\n");
        En("listo").Click();
        SinDialogo();
        var guardada = Assert.Single(Repo());
        Assert.Equal("Uncharted", guardada.Cuerpo);
        Assert.Equal(TipoLinea.Vineta, Assert.Single(DocumentoNota.Leer(guardada)).Tipo);
    }

    [Fact]
    public void Editor_EscribirYCerrarConLaX_Guarda()
    {
        AbrirNueva();
        En("titulo-nota").Input("Ideas regalos");
        _dialogos.Find(".mud-dialog .mud-button-close").Click();
        SinDialogo();
        _dialogos.WaitForAssertion(() => Assert.Equal("Ideas regalos", Assert.Single(Repo()).Titulo));
    }

    [Fact]
    public void Editor_BorrarTodoElTexto_EliminaLaNota()
    {
        var n = Guardar("Ideas", "- Libro");
        AbrirExistente(n.Id);
        En("titulo-nota").Input("");
        EscribirCuerpo("""{"ops":[{"insert":"\n"}]}""", "\n");
        En("listo").Click();
        SinDialogo();
        Assert.Empty(Repo());
    }

    [Fact]
    public void Editor_ColorYFijar_SeGuardan()
    {
        var n = Guardar("Ideas");
        AbrirExistente(n.Id);
        En("color-azul").Click();
        En("fijar-nota").Click();
        En("listo").Click();
        SinDialogo();
        var g = Assert.Single(Repo());
        Assert.Equal(("azul", true), (g.Color, g.Fijada));
    }

    // ---- Página ----

    private IRenderedComponent<Acordate.Pages.Notas> Pagina() => Render<Acordate.Pages.Notas>();

    [Fact]
    public void Pagina_SinNotas_MuestraInvitacion()
    {
        var cut = Pagina();
        cut.WaitForAssertion(() => Assert.Contains("Todavía no tenés notas", cut.Markup));
        Assert.Empty(cut.FindAll("[data-nota]"));
    }

    [Fact]
    public void Pagina_ConFijadas_SeccionesFijadasYOtras()
    {
        var fijada = Guardar("Películas", fijada: true, diasAtras: 5);
        Guardar("Ideas regalos");
        var cut = Pagina();
        cut.WaitForAssertion(() => Assert.Equal(["Fijadas", "Otras"], cut.FindAll("h2").Select(h => h.TextContent.Trim())));
        Assert.Equal(fijada.Id.ToString(), cut.Find("section [data-nota]").GetAttribute("data-nota"));
    }

    [Fact]
    public void Pagina_Buscar_FiltraYSinResultados()
    {
        Guardar("Películas", "- Uncharted");
        Guardar("Ideas regalos");
        var cut = Pagina();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-nota]").Count));

        cut.Find("[data-test=buscar-notas]").Input("pelicula");
        Assert.Single(cut.FindAll("[data-nota]"));

        cut.Find("[data-test=buscar-notas]").Input("zzz");
        Assert.Empty(cut.FindAll("[data-nota]"));
        Assert.Contains("No hay notas que coincidan.", cut.Markup);
    }

    [Fact]
    public void Pagina_NuevaNota_AlGuardar_ApareceEnLaGrilla()
    {
        var cut = Pagina();
        cut.Find("[data-test=nueva-nota]").Click();
        En("titulo-nota").Input("Películas");
        En("listo").Click();
        cut.WaitForAssertion(() => Assert.Contains("Películas", cut.Find("[data-nota]").TextContent));
    }

    [Fact]
    public void Pagina_FijarDesdeLaTarjeta_LaSubeAFijadas()
    {
        Guardar("Películas");
        var ideas = Guardar("Ideas regalos", diasAtras: 3);
        var cut = Pagina();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-nota]").Count));

        cut.Find($"[data-test=fijar-{ideas.Id}]").Click();

        cut.WaitForAssertion(() => Assert.Equal(["Fijadas", "Otras"], cut.FindAll("h2").Select(h => h.TextContent.Trim())));
        Assert.Equal(ideas.Id.ToString(), cut.Find("section [data-nota]").GetAttribute("data-nota"));
    }

    // ---- Tanda B: editor con formato (Quill) ----

    [Fact]
    public void Editor_NotaVieja_PasaElDeltaConvertido()
    {
        var modulo = JSInterop.SetupModule("./js/acordate-editor.js");
        modulo.Mode = JSRuntimeMode.Loose;
        var n = Guardar("Ideas", "Libros\n- Uncharted");

        AbrirExistente(n.Id);

        _dialogos.WaitForAssertion(() =>
            Assert.Equal(DocumentoNota.DesdeTextoPlano("Libros\n- Uncharted"), Assert.Single(modulo.Invocations["crear"]).Arguments[1]));
    }

    [Fact]
    public void AlCambiar_LuegoCerrar_GuardaFormatoYTexto()
    {
        const string formato = """{"ops":[{"insert":"Leche"},{"insert":"\n","attributes":{"list":"unchecked"}}]}""";
        AbrirNueva();

        EscribirCuerpo(formato, "Leche\n");
        _dialogos.Find(".mud-dialog .mud-button-close").Click();
        SinDialogo();

        var guardada = Assert.Single(Repo());
        Assert.Equal(formato, guardada.Formato);
        Assert.Equal("Leche", guardada.Cuerpo);
    }

    [Fact]
    public void Editor_AlCerrar_DestruyeQuill()
    {
        var modulo = JSInterop.SetupModule("./js/acordate-editor.js");
        modulo.Mode = JSRuntimeMode.Loose;
        AbrirNueva();
        _dialogos.WaitForAssertion(() => Assert.Single(modulo.Invocations["crear"]));

        En("listo").Click();
        SinDialogo();

        _dialogos.WaitForAssertion(() => Assert.Single(modulo.Invocations["destruir"]));
    }

    [Fact]
    public void Editor_SiQuillNoCarga_QuedaElTextoPlano()
    {
        var modulo = JSInterop.SetupModule("./js/acordate-editor.js");
        modulo.Mode = JSRuntimeMode.Loose;
        modulo.SetupVoid("crear", _ => true).SetException(new JSException("No se pudo cargar el editor"));
        var n = Guardar("Ideas", "- Libro");

        AbrirExistente(n.Id);

        var texto = _dialogos.WaitForElement("textarea[data-test=cuerpo-plano]");
        Assert.Equal("- Libro", texto.GetAttribute("value") ?? texto.TextContent);
        Assert.Contains("No se pudo cargar el editor con formato", _dialogos.Markup);
        texto.Input("- Libro\n- Viaje");
        En("listo").Click();
        SinDialogo();
        Assert.Equal("- Libro\n- Viaje", Assert.Single(Repo()).Cuerpo);
    }

    // ---- Tags ----

    [Fact]
    public async Task Nota_GuardaEtiquetas()
    {
        var n = Guardar("Capítulo 3");
        AbrirExistente(n.Id);
        _dialogos.WaitForElement("[data-test=agregar-etiqueta]").Click();
        var campo = _dialogos.Find("input[data-test=nueva-etiqueta]");
        campo.Input("Facultad");
        campo.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        _dialogos.WaitForElement("[data-test=chip-Facultad]");

        _dialogos.Find("[data-test=listo]").Click();

        var facu = Services.GetRequiredService<EtiquetasService>().Buscar("facultad");
        _dialogos.WaitForAssertion(() => Assert.Equal([facu!.Id], _repo.ObtenerAsync(n.Id).Result!.Etiquetas));
        await Task.CompletedTask;
    }

    [Fact]
    public void Notas_FiltroEtiqueta()
    {
        var facu = Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad").GetAwaiter().GetResult()!;
        var cap = Guardar("Capítulo 3");
        cap.Etiquetas = [facu.Id];
        _repo.GuardarAsync(cap).GetAwaiter().GetResult();
        Guardar("Recetas");
        var cut = Pagina();

        FiltroUi.Tildar(cut, "Facultad");

        cut.WaitForAssertion(() => Assert.DoesNotContain("Recetas", cut.Markup));
        Assert.Contains("Capítulo 3", cut.Markup);
    }

    [Fact]
    public void Notas_ConFiltro_LaNuevaLlevaElTag()
    {
        var facu = Services.GetRequiredService<EtiquetasService>().ObtenerOCrearAsync("Facultad").GetAwaiter().GetResult()!;
        Guardar("Capítulo 3");
        var cut = Pagina();
        FiltroUi.Tildar(cut, "Facultad");

        cut.Find("[data-test=nueva-nota]").Click();

        _dialogos.WaitForElement("[data-test=chip-Facultad]");
    }

    [Fact]
    public void Editor_Colores_SonUnGrupoDeOpciones()
    {
        var n = Guardar("Ideas");
        AbrirExistente(n.Id);
        En("color-azul").Click();

        Assert.Equal("radiogroup", _dialogos.Find(".colores").GetAttribute("role"));
        var azul = En("color-azul");
        Assert.Equal(("radio", "true", "azul"), (azul.GetAttribute("role"), azul.GetAttribute("aria-checked"), azul.GetAttribute("aria-label")));
        Assert.Equal("false", En("color-ninguno").GetAttribute("aria-checked"));
    }

    // ---- Tanda E3, punto 20: deshacer ----

    [Fact]
    public async Task Nota_Borrar_SinConfirmar_YSePuedeDeshacer()
    {
        var avisos = Render<MudSnackbarProvider>();
        var n = Guardar("Recetas", "harina");
        AbrirExistente(n.Id);

        _dialogos.WaitForElement("[data-test=borrar-nota]").Click();

        _dialogos.WaitForAssertion(() => Assert.Null(_repo.ObtenerAsync(n.Id).Result));
        avisos.WaitForAssertion(() => avisos.FindAll("button").Single(b => b.TextContent.Contains("Deshacer")).Click());

        avisos.WaitForAssertion(() => Assert.NotNull(_repo.ObtenerAsync(n.Id).Result));
        Assert.Equal("Recetas", (await _repo.ObtenerAsync(n.Id))!.Titulo);
    }

    // ---- Tanda E4, punto 24 ----

    [Fact]
    public async Task ImagenPesada_SeAvisa()
    {
        var avisos = Render<MudSnackbarProvider>();
        var n = Guardar("Recetas", "harina");
        AbrirExistente(n.Id);
        var editor = _dialogos.FindComponent<Acordate.Components.Notas.EditorNota>();

        await _dialogos.InvokeAsync(() => editor.Instance.AlAvisar("La imagen es muy pesada"));

        avisos.WaitForAssertion(() => Assert.Contains("La imagen es muy pesada", avisos.Markup));
    }
}
