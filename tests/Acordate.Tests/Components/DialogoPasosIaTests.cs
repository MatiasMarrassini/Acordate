using Acordate.Components.Recordatorios;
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

/// <summary>Tanda C2: «Sugerir pasos» en la checklist del recordatorio.</summary>
public class DialogoPasosIaTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 12, 10, 0, 0);
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly ClienteIaFalso _cliente = new() { Respuesta = "Reservar el salón\nComprar la torta" };
    private readonly IaService _ia;
    private readonly IRenderedComponent<MudDialogProvider> _provider;

    public DialogoPasosIaTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(Ahora, TimeSpan.Zero));
        _ia = new IaService(new AlmacenIaEnMemoria(), _ => _cliente);
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton(_ia);
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, tiempo));
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, tiempo));
        Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    private void Conectar(bool uso = true)
    {
        _ia.ProbarYGuardarAsync(new ConexionIa { Proveedor = ProveedorIa.Gemini, Clave = "k", Modelo = "m" }).GetAwaiter().GetResult();
        _cliente.Llamadas.Clear();
        if (uso) _ia.GuardarUsosAsync(c => c with { SugerirPasos = true }).GetAwaiter().GetResult();
    }

    private void AbrirConChecklist(string titulo = "Cumple de Lula", string descripcion = "En el salón del club")
    {
        _ = _provider.InvokeAsync(() => AbrirRecordatorio.NuevoAsync(Services.GetRequiredService<IDialogService>(), TipoRecordatorio.Importante));
        _provider.WaitForElement("input[data-test=titulo]").Change(titulo);
        if (descripcion.Length > 0) _provider.Find("[data-test=descripcion]").Change(descripcion);
        _provider.Find("[data-test=seccion-checklist]").Click();
    }

    private void Sugerir()
    {
        _provider.Find("[data-test=sugerir-pasos]").Click();
        _provider.WaitForElement("[data-test=paso-sugerido-0]");
    }

    private IReadOnlyList<string> PasosEnElFormulario() =>
        _provider.FindAll("input[data-test=item-texto]").Select(i => i.GetAttribute("value") ?? "").ToList();

    [Fact]
    public void SugerirPasos_SinUso_NoHayBoton()
    {
        Conectar(uso: false);
        AbrirConChecklist();

        Assert.Empty(_provider.FindAll("[data-test=sugerir-pasos]"));
    }

    [Fact]
    public void SugerirPasos_SinTitulo_Deshabilitado()
    {
        Conectar();
        AbrirConChecklist(titulo: "");

        Assert.True(_provider.Find("[data-test=sugerir-pasos]").HasAttribute("disabled"));
    }

    [Fact]
    public void SugerirPasos_MuestraPropuestaTildada_YMandaTituloYDescripcion()
    {
        Conectar();
        AbrirConChecklist();

        Sugerir();

        Assert.Contains("Reservar el salón", _provider.Find("[data-test=paso-sugerido-0]").TextContent);
        Assert.True(_provider.Find("[data-test=paso-sugerido-0] input").HasAttribute("checked"));
        Assert.True(_provider.Find("[data-test=paso-sugerido-1] input").HasAttribute("checked"));
        var (instrucciones, texto) = Assert.Single(_cliente.Llamadas);
        Assert.Equal(RespuestasIa.InstruccionesPasos, instrucciones);
        Assert.Contains("Cumple de Lula", texto);
        Assert.Contains("En el salón del club", texto);
    }

    [Fact]
    public async Task SugerirPasos_AgregaSoloLosElegidos()
    {
        Conectar();
        AbrirConChecklist();
        Sugerir();

        _provider.Find("[data-test=paso-sugerido-0] input").Change(false);
        _provider.Find("[data-test=agregar-pasos]").Click();

        Assert.Equal(["Comprar la torta"], PasosEnElFormulario());
        Assert.Empty(_provider.FindAll("[data-test=paso-sugerido-0]"));
        Assert.Empty(await _repo.ObtenerTodosAsync());   // se guarda recién con «Guardar»
        _provider.Find("[data-test=guardar]").Click();
        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        Assert.Equal(["Comprar la torta"], (await _repo.ObtenerTodosAsync())[0].Checklist.Select(i => i.Texto));
    }

    [Fact]
    public void SugerirPasos_Cancelar_NoAgregaNada()
    {
        Conectar();
        AbrirConChecklist();
        Sugerir();

        _provider.Find("[data-test=cancelar-pasos]").Click();

        Assert.Empty(PasosEnElFormulario());
        Assert.Empty(_provider.FindAll("[data-test=paso-sugerido-0]"));
    }

    [Fact]
    public void SugerirPasos_NoRepiteLosQueYaEstan()
    {
        Conectar();
        AbrirConChecklist();
        var campo = _provider.Find("input[data-test=nuevo-item]");
        campo.Input("reservar el salón");
        campo.KeyDown("Enter");

        Sugerir();

        Assert.Contains("Comprar la torta", _provider.Find("[data-test=paso-sugerido-0]").TextContent);
        Assert.Empty(_provider.FindAll("[data-test=paso-sugerido-1]"));
    }

    [Fact]
    public void SugerirPasos_Error_SeMuestra()
    {
        Conectar();
        _cliente.Error = new ErrorIa(ErrorIa.SinConexion);
        AbrirConChecklist();

        _provider.Find("[data-test=sugerir-pasos]").Click();

        _provider.WaitForAssertion(() => Assert.Contains(ErrorIa.SinConexion, _provider.Find("[data-test=pasos-error]").TextContent));
    }

    [Fact]
    public void SugerirPasos_SinNada_Avisa()
    {
        Conectar();
        _cliente.Respuesta = "  \n ";
        AbrirConChecklist();

        _provider.Find("[data-test=sugerir-pasos]").Click();

        _provider.WaitForAssertion(() => Assert.Contains(RespuestasIa.Invalida, _provider.Find("[data-test=pasos-error]").TextContent));
    }
}
