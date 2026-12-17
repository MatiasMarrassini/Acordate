using Acordate.Services.Ia;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Acordate;
using Acordate.Models;
using Acordate.Services;
using Acordate.Services.Google;
using Acordate.Storage;
using MudBlazor.Services;

// Toda la app habla castellano rioplatense, sea cual sea el idioma del navegador (calendarios, horas, mayúsculas).
// Además, la app solo trae los datos de idiomas occidentales (ver Acordate.csproj).
var castellano = new System.Globalization.CultureInfo("es-AR");
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = castellano;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = castellano;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Almacenamiento (IndexedDB)
builder.Services.AddSingleton<ModuloDb>();
builder.Services.AddSingleton<IRepositorio<Recordatorio>>(sp =>
    new RepositorioIndexedDb<Recordatorio>(sp.GetRequiredService<ModuloDb>(), "recordatorios"));
builder.Services.AddSingleton<IRepositorio<Nota>>(sp =>
    new RepositorioIndexedDb<Nota>(sp.GetRequiredService<ModuloDb>(), "notas"));
builder.Services.AddSingleton<IRepositorio<EventoExterno>>(sp =>
    new RepositorioIndexedDb<EventoExterno>(sp.GetRequiredService<ModuloDb>(), "eventos"));
builder.Services.AddSingleton<IAlmacenConfiguracion, AlmacenConfiguracionIndexedDb>();

// Servicios
builder.Services.AddMudServices();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IAlmacenSync, AlmacenSyncIndexedDb>();
builder.Services.AddSingleton<Acordate.Services.Sync.RegistroBorrados>();
builder.Services.AddSingleton<IPuertaGis, PuertaGis>();
builder.Services.AddSingleton<SesionGoogle>();
builder.Services.AddSingleton<Acordate.Services.Sync.IClienteDrive, Acordate.Services.Sync.ClienteDrive>();
builder.Services.AddSingleton<Acordate.Services.Sync.SincronizacionDrive>();
builder.Services.AddSingleton<Acordate.Services.Sync.ObservadorVisibilidad>();
builder.Services.AddSingleton<VersionApp>();
builder.Services.AddSingleton<ConfiguracionService>();
builder.Services.AddSingleton<ModuloTema>();
builder.Services.AddSingleton<IPreferenciaSistema, PreferenciaSistemaJs>();
builder.Services.AddSingleton<ITemaDom, TemaDomJs>();
builder.Services.AddSingleton<TemaService>();
builder.Services.AddSingleton<BackupService>();
builder.Services.AddSingleton<RecordatoriosService>();
builder.Services.AddSingleton<NotasService>();
builder.Services.AddSingleton<IAlmacenTodo, AlmacenTodoIndexedDb>();
builder.Services.AddSingleton<ICanalTodo, CanalTodoJs>();
builder.Services.AddSingleton<TodoHoyService>();
builder.Services.AddSingleton<EtiquetasService>();
builder.Services.AddSingleton<IAlmacenEstadoAvisos, AlmacenEstadoAvisosIndexedDb>();
builder.Services.AddSingleton<INotificadorNavegador, NotificadorJs>();
builder.Services.AddSingleton<NotificacionesService>();
// Google es lo único que usa HttpClient: si no contesta en 20 s, se da por sin conexión.
builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
// La IA tiene su propio HttpClient: IaService corta a los 30 s (más que los 20 s de Google).
var httpIa = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
builder.Services.AddSingleton<IAlmacenIa, AlmacenIaIndexedDb>();
builder.Services.AddSingleton<FabricaClienteIa>(_ => conexion => conexion.Proveedor switch
{
    ProveedorIa.Claude => new ClienteClaude(httpIa, conexion),
    ProveedorIa.OpenAi => new ClienteOpenAi(httpIa, conexion),
    _ => new ClienteGemini(httpIa, conexion),
});
builder.Services.AddSingleton<IaService>();
builder.Services.AddSingleton<IClienteGoogle, ClienteGoogle>();
builder.Services.AddSingleton<CalendarioAcordateSync>();
builder.Services.AddSingleton<GoogleCalendarService>();
builder.Services.AddSingleton<CuentaGoogle>();
builder.Services.AddSingleton<BienvenidaService>();
builder.Services.AddSingleton<TareasPeriodicas>();
builder.Services.AddSingleton<IPantalla, PantallaJs>();

var host = builder.Build();
await host.Services.GetRequiredService<ConfiguracionService>().InicializarAsync();
await host.Services.GetRequiredService<IaService>().InicializarAsync();
await host.Services.GetRequiredService<TemaService>().InicializarAsync();
// Antes de dibujar: así el celular arranca con su barra, sin mostrar un instante la de la compu.
await host.Services.GetRequiredService<IPantalla>().InicializarAsync();
var google = host.Services.GetRequiredService<GoogleCalendarService>();
// Cada cambio en un recordatorio se manda a Google a los pocos segundos.
host.Services.GetRequiredService<RecordatoriosService>().Cambio += google.SolicitarSincronizacion;
_ = IniciarGoogleAsync(host.Services.GetRequiredService<Acordate.Services.Sync.SincronizacionDrive>(), google,
    host.Services.GetRequiredService<Acordate.Services.Sync.ObservadorVisibilidad>());
// El permiso de Google se renueva con un clic cuando vence: lo que quedó en «Reconectar» vuelve solo.
var cuentaGoogle = host.Services.GetRequiredService<CuentaGoogle>();
var sesionGoogle = host.Services.GetRequiredService<SesionGoogle>();
sesionGoogle.Renovada += () => _ = RenovadaAsync(cuentaGoogle);
_ = PrepararVentanaGoogleAsync(sesionGoogle);
_ = VigilarVersionAsync(host.Services.GetRequiredService<VersionApp>());
host.Services.GetRequiredService<TareasPeriodicas>().Iniciar();
await host.RunAsync();

static async Task VigilarVersionAsync(VersionApp version)
{
    try { await version.IniciarAsync(); }
    catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo vigilar si hay versión nueva: {e.Message}"); }
}

static async Task PrepararVentanaGoogleAsync(SesionGoogle sesion)
{
    try { await sesion.PrepararVentanaAsync(); }
    catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo preparar la ventana de Google: {e.Message}"); }
}

// Google no puede frenar el arranque: si falla, la app sigue 100% local. Primero Drive y después Calendar.
static async Task IniciarGoogleAsync(Acordate.Services.Sync.SincronizacionDrive drive, GoogleCalendarService google,
    Acordate.Services.Sync.ObservadorVisibilidad visibilidad)
{
    try { await drive.IniciarAsync(); }
    catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo iniciar la sincronización con Drive: {e.Message}"); }
    try { await visibilidad.IniciarAsync(); }
    catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo escuchar la vuelta a la pestaña: {e.Message}"); }
    try { await google.IniciarAsync(); }
    catch (Exception e) { Console.Error.WriteLine($"Acordate: no se pudo iniciar Google: {e.Message}"); }
}

static async Task RenovadaAsync(CuentaGoogle cuenta)
{
    try { await cuenta.AlRenovarseLaSesionAsync(); }
    catch (Exception e) { Console.Error.WriteLine($"Acordate: falló la vuelta de Google tras renovar: {e}"); }
}
