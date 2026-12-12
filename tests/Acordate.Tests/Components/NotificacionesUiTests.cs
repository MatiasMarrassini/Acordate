using Acordate.Services.Google;
using Acordate.Tests.Fakes;
using Acordate.Components;
using Acordate.Components.Configuracion;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Acordate.Tests.Services;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

public class NotificacionesUiTests : MudBunitContext
{
    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly NotificadorFalso _notificador = new();
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
    private readonly NotificacionesService _notificaciones;

    public NotificacionesUiTests()
    {
        var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
        cfg.InicializarAsync().GetAwaiter().GetResult();
        _notificaciones = new NotificacionesService(_repo, cfg, new AlmacenEstadoAvisosEnMemoria(), _notificador, _tiempo);
        Services.AddSingleton<TimeProvider>(_tiempo);
        Services.AddSingleton(cfg);
        Services.AddSingleton<INotificadorNavegador>(_notificador);
        Services.AddSingleton(_notificaciones);
        Services.AddSingleton(new GoogleCalendarService(new ClienteGoogleFalso(_tiempo, configurado: false), new RepositorioEnMemoria<EventoExterno>(), cfg, _tiempo));
        Services.AddSingleton(new RecordatoriosService(_repo, cfg, _tiempo));
        _popovers = Render<MudPopoverProvider>();
        Render<MudDialogProvider>();
    }

    private readonly IRenderedComponent<MudPopoverProvider> _popovers;

    [Fact]
    public void Seccion_PermisoPendiente_MuestraBotonActivar()
    {
        _notificador.Permiso = PermisoNotificaciones.Pendiente;

        var cut = Render<SeccionNotificaciones>();

        cut.WaitForAssertion(() => Assert.Contains("Todavía no diste permiso", cut.Find("[data-test=permiso]").TextContent));
        Assert.NotNull(cut.Find("[data-test=pedir-permiso]"));
    }

    [Fact]
    public void Seccion_ActivarPideElPermiso()
    {
        _notificador.Permiso = PermisoNotificaciones.Pendiente;
        var cut = Render<SeccionNotificaciones>();

        cut.WaitForElement("[data-test=pedir-permiso]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Activadas", cut.Find("[data-test=permiso]").TextContent));
        Assert.Equal(1, _notificador.PedidosDePermiso);
        Assert.Empty(cut.FindAll("[data-test=pedir-permiso]"));
    }

    [Fact]
    public void Seccion_PermisoDenegado_ExplicaComoDesbloquear()
    {
        _notificador.Permiso = PermisoNotificaciones.Denegado;

        var cut = Render<SeccionNotificaciones>();

        cut.WaitForAssertion(() => Assert.Contains("habilitalas desde el candado", cut.Find("[data-test=permiso]").TextContent));
        Assert.Contains("Nunca suspender estos sitios", cut.Markup);
    }

    [Fact]
    public void Seccion_Probar_MandaLaNotificacionDePrueba()
    {
        var cut = Render<SeccionNotificaciones>();

        cut.Find("[data-test=probar]").Click();

        var n = Assert.Single(_notificador.Mostradas);
        Assert.Equal("Acordate: notificación de prueba", n.Titulo);
    }

    // «Probar notificación» no puede quedar mudo: sin permiso lo pide, bloqueado lo explica, y si mandó dice qué revisar.
    [Fact]
    public void Probar_PermisoPendiente_PidePermisoYManda()
    {
        _notificador.Permiso = PermisoNotificaciones.Pendiente;
        var cut = Render<SeccionNotificaciones>();

        cut.Find("[data-test=probar]").Click();

        cut.WaitForAssertion(() => Assert.Single(_notificador.Mostradas));
        Assert.Equal(1, _notificador.PedidosDePermiso);
        Assert.Contains("Activadas", cut.Find("[data-test=permiso]").TextContent);
    }

    [Theory]
    [InlineData(PermisoNotificaciones.Denegado, "bloqueadas")]
    [InlineData(PermisoNotificaciones.NoSoportado, "no soporta")]
    public void Probar_SinPermiso_NoMandaYExplica(PermisoNotificaciones permiso, string texto)
    {
        _notificador.Permiso = permiso;
        _notificador.PermisoTrasPedir = permiso;
        var cut = Render<SeccionNotificaciones>();

        cut.Find("[data-test=probar]").Click();

        cut.WaitForAssertion(() => Assert.Contains(texto, cut.Find("[data-test=probar-resultado]").TextContent));
        Assert.Empty(_notificador.Mostradas);
    }

    [Fact]
    public void Probar_Concedido_DiceQueRevisarSiNoAparece()
    {
        var cut = Render<SeccionNotificaciones>();

        cut.Find("[data-test=probar]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Windows", cut.Find("[data-test=probar-resultado]").TextContent));
    }

    [Fact]
    public void Probar_DosVeces_UsaTagsDistintos()
    {
        var cut = Render<SeccionNotificaciones>();

        cut.Find("[data-test=probar]").Click();
        cut.WaitForAssertion(() => Assert.Single(_notificador.Mostradas));
        cut.Find("[data-test=probar]").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, _notificador.Mostradas.Count));
        Assert.NotEqual(_notificador.Mostradas[0].Tag, _notificador.Mostradas[1].Tag);
    }

    [Fact]
    public void Panel_SinAvisos_NoRenderiza()
    {
        var cut = Render<PanelAvisos>();

        Assert.Equal("", cut.Markup.Trim());
    }

    [Fact]
    public async Task Panel_ConAtrasados_MuestraTituloYDescartarTodosLoVacia()
    {
        await _notificaciones.ChequearAsync();   // 08:00
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", new DateTime(2026, 12, 1));
        r.Fecha = new DateOnly(2026, 12, 9);
        r.Hora = new TimeOnly(9, 0);
        await _repo.GuardarAsync(r);
        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero));
        await _notificaciones.ChequearAsync();

        var cut = Render<PanelAvisos>();

        Assert.Contains("Te perdiste esto mientras no estabas", cut.Markup);
        Assert.Contains("Comida perro", cut.Find("[data-aviso]").TextContent);

        cut.Find("[data-test=descartar-todos]").Click();

        cut.WaitForAssertion(() => Assert.Equal("", cut.Markup.Trim()));
    }

    [Fact]
    public async Task Panel_Posponer_SacaElAviso()
    {
        await _notificaciones.ChequearAsync();   // 08:00
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", new DateTime(2026, 12, 1));
        r.Fecha = new DateOnly(2026, 12, 9);
        r.Hora = new TimeOnly(9, 0);
        await _repo.GuardarAsync(r);
        _tiempo.SetUtcNow(new DateTimeOffset(2026, 12, 9, 9, 1, 0, TimeSpan.Zero));
        await _notificaciones.ChequearAsync();
        var cut = Render<PanelAvisos>();

        cut.Find("[data-test=posponer] button").Click();
        _popovers.WaitForElement("[data-test=posponer-10]").Click();

        cut.WaitForAssertion(() => Assert.Empty(_notificaciones.EnPantalla));
    }
}
