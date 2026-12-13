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

/// <summary>Tanda C2: «Entender con IA» en la carga rápida.</summary>
public class CargaRapidaIaTests : MudBunitContext
{
    private static readonly DateTime Ahora = new(2026, 12, 12, 10, 0, 0);   // sábado
    private const string Respuesta = """{"titulo":"Llamar a la abuela","fecha":"2026-12-19","hora":"16:00"}""";
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly ClienteIaFalso _cliente = new() { Respuesta = Respuesta };
    private readonly IaService _ia;
    private readonly IRenderedComponent<MudDialogProvider> _provider;
    private readonly IRenderedComponent<MudPopoverProvider> _popovers;

    public CargaRapidaIaTests()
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
        Services.AddSingleton(new NotasService(new RepositorioEnMemoria<Nota>(), tiempo));
        _popovers = Render<MudPopoverProvider>();
        _provider = Render<MudDialogProvider>();
    }

    private void Conectar(bool uso = true)
    {
        _ia.ProbarYGuardarAsync(new ConexionIa { Proveedor = ProveedorIa.Gemini, Clave = "k", Modelo = "m" }).GetAwaiter().GetResult();
        _cliente.Llamadas.Clear();
        if (uso) _ia.GuardarUsosAsync(c => c with { EntenderCargaRapida = true }).GetAwaiter().GetResult();
    }

    private void Abrir(string texto = "el finde que viene a la tarde llamar a la abuela")
    {
        _ = _provider.InvokeAsync(() => AbrirCargaRapida.NuevaAsync(Services.GetRequiredService<IDialogService>()));
        _provider.WaitForElement("input[data-test=texto-rapido]").Input(texto);
    }

    private void Entender()
    {
        _provider.Find("[data-test=entender-ia]").Click();
        _provider.WaitForAssertion(() => Assert.Contains("Entendido con IA", _provider.Find("[data-test=vista-previa]").TextContent));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void SinUso_NoHayBoton(bool conectada, bool uso)
    {
        if (conectada) Conectar(uso);
        Abrir();

        Assert.Empty(_provider.FindAll("[data-test=entender-ia]"));
    }

    [Fact]
    public void ConUso_BotonSoloConTexto()
    {
        Conectar();
        Abrir("");
        Assert.Empty(_provider.FindAll("[data-test=entender-ia]"));

        _provider.Find("input[data-test=texto-rapido]").Input("algo");

        Assert.NotNull(_provider.Find("[data-test=entender-ia]"));
    }

    [Fact]
    public async Task EntenderConIa_ActualizaVistaPrevia_YCreaConEso()
    {
        Conectar();
        Abrir();

        Entender();

        var previa = _provider.Find("[data-test=vista-previa]").TextContent;
        Assert.Contains("Llamar a la abuela", previa);
        Assert.Contains("16:00", previa);
        var (instrucciones, texto) = Assert.Single(_cliente.Llamadas);
        Assert.Contains("sábado 2026-12-12", instrucciones);
        Assert.Equal("el finde que viene a la tarde llamar a la abuela", texto);

        _provider.Find("[data-test=crear-rapido]").Click();

        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        var r = (await _repo.ObtenerTodosAsync())[0];
        Assert.Equal(("Llamar a la abuela", (DateOnly?)new DateOnly(2026, 12, 19), (TimeOnly?)new TimeOnly(16, 0)), (r.Titulo, r.Fecha, r.Hora));
    }

    [Fact]
    public void EditarTexto_DescartaLoDeLaIa()
    {
        Conectar();
        Abrir();
        Entender();

        _provider.Find("input[data-test=texto-rapido]").Input("mañana 9 banco");

        var previa = _provider.Find("[data-test=vista-previa]").TextContent;
        Assert.DoesNotContain("Entendido con IA", previa);
        Assert.Contains("Banco", previa);
    }

    [Fact]
    public async Task RespuestaInvalida_MuestraError_YNoCambiaNada()
    {
        Conectar();
        _cliente.Respuesta = "No entendí.";
        Abrir("mañana 9 banco");

        _provider.Find("[data-test=entender-ia]").Click();

        _provider.WaitForAssertion(() => Assert.Contains(RespuestasIa.Invalida, _provider.Find("[data-test=ia-error]").TextContent));
        Assert.Contains("Banco", _provider.Find("[data-test=vista-previa]").TextContent);
        Assert.Empty(await _repo.ObtenerTodosAsync());
    }

    [Fact]
    public void ErrorDeIa_SeMuestra()
    {
        Conectar();
        _cliente.Error = new ErrorIa(ErrorIa.Cuota);
        Abrir();

        _provider.Find("[data-test=entender-ia]").Click();

        _provider.WaitForAssertion(() => Assert.Contains(ErrorIa.Cuota, _provider.Find("[data-test=ia-error]").TextContent));
    }

    [Fact]
    public void Tags_SeConservan()
    {
        Conectar();
        Abrir("#familia el finde llamar a la abuela");

        Entender();

        Assert.Contains("#familia", _provider.Find("[data-test=vista-previa]").TextContent);
    }

    [Fact]
    public void MasOpciones_UsaLoDeLaIa()
    {
        Conectar();
        Abrir();
        Entender();

        _provider.Find("[data-test=mas-opciones] button").Click();
        _popovers.WaitForElement("[data-test=mas-recordatorio]").Click();

        _provider.WaitForAssertion(() => Assert.Equal("Llamar a la abuela", _provider.Find("input[data-test=titulo]").GetAttribute("value")));
    }

    [Fact]
    public async Task CerrarMientrasPiensa_DescartaElResultado()
    {
        Conectar();
        _cliente.Pausa = new TaskCompletionSource();
        IDialogReference? referencia = null;
        await _provider.InvokeAsync(async () => referencia = await Services.GetRequiredService<IDialogService>().ShowAsync<CargaRapidaDialogo>());
        _provider.WaitForElement("input[data-test=texto-rapido]").Input("el finde llamar a la abuela");
        _provider.Find("[data-test=entender-ia]").Click();
        _provider.WaitForAssertion(() => Assert.Contains("Pensando", _provider.Find("[data-test=entender-ia]").TextContent));

        await _provider.InvokeAsync(() => referencia!.Close());
        _cliente.Pausa.TrySetResult();

        _provider.WaitForAssertion(() => Assert.Empty(_provider.FindAll("input[data-test=texto-rapido]")));
        Assert.Empty(await _repo.ObtenerTodosAsync());
    }

    // Revisión final: un error de la IA que llega después de cerrar el diálogo no puede escaparse a la pantalla.
    [Fact]
    public async Task ErrorDespuesDeCerrar_NoSeEscapa()
    {
        Conectar();
        _cliente.Pausa = new TaskCompletionSource();
        _cliente.IgnorarCancelacion = true;
        _cliente.Error = new ErrorIa(ErrorIa.Cuota);
        IDialogReference? referencia = null;
        await _provider.InvokeAsync(async () => referencia = await Services.GetRequiredService<IDialogService>().ShowAsync<CargaRapidaDialogo>());
        _provider.WaitForElement("input[data-test=texto-rapido]").Input("el finde llamar a la abuela");
        var clic = _provider.Find("[data-test=entender-ia]").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await _provider.InvokeAsync(() => referencia!.Close());
        _cliente.Pausa.TrySetResult();

        await clic;
        await Task.Delay(50);
        Assert.False(Renderer.UnhandledException.IsCompleted, Renderer.UnhandledException.IsCompleted ? Renderer.UnhandledException.Result.Message : "");
    }

    // Revisión final: una hora sin día, como en el intérprete propio, es para hoy (o mañana si ya pasó).
    [Theory]
    [InlineData("17:00", 12)]
    [InlineData("08:00", 13)]
    public async Task HoraSinDia_EsHoyOManiana(string hora, int dia)
    {
        Conectar();
        _cliente.Respuesta = $$"""{"titulo":"Llamar a mamá","fecha":null,"hora":"{{hora}}"}""";
        Abrir("a las 5 de la tarde llamar a mamá");
        Entender();

        _provider.Find("[data-test=crear-rapido]").Click();

        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        var r = (await _repo.ObtenerTodosAsync())[0];
        Assert.Equal(((DateOnly?)new DateOnly(2026, 12, dia), (TimeOnly?)TimeOnly.Parse(hora)), (r.Fecha, r.Hora));
    }

    // ---- Tanda E1, punto 14 ----

    [Fact]
    public async Task RepeticionPropia_SeConserva()
    {
        _cliente.Respuesta = """{"titulo":"Llamar a la abuela","fecha":null,"hora":"16:00"}""";
        Conectar();
        Abrir("todos los lunes a la tarde llamar a la abuela");
        _provider.Find("[data-test=entender-ia]").Click();
        _provider.WaitForAssertion(() => Assert.Contains("Entendido con IA", _provider.Find("[data-test=vista-previa]").TextContent));

        _provider.Find("[data-test=crear-rapido]").Click();

        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        var r = (await _repo.ObtenerTodosAsync())[0];
        Assert.Equal(TipoRecordatorio.Rutina, r.Tipo);
        Assert.Equal([DayOfWeek.Monday], r.Repeticion!.Dias!);
        Assert.Equal(new TimeOnly(16, 0), r.Hora);
    }

    [Fact]
    public async Task TagQueVuelveEnElTitulo_SeSaca()
    {
        _cliente.Respuesta = """{"titulo":"Llamar a la abuela #familia","fecha":"2026-12-19","hora":"16:00"}""";
        Conectar();
        Abrir("#familia el finde llamar a la abuela");
        _provider.Find("[data-test=entender-ia]").Click();
        _provider.WaitForAssertion(() => Assert.Contains("Entendido con IA", _provider.Find("[data-test=vista-previa]").TextContent));

        _provider.Find("[data-test=crear-rapido]").Click();

        _provider.WaitForAssertion(() => Assert.Single(_repo.ObtenerTodosAsync().Result));
        Assert.Equal("Llamar a la abuela", (await _repo.ObtenerTodosAsync())[0].Titulo);
        Assert.Contains("#", RespuestasIa.InstruccionesCarga(new DateOnly(2026, 12, 12)));
    }
}
