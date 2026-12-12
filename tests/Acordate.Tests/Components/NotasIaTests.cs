using Acordate.Components.Notas;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Services.Ia;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

/// <summary>Tanda C1: «Mejorar con IA» en el editor de notas.</summary>
public class NotasIaTests : MudBunitContext
{
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
    private readonly ClienteIaFalso _cliente = new() { Respuesta = "Texto mejorado" };
    private readonly IaService _ia;
    private readonly BunitJSModuleInterop _modulo;
    private readonly IRenderedComponent<MudDialogProvider> _dialogos;

    public NotasIaTests()
    {
        _tiempo.SetLocalTimeZone(TimeZoneInfo.Utc);
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        _ia = new IaService(new AlmacenIaEnMemoria(), _ => _cliente);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(_ia);
        Services.AddSingleton(new NotasService(_notas, _tiempo));
        Services.AddSingleton(new RecordatoriosService(new RepositorioEnMemoria<Recordatorio>(), cfg, _tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(_tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, _tiempo));
        _modulo = JSInterop.SetupModule("./js/acordate-editor.js");
        _modulo.Setup<bool>("aplicarIa", _ => true).SetResult(true);
        Render<MudPopoverProvider>();
        _dialogos = Render<MudDialogProvider>();
    }

    private void Conectar(bool mejorarNotas = true)
    {
        _ia.ProbarYGuardarAsync(new ConexionIa { Proveedor = ProveedorIa.Gemini, Clave = "k", Modelo = "m" }).GetAwaiter().GetResult();
        if (!mejorarNotas) _ia.GuardarUsosAsync(false).GetAwaiter().GetResult();
        _cliente.Llamadas.Clear();
    }

    private IRenderedComponent<EditorNota> Abrir(string cuerpo = "hola mundo")
    {
        var n = new Nota { Id = Guid.NewGuid(), Titulo = "N", Cuerpo = cuerpo, CreadoEn = _tiempo.GetLocalNow().DateTime, ActualizadoEn = _tiempo.GetLocalNow().DateTime };
        _notas.GuardarAsync(n).GetAwaiter().GetResult();
        _ = _dialogos.InvokeAsync(() => AbrirNota.EditarAsync(Services.GetRequiredService<IDialogService>(), n.Id));
        _dialogos.WaitForElement("[data-test=cuerpo-nota]");
        _dialogos.WaitForAssertion(() => Assert.NotEmpty(_modulo.Invocations["crear"]));
        return _dialogos.FindComponent<EditorNota>();
    }

    private void Mejorar(IRenderedComponent<EditorNota> editor, string texto = "hola mundo", bool seleccion = true) =>
        _ = editor.InvokeAsync(() => editor.Instance.AlMejorarConIa(texto, seleccion));

    [Fact]
    public void SinIa_NoPasaConIaAlEditor()
    {
        Abrir();

        Assert.Equal(false, _modulo.Invocations["crear"].Last().Arguments[3]);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ConIa_PasaConIaSegunElUso(bool uso, bool esperado)
    {
        Conectar(uso);

        Abrir();

        Assert.Equal(esperado, _modulo.Invocations["crear"].Last().Arguments[3]);
    }

    [Fact]
    public void MejorarConIa_MuestraMenuDeAcciones()
    {
        Conectar();
        var editor = Abrir();

        Mejorar(editor);

        _dialogos.WaitForElement("[data-test=panel-ia]");
        foreach (var a in new[] { "corregir", "aclarar", "resumir", "lista" })
            Assert.NotNull(_dialogos.Find($"[data-test=ia-accion-{a}]"));
        Assert.Empty(_cliente.Llamadas);
    }

    [Fact]
    public void ElegirAccion_MuestraVistaPrevia_YMandaSoloElTexto()
    {
        Conectar();
        var editor = Abrir();
        Mejorar(editor, "hola mundo");

        _dialogos.WaitForElement("[data-test=ia-accion-corregir]").Click();

        _dialogos.WaitForAssertion(() => Assert.Equal("Texto mejorado", _dialogos.Find("[data-test=ia-resultado]").TextContent.Trim()));
        Assert.NotNull(_dialogos.Find("[data-test=ia-reemplazar]"));
        Assert.NotNull(_dialogos.Find("[data-test=ia-insertar]"));
        Assert.NotNull(_dialogos.Find("[data-test=ia-descartar]"));
        var llamada = Assert.Single(_cliente.Llamadas);
        Assert.Equal("hola mundo", llamada.Texto);
        Assert.Equal(AccionesIa.Instrucciones(AccionIa.Corregir), llamada.Instrucciones);
    }

    [Theory]
    [InlineData("ia-reemplazar", "reemplazar")]
    [InlineData("ia-insertar", "insertar")]
    public void Aplicar_LlamaAplicarIa(string boton, string modo)
    {
        Conectar();
        var editor = Abrir();
        Mejorar(editor);
        _dialogos.WaitForElement("[data-test=ia-accion-lista]").Click();

        _dialogos.WaitForElement($"[data-test={boton}]").Click();

        _dialogos.WaitForAssertion(() => Assert.NotEmpty(_modulo.Invocations["aplicarIa"]));
        var args = _modulo.Invocations["aplicarIa"].Single().Arguments;
        Assert.Equal(("Texto mejorado", modo, true), ((string)args[1]!, (string)args[2]!, (bool)args[3]!));
        _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll("[data-test=panel-ia]")));
    }

    [Fact]
    public void Descartar_NoTocaLaNota()
    {
        Conectar();
        var editor = Abrir();
        Mejorar(editor);
        _dialogos.WaitForElement("[data-test=ia-accion-resumir]").Click();

        _dialogos.WaitForElement("[data-test=ia-descartar]").Click();

        _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll("[data-test=panel-ia]")));
        Assert.Empty(_modulo.Invocations["aplicarIa"]);
    }

    [Fact]
    public void ErrorDeIa_SeMuestra()
    {
        Conectar();
        _cliente.Error = new ErrorIa(ErrorIa.Cuota);
        var editor = Abrir();
        Mejorar(editor);

        _dialogos.WaitForElement("[data-test=ia-accion-corregir]").Click();

        _dialogos.WaitForAssertion(() => Assert.Contains("Se acabó la cuota", _dialogos.Find("[data-test=ia-error]").TextContent));
        Assert.Empty(_dialogos.FindAll("[data-test=ia-reemplazar]"));
    }

    [Fact]
    public void RespuestaVacia_NoOfreceReemplazar()
    {
        Conectar();
        _cliente.Respuesta = "   ";
        var editor = Abrir();
        Mejorar(editor);

        _dialogos.WaitForElement("[data-test=ia-accion-corregir]").Click();

        _dialogos.WaitForAssertion(() => Assert.Contains("La IA no devolvió texto.", _dialogos.Find("[data-test=ia-error]").TextContent));
        Assert.Empty(_dialogos.FindAll("[data-test=ia-reemplazar]"));
    }

    [Fact]
    public void NotaVacia_NoLlamaALaIa()
    {
        Conectar();
        var editor = Abrir("");

        Mejorar(editor, "   \n", seleccion: false);

        Assert.Empty(_dialogos.FindAll("[data-test=panel-ia]"));
        Assert.Empty(_cliente.Llamadas);
    }

    [Fact]
    public void CancelarMientrasPiensa_DescartaResultado()
    {
        Conectar();
        _cliente.Pausa = new TaskCompletionSource();
        var editor = Abrir();
        Mejorar(editor);
        _dialogos.WaitForElement("[data-test=ia-accion-corregir]").Click();
        _dialogos.WaitForAssertion(() => Assert.Contains("Pensando", _dialogos.Find("[data-test=panel-ia]").TextContent));

        _dialogos.Find("[data-test=ia-cancelar]").Click();
        _cliente.Pausa.SetResult();

        _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll("[data-test=panel-ia]")));
        Assert.Empty(_modulo.Invocations["aplicarIa"]);
    }

    // Revisión final: volver a tocar el botón con un resultado a la vista reinicia el panel (no queda el resultado viejo).
    [Fact]
    public void MejorarOtraVez_ReiniciaElPanel()
    {
        Conectar();
        var editor = Abrir();
        Mejorar(editor, "una frase");
        _dialogos.WaitForElement("[data-test=ia-accion-resumir]").Click();
        _dialogos.WaitForElement("[data-test=ia-resultado]");

        Mejorar(editor, "toda la nota", seleccion: false);

        _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll("[data-test=ia-resultado]")));
        Assert.NotNull(_dialogos.Find("[data-test=ia-accion-corregir]"));
        Assert.Contains("toda la nota", _dialogos.Find("[data-test=panel-ia]").TextContent);
    }

    // Revisión final: si la nota cambió mientras la IA pensaba, no se aplica y se avisa.
    [Fact]
    public void NotaCambiada_NoSeAplica_YAvisa()
    {
        _modulo.Setup<bool>("aplicarIa", _ => true).SetResult(false);
        Conectar();
        var editor = Abrir();
        Mejorar(editor);
        _dialogos.WaitForElement("[data-test=ia-accion-corregir]").Click();

        _dialogos.WaitForElement("[data-test=ia-reemplazar]").Click();

        _dialogos.WaitForAssertion(() => Assert.Contains("La nota cambió", _dialogos.Find("[data-test=ia-aviso]").TextContent));
    }

    // ---- Tanda C2: «Buscar fechas con IA» ----

    private const string FechasIa = """[{"linea":"la semana que viene llamar a Juan","titulo":"Llamar a Juan","fecha":"2026-12-16","hora":null}]""";

    private void ConectarFechas()
    {
        Conectar();
        _ia.GuardarUsosAsync(c => c with { FechasEnNotas = true }).GetAwaiter().GetResult();
        _cliente.Respuesta = FechasIa;
    }

    private void BuscarFechas()
    {
        _dialogos.Find("[data-test=buscar-fechas-ia]").Click();
        _dialogos.WaitForElement("[data-test=sugerencia-ia-0]");
    }

    [Fact]
    public void BuscarFechas_SinUso_NoHayBoton()
    {
        Conectar();
        Abrir("la semana que viene llamar a Juan");

        Assert.Empty(_dialogos.FindAll("[data-test=buscar-fechas-ia]"));
    }

    [Fact]
    public void BuscarFechas_SumaSugerencias()
    {
        ConectarFechas();
        Abrir("comprar pan\nla semana que viene llamar a Juan");

        BuscarFechas();

        Assert.Contains("Llamar a Juan", _dialogos.Find("[data-test=sugerencia-ia-0]").TextContent);
        var (instrucciones, texto) = Assert.Single(_cliente.Llamadas);
        Assert.Contains("2026", instrucciones);
        Assert.Equal("comprar pan\nla semana que viene llamar a Juan", texto);
    }

    [Fact]
    public void BuscarFechas_NoRepiteLasQueYaSugiereElInterprete()
    {
        ConectarFechas();
        _cliente.Respuesta = """[{"linea":"mañana dentista","titulo":"Dentista","fecha":"2026-12-10"},{"linea":"la semana que viene llamar a Juan","titulo":"Llamar a Juan","fecha":"2026-12-16"}]""";
        Abrir("mañana dentista\nla semana que viene llamar a Juan");
        Assert.NotNull(_dialogos.Find("[data-test=sugerencia-0]"));

        BuscarFechas();

        Assert.Contains("Llamar a Juan", _dialogos.Find("[data-test=sugerencia-ia-0]").TextContent);
        Assert.Empty(_dialogos.FindAll("[data-test=sugerencia-ia-1]"));
    }

    [Fact]
    public void SugerenciaIa_AbreElRecordatorioConEsaFecha()
    {
        ConectarFechas();
        Abrir("la semana que viene llamar a Juan");
        BuscarFechas();

        _dialogos.Find("[data-test=sugerencia-ia-0]").Click();

        _dialogos.WaitForAssertion(() => Assert.Equal("Llamar a Juan", _dialogos.Find("input[data-test=titulo]").GetAttribute("value")));
    }

    [Fact]
    public void BuscarFechas_NotaVacia_NoHayBoton()
    {
        ConectarFechas();
        Abrir("   ");

        Assert.Empty(_dialogos.FindAll("[data-test=buscar-fechas-ia]"));
        Assert.Empty(_cliente.Llamadas);
    }

    [Fact]
    public void BuscarFechas_Error_SeMuestra()
    {
        ConectarFechas();
        _cliente.Error = new ErrorIa(ErrorIa.Cuota);
        Abrir("la semana que viene llamar a Juan");

        _dialogos.Find("[data-test=buscar-fechas-ia]").Click();

        _dialogos.WaitForAssertion(() => Assert.Contains(ErrorIa.Cuota, _dialogos.Find("[data-test=fechas-error]").TextContent));
    }

    [Fact]
    public void BuscarFechas_NadaNuevo_Avisa()
    {
        ConectarFechas();
        _cliente.Respuesta = "[]";
        Abrir("la semana que viene llamar a Juan");

        _dialogos.Find("[data-test=buscar-fechas-ia]").Click();

        _dialogos.WaitForAssertion(() => Assert.Contains("No encontré", _dialogos.Find("[data-test=fechas-error]").TextContent));
    }

    [Fact]
    public void EditarLaNota_BorraLasSugerenciasDeIa()
    {
        ConectarFechas();
        var editor = Abrir("la semana que viene llamar a Juan");
        BuscarFechas();

        editor.InvokeAsync(() => editor.Instance.AlCambiar(DocumentoNota.DesdeTextoPlano("otra cosa"), "otra cosa\n"));

        _dialogos.WaitForAssertion(() => Assert.Empty(_dialogos.FindAll("[data-test=sugerencia-ia-0]")));
        Assert.NotNull(_dialogos.Find("[data-test=buscar-fechas-ia]"));
    }
}
