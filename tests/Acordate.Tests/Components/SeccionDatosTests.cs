using Acordate.Tests.Services;
using Acordate.Services.Google;
using Acordate.Components.Configuracion;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Ia;
using Acordate.Services.Sync;
using Acordate.Storage;
using Acordate.Tests.Fakes;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MudBlazor;

namespace Acordate.Tests.Components;

/// <summary>La conexión con la IA no viaja en el backup, pero «Borrar todo» sí la borra (tanda C).</summary>
public class SeccionDatosTests : MudBunitContext
{
    private readonly RepositorioEnMemoria<Recordatorio> _recordatorios = new();
    private readonly RepositorioEnMemoria<Nota> _notas = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly AlmacenIaEnMemoria _almacenIa = new();
    private readonly IaService _ia;
    private readonly BackupService _backup;

    public SeccionDatosTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero));
        _backup = new BackupService(_recordatorios, _notas, _cfg, tiempo);
        _ia = new IaService(_almacenIa, _ => new ClienteIaFalso());
        _ia.ProbarYGuardarAsync(new ConexionIa { Proveedor = ProveedorIa.Gemini, Clave = "k", Modelo = "m" }).GetAwaiter().GetResult();
        Services.AddSingleton<TimeProvider>(tiempo);
        Services.AddSingleton<IRepositorio<Recordatorio>>(_recordatorios);
        Services.AddSingleton<IRepositorio<Nota>>(_notas);
        Services.AddSingleton(_cfg);
        Services.AddSingleton(_backup);
        Services.AddSingleton(_ia);
    }

    [Fact]
    public async Task Importar_NoTocaLaConexionIa()
    {
        var json = await _backup.ExportarAsync();

        await _backup.ImportarAsync(json);

        Assert.True(_ia.Conectada);
        Assert.DoesNotContain("\"k\"", json);
    }

    [Fact]
    public async Task BorrarTodo_BorraLaConexionIa()
    {
        var dialogos = Render<MudDialogProvider>();
        var cut = Render<SeccionDatos>();

        cut.Find("[data-test=borrar-todo]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Continuar", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Continuar").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Sí, borrar todo", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Sí, borrar todo").Click();

        cut.WaitForAssertion(() => Assert.False(_ia.Conectada));
        Assert.Null(await _almacenIa.CargarAsync());
    }

    // ---- Tanda E1, punto 6: «Borrar todos los datos» también desconecta Google y olvida los avisos pospuestos ----

    [Fact]
    public async Task BorrarTodo_DesconectaGoogleYOlvidaLosPospuestos()
    {
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero));
        var google = new GoogleCalendarService(new ClienteGoogleFalso(tiempo), new RepositorioEnMemoria<EventoExterno>(), _cfg, tiempo);
        await google.ConectarAsync();
        var almacen = new AlmacenEstadoAvisosEnMemoria();
        await almacen.GuardarAsync(new EstadoAvisos { Pospuestos = [new Pospuesto(Guid.NewGuid(), false, new DateOnly(2026, 12, 12), new DateTime(2026, 12, 12, 16, 0, 0), "Banco", "", Importancia.Alta)] });
        Services.AddSingleton(google);
        Services.AddSingleton(new NotificacionesService(_recordatorios, _cfg, almacen, new NotificadorFalso(), tiempo, google));
        var dialogos = Render<MudDialogProvider>();
        var cut = Render<SeccionDatos>();

        cut.Find("[data-test=borrar-todo]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Google", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Continuar").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Sí, borrar todo", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Sí, borrar todo").Click();

        cut.WaitForAssertion(() => Assert.Equal(EstadoGoogle.Desconectado, google.Estado));
        Assert.Empty((await almacen.CargarAsync()).Pospuestos);
    }

    // ---- Tanda E4, punto 25 ----

    [Fact]
    public async Task ExportarCalendario_DescargaUnIcs()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Turno", new DateTime(2026, 12, 9));
        r.Fecha = new DateOnly(2026, 12, 17);
        await _recordatorios.GuardarAsync(r);
        var modulo = JSInterop.SetupModule("./js/acordate-util.js");
        modulo.SetupVoid("descargarArchivo", _ => true);
        var cut = Render<SeccionDatos>();

        cut.Find("[data-test=exportar-ics]").Click();

        cut.WaitForAssertion(() => Assert.Single(modulo.Invocations, i => i.Identifier == "descargarArchivo"));
        var args = modulo.Invocations.Single(i => i.Identifier == "descargarArchivo").Arguments;
        Assert.EndsWith(".ics", (string)args[0]!);
        Assert.Contains("SUMMARY:Turno", (string)args[1]!);
    }

    // ---- Sincronización con Drive, tarea 6 ----

    private (SincronizacionDrive Sync, ClienteDriveFalso Drive, AlmacenSyncEnMemoria Almacen) ConCuenta()
    {
        var tiempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero));
        var almacen = new AlmacenSyncEnMemoria();
        var drive = new ClienteDriveFalso();
        drive.PonerArchivo(SincronizacionDrive.Serializar(new ArchivoSync(ArchivoSync.VersionActual, [], [], new Configuracion(), [])));
        var sync = new SincronizacionDrive(drive, almacen, _recordatorios, _notas, _cfg,
            new RecordatoriosService(_recordatorios, _cfg, tiempo), new NotasService(_notas, tiempo), new RegistroBorrados(almacen, tiempo), tiempo);
        almacen.GuardarAsync(new EstadoSync { Activa = true, Cuenta = "yo@example.com" }).GetAwaiter().GetResult();
        sync.IniciarAsync().GetAwaiter().GetResult();
        Services.AddSingleton(sync);
        return (sync, drive, almacen);
    }

    // Subir un backup válido en bUnit abre el diálogo de MudBlazor y tira el proceso de pruebas (pasa también sin cuenta),
    // así que se prueba el texto que elige la sección.
    [Fact]
    public void Importar_ConCuenta_Avisa()
    {
        Assert.StartsWith("Esto reemplaza tus datos en este dispositivo y en Drive. Lo que tus otros dispositivos tengan de más se va a volver a sumar",
            SeccionDatos.TextoConfirmarImportar(syncActiva: true));
        Assert.StartsWith("Esto reemplaza todos tus datos actuales", SeccionDatos.TextoConfirmarImportar(syncActiva: false));
    }

    [Fact]
    public async Task BorrarTodo_ConCuenta_PreguntaSiTambienDrive()
    {
        var (sync, drive, _) = ConCuenta();
        var dialogos = Render<MudDialogProvider>();
        var cut = Render<SeccionDatos>();

        cut.Find("[data-test=borrar-todo]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Continuar", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Continuar").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Sí, borrar todo", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Sí, borrar todo").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("También Drive", dialogos.Markup));
        Assert.Contains("Solo este dispositivo", dialogos.Markup);
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "También Drive").Click();

        cut.WaitForAssertion(() => Assert.Null(drive.Json));
        Assert.Equal(EstadoDrive.Desactivada, sync.Estado);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task BorrarTodo_ConCuenta_SoloEsteDispositivo_NoTocaDrive()
    {
        var (sync, drive, almacen) = ConCuenta();
        await _cfg.ActualizarAsync(c => c with { Etiquetas = [new Etiqueta(Guid.NewGuid(), "Facultad", "azul")] });
        var dialogos = Render<MudDialogProvider>();
        var cut = Render<SeccionDatos>();

        cut.Find("[data-test=borrar-todo]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Continuar", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Continuar").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Sí, borrar todo", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Sí, borrar todo").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Solo este dispositivo", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Solo este dispositivo").Click();

        // Sin salir de la cuenta, lo de Drive volvería a bajar en la próxima ronda.
        cut.WaitForAssertion(() => Assert.Equal(EstadoDrive.Desactivada, sync.Estado));
        Assert.NotNull(drive.Json);
        // El dispositivo olvida la cuenta y los borrados: al volver a entrar baja todo de Drive sin borrar nada allá.
        cut.WaitForAssertion(() => Assert.Null(almacen.LeerAsync().GetAwaiter().GetResult().Cuenta));
        Assert.Empty((await almacen.LeerAsync()).Borrados);
        Assert.Equal(default, _cfg.Actual.ModificadoEn);
    }
}
