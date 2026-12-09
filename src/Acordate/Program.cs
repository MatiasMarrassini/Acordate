using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Acordate;
using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Almacenamiento (IndexedDB)
builder.Services.AddSingleton<ModuloDb>();
builder.Services.AddSingleton<IRepositorio<Recordatorio>>(sp =>
    new RepositorioIndexedDb<Recordatorio>(sp.GetRequiredService<ModuloDb>(), "recordatorios"));
builder.Services.AddSingleton<IRepositorio<Nota>>(sp =>
    new RepositorioIndexedDb<Nota>(sp.GetRequiredService<ModuloDb>(), "notas"));
builder.Services.AddSingleton<IAlmacenConfiguracion, AlmacenConfiguracionIndexedDb>();

// Servicios
builder.Services.AddSingleton<ConfiguracionService>();

var host = builder.Build();
await host.Services.GetRequiredService<ConfiguracionService>().InicializarAsync();
await host.RunAsync();
