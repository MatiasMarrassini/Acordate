# Acordate — Fase 1: Base — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Dejar funcionando el esqueleto de Acordate. Incluye:
- App Blazor WebAssembly con la barra lateral de la maqueta (hover para expandir, fijable).
- Las 4 páginas con su ruta.
- Temas claro, oscuro y según el sistema.
- Almacenamiento en IndexedDB.
- Modelo de datos completo.
- Configuración con las categorías General, Diseño y Datos (exportar/importar).

**Architecture:**
- Blazor WebAssembly standalone, con plantilla PWA.
- Lógica en C# puro y testeable (`Models`, `Services`, `Storage`), separada de la UI (`Layout`, `Pages`, `Components`).
- El almacenamiento está detrás de `IRepositorio<T>` e `IAlmacenConfiguracion`: IndexedDB en la app (vía un módulo JS) y versiones en memoria para los tests.
- MudBlazor solo para controles funcionales. El layout y los estilos de la maqueta van con CSS propio y variables CSS.

**Tech Stack:**
- .NET 10 (LTS), Blazor WebAssembly.
- MudBlazor (última versión estable compatible con `net10.0`).
- xUnit + bUnit.
- IndexedDB (JS nativo, sin librería).

**Spec:** [`docs/diseno.md`](../../diseno.md) · referencia visual: [`docs/maqueta-inicio.html`](../../maqueta-inicio.html)

**Fases siguientes:** cada fase de §14 del diseño (2 Recordatorios, 3 Inicio, 4 Calendario, 5 Notas, 6 Google Calendar, 7 PWA + deploy) tendrá su propio plan, escrito al terminar la anterior.

## Global Constraints

- Sin backend: todo corre en el navegador. Hosting estático en GitHub Pages (más adelante).
- Target `net10.0`. Navegador objetivo: Microsoft Edge (Chromium) en Windows.
- Toda la UI en español rioplatense ("Configuración", "Fijar abierta", "Buen día").
- Nombre visible de la app: **Acordate**. Repo: `MatiasMarrassini/Acordate`.
- El look sigue `docs/maqueta-inicio.html`. No se usa el estilo Material por defecto en el layout.
- Las cosas no se borran solas. Toda importación que falle deja los datos existentes intactos.
- Importancia: 4 niveles, **Baja (verde) / Media (amarillo) / Alta (naranja) / Urgente (rojo)**.
- Valores por defecto de Configuración (§13 del diseño):
  - Formato 24 h.
  - Primer día: lunes.
  - Días hasta archivar: **7**.
  - Hora de aviso de los recordatorios "todo el día": **09:00**.
  - Tema: **Sistema**.
  - Vista del Inicio: **2 semanas**.
  - Barra lateral **no fijada**.
  - Avisar eventos de Google: **no**.
- Colores (de la maqueta):

  | Variable | Claro | Oscuro |
  |---|---|---|
  | Fondo | `#4c5fd5` | `#1d2125` |
  | Panel | `#f1f2f4` | `#161a1d` |
  | Card | `#fff` | `#22272b` |
  | Texto | `#172b4d` | `#b6c2cf` |
  | Texto secundario | `#626f86` | `#8c9bab` |
  | Línea | `#dcdfe4` | `#2c333a` |
  | Hoy | `#e9f2ff` / `#0c66e4` | `#1c2b41` / `#85b8ff` |

  Barra lateral: **56 px** minimizada y **220 px** expandida.

## Review Focus

1. **Importar un JSON inválido, corrupto o de una versión futura:** debe mostrar un error claro y **no tocar** los datos existentes. → test en Task 8.
2. **Primer uso** (base vacía, sin configuración guardada): la app arranca con los valores por defecto y el saludo sale sin nombre ("Buenas tardes", sin coma colgando). → tests en Task 3 y Task 6.
3. **Importar un backup al que le faltan campos o la sección de configuración:** se completan con los valores por defecto en lugar de fallar o dejar nulos. → test en Task 8.
4. **Tema "Sistema" con la app abierta:** si Windows cambia de claro a oscuro, la app lo sigue sin recargar. → test en Task 4.
5. **Barra lateral fijada:** el estado sobrevive a una recarga. → tests en Task 3 y Task 5.

---

### Task 0: Prerrequisito — instalar el SDK de .NET 10 (lo hace Matías)

En esta máquina no hay ningún SDK de .NET instalado (`dotnet --list-sdks` no encuentra ninguno). Git 2.55 sí está.

- [ ] **Step 1: Instalar el SDK**

Run (PowerShell): `winget install Microsoft.DotNet.SDK.10`

- [ ] **Step 2: Verificar**

Run: `dotnet --list-sdks`
Expected: aparece una línea `10.0.xxx`.

---

### Task 1: Estructura de la solución, git y proyecto de tests

**Files:**
- Create: `Acordate.sln`, `src/Acordate/` (plantilla `blazorwasm --pwa`), `tests/Acordate.Tests/` (xUnit), `.gitignore`, `README.md`
- Create: `tests/Acordate.Tests/HumoTests.cs`

**Interfaces:**
- Produces: proyecto `src/Acordate/Acordate.csproj` (namespace raíz `Acordate`) y `tests/Acordate.Tests/Acordate.Tests.csproj`, que referencia al anterior y tiene los paquetes `bunit`, `xunit` y `Microsoft.NET.Test.Sdk`.

- [ ] **Step 1: Crear la solución y los proyectos**

Run, desde la raíz del proyecto:
```powershell
git init
dotnet new gitignore
dotnet new sln -n Acordate
dotnet new blazorwasm --pwa -o src/Acordate -n Acordate -f net10.0
dotnet new xunit -o tests/Acordate.Tests -n Acordate.Tests -f net10.0
dotnet sln add src/Acordate tests/Acordate.Tests
dotnet add tests/Acordate.Tests reference src/Acordate
dotnet add tests/Acordate.Tests package bunit
dotnet add src/Acordate package MudBlazor
```

- [ ] **Step 2: Limpiar la plantilla**

Borrar las páginas de ejemplo (`Counter.razor`, `Weather.razor`, `wwwroot/sample-data`) y `NavMenu.razor`. Agregar en `README.md` una línea: "Acordate — tu secretario personal. Ver `docs/diseno.md`". En `wwwroot/index.html` y `manifest.webmanifest`: título y `name` = `Acordate`, `theme_color` = `#4c5fd5`.

- [ ] **Step 3: Escribir el test de humo**

```csharp
public class HumoTests
{
    [Fact]
    public void ElProyectoDeLaAppEstaReferenciado() =>
        Assert.Equal("Acordate", typeof(Acordate.App).Assembly.GetName().Name);
}
```

- [ ] **Step 4: Compilar y correr los tests**

Run: `dotnet test`
Expected: `Passed! - Failed: 0, Passed: 1`

- [ ] **Step 5: Commit**

```powershell
git add -A
git commit -m "chore: estructura inicial de Acordate (Blazor WASM + tests)"
```

---

### Task 2: Modelo de datos y valores por defecto por tipo

**Files:**
- Create: `src/Acordate/Models/Enums.cs`, `Models/IEntidad.cs`, `Models/Recordatorio.cs`, `Models/Repeticion.cs`, `Models/Avance.cs`, `Models/Nota.cs`, `Models/RecordatorioFactory.cs`
- Test: `tests/Acordate.Tests/Models/RecordatorioFactoryTests.cs`

**Interfaces:**
- Produces (namespace `Acordate.Models`):
  - `enum TipoRecordatorio { Rutina, General, Importante }`
  - `enum Importancia { Baja, Media, Alta, Urgente }`
  - `enum EstadoTablero { Pendiente, EnCurso, Finalizado }`
  - `enum FrecuenciaRepeticion { Diaria, Semanal, Mensual }`
  - `enum AvisoAnticipado { EnElMomento, Minutos5, Minutos15, Hora1, Dia1 }`
  - `interface IEntidad { Guid Id { get; } DateTime ActualizadoEn { get; set; } }`
  - `sealed record Repeticion(FrecuenciaRepeticion Frecuencia, IReadOnlyList<DayOfWeek>? Dias = null)`: `Dias` solo se usa si la frecuencia es `Semanal`.
  - `sealed class Avance { DateTime Fecha; string Texto }`
  - `sealed class Recordatorio : IEntidad`, con propiedades `get; set;` y estos campos:
    - `Guid Id`, `string Titulo`, `string? Descripcion`
    - `TipoRecordatorio Tipo`, `Importancia Importancia`
    - `DateOnly? Fecha`, `TimeOnly? Hora`, `Repeticion? Repeticion`
    - `bool Notificar`, `AvisoAnticipado AvisoAnticipado`
    - `EstadoTablero Estado`, `int Orden`
    - `HashSet<DateOnly> DiasCompletados`
    - `bool EnviarAGoogle`, `List<Avance> Historial`
    - `DateTime CreadoEn`, `DateTime ActualizadoEn`, `DateTime? FinalizadoEn`, `bool Archivado`
    - `string? GoogleEventId`, `string? GoogleEtag`, `DateTime? UltimaSync`
  - `sealed class Nota : IEntidad { Guid Id; string Titulo; string Cuerpo; bool Fijada; string? Color; DateTime CreadoEn; DateTime ActualizadoEn }`
  - `static class RecordatorioFactory { static Recordatorio Crear(TipoRecordatorio tipo, string titulo, DateTime ahora) }`

- [ ] **Step 1: Escribir los tests que fallan**

Los valores por defecto salen de la tabla §8.1 del diseño:

```csharp
[Fact]
public void Rutina_NotificaConImportanciaBajaRepeticionDiariaYNoVaAGoogle()
{
    var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Sacar la basura", new DateTime(2026,12,9,10,0,0));
    Assert.True(r.Notificar);
    Assert.Equal(Importancia.Baja, r.Importancia);
    Assert.Equal(FrecuenciaRepeticion.Diaria, r.Repeticion!.Frecuencia);
    Assert.False(r.EnviarAGoogle);
}

[Fact]
public void General_NoNotificaImportanciaBajaSinFechaNiGoogle()
{
    var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Proyecto asistente", new DateTime(2026,12,9));
    Assert.False(r.Notificar);
    Assert.Equal(Importancia.Baja, r.Importancia);
    Assert.Null(r.Fecha);
    Assert.False(r.EnviarAGoogle);
}

[Fact]
public void Importante_NotificaImportanciaAltaVaAGoogleConFechaDeHoy()
{
    var ahora = new DateTime(2026,12,9,10,0,0);
    var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", ahora);
    Assert.True(r.Notificar);
    Assert.Equal(Importancia.Alta, r.Importancia);
    Assert.True(r.EnviarAGoogle);
    Assert.Equal(new DateOnly(2026,12,9), r.Fecha);
}

[Fact]
public void Crear_AsignaIdNuevoEstadoPendienteYFechasDeAuditoria()
{
    var ahora = new DateTime(2026,12,9,10,0,0);
    var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "x", ahora);
    Assert.NotEqual(Guid.Empty, r.Id);
    Assert.Equal(EstadoTablero.Pendiente, r.Estado);
    Assert.Equal(ahora, r.CreadoEn);
    Assert.Equal(ahora, r.ActualizadoEn);
    Assert.Empty(r.Historial);
    Assert.Empty(r.DiasCompletados);
}
```

- [ ] **Step 2: Correr los tests y verificar que fallan**

Run: `dotnet test --filter RecordatorioFactoryTests`
Expected: error de compilación (`RecordatorioFactory` no existe).

- [ ] **Step 3: Implementar los modelos y `RecordatorioFactory.Crear`**

Los modelos son POCOs con propiedades `get; set;`. Las colecciones se inicializan vacías y los strings en `""`. Así la serialización JSON de ida y vuelta funciona sin constructores.

- [ ] **Step 4: Correr los tests y verificar que pasan**

Run: `dotnet test --filter RecordatorioFactoryTests`
Expected: 4 passed.

- [ ] **Step 5: Commit**

```powershell
git add -A
git commit -m "feat: modelo de datos y valores por defecto por tipo de recordatorio"
```

---

### Task 3: Almacenamiento (IndexedDB + en memoria) y servicio de configuración

**Files:**
- Create: `src/Acordate/Storage/IRepositorio.cs`, `Storage/IAlmacenConfiguracion.cs`, `Storage/RepositorioEnMemoria.cs`, `Storage/AlmacenConfiguracionEnMemoria.cs`, `Storage/RepositorioIndexedDb.cs`, `Storage/AlmacenConfiguracionIndexedDb.cs`, `wwwroot/js/acordate-db.js`
- Create: `src/Acordate/Models/Configuracion.cs`, `src/Acordate/Services/ConfiguracionService.cs`
- Modify: `src/Acordate/Program.cs` (registro de servicios)
- Test: `tests/Acordate.Tests/Storage/RepositorioEnMemoriaTests.cs`, `tests/Acordate.Tests/Services/ConfiguracionServiceTests.cs`

**Interfaces:**
- Consumes: `IEntidad`, `Recordatorio`, `Nota`, `AvisoAnticipado` (Task 2).
- Produces:
  - `interface IRepositorio<T> where T : IEntidad` (namespace `Acordate.Storage`), con los métodos:
    - `Task<IReadOnlyList<T>> ObtenerTodosAsync()`
    - `Task<T?> ObtenerAsync(Guid id)`
    - `Task GuardarAsync(T entidad)`: inserta o actualiza.
    - `Task BorrarAsync(Guid id)`
    - `Task ReemplazarTodosAsync(IEnumerable<T> entidades)`: atómico; se usa en la importación.
  - `interface IAlmacenConfiguracion { Task<Configuracion?> CargarAsync(); Task GuardarAsync(Configuracion c); }`
  - `sealed class RepositorioEnMemoria<T>` y `sealed class AlmacenConfiguracionEnMemoria`: públicas, para usar en los tests de fases siguientes.
  - `enum Tema { Sistema, Claro, Oscuro }` y `enum VistaInicio { DosSemanas, Mes }` (namespace `Acordate.Models`).
  - `sealed record Configuracion` (namespace `Acordate.Models`), con estos campos y valores por defecto:
    - `string NombreUsuario = ""`
    - `bool Formato24h = true`
    - `DayOfWeek PrimerDiaSemana = DayOfWeek.Monday`
    - `int DiasHastaArchivar = 7`
    - `TimeOnly HoraAvisoTodoElDia = new(9, 0)`
    - `Tema Tema = Tema.Sistema`
    - `VistaInicio VistaInicio = VistaInicio.DosSemanas`
    - `bool BarraLateralFijada = false`
    - `AvisoAnticipado AvisoPorDefecto = AvisoAnticipado.EnElMomento`
    - `bool AvisarEventosGoogle = false`
  - `sealed class ConfiguracionService(IAlmacenConfiguracion almacen)` (namespace `Acordate.Services`):
    - `Configuracion Actual { get; }`
    - `Task InicializarAsync()`
    - `Task ActualizarAsync(Func<Configuracion, Configuracion> cambio)`: guarda y dispara `Cambio`.
    - `Task ReemplazarAsync(Configuracion nueva)`
    - `event Action? Cambio`
  - Módulo JS `./js/acordate-db.js`:
    - Base `acordate`, versión 1.
    - Stores `recordatorios` y `notas` con `keyPath: "id"`. Store `config` con un único registro, de clave fija `"app"`.
    - Funciones exportadas: `getAll(store)`, `get(store, id)`, `put(store, obj)`, `remove(store, id)`, `replaceAll(store, arr)` (en una sola transacción: `clear` + `put`), `getConfig()`, `putConfig(obj)`.
  - `RepositorioIndexedDb<T>(IJSRuntime js, string store)` carga el módulo con `IJSObjectReference` una sola vez, de forma perezosa.
  - Registro en `Program.cs`:
    - `IRepositorio<Recordatorio>` → `RepositorioIndexedDb<Recordatorio>("recordatorios")`
    - `IRepositorio<Nota>` → `RepositorioIndexedDb<Nota>("notas")`
    - `IAlmacenConfiguracion` → `AlmacenConfiguracionIndexedDb`
    - `ConfiguracionService` como singleton.
    - Antes de `RunAsync()`, se llama a `ConfiguracionService.InicializarAsync()`.

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
// RepositorioEnMemoriaTests
[Fact] public async Task Guardar_LuegoObtener_DevuelveLaEntidad() { /* guardar Nota, ObtenerAsync(id) no es null y tiene el mismo Titulo */ }
[Fact] public async Task Guardar_DosVecesMismoId_Actualiza() { /* ObtenerTodosAsync().Count == 1, Titulo nuevo */ }
[Fact] public async Task Borrar_QuitaLaEntidad() { /* ObtenerAsync(id) == null */ }
[Fact] public async Task ReemplazarTodos_DejaSoloLasNuevas() { /* había 2, reemplaza con 1 → Count == 1 */ }

// ConfiguracionServiceTests
[Fact]
public async Task Inicializar_SinConfiguracionGuardada_UsaValoresPorDefecto()
{
    var svc = new ConfiguracionService(new AlmacenConfiguracionEnMemoria());
    await svc.InicializarAsync();
    Assert.Equal(7, svc.Actual.DiasHastaArchivar);
    Assert.Equal(new TimeOnly(9, 0), svc.Actual.HoraAvisoTodoElDia);
    Assert.Equal(Tema.Sistema, svc.Actual.Tema);
    Assert.Equal(VistaInicio.DosSemanas, svc.Actual.VistaInicio);
    Assert.False(svc.Actual.BarraLateralFijada);
    Assert.Equal("", svc.Actual.NombreUsuario);
}

[Fact]
public async Task Actualizar_PersisteYSobreviveAUnaNuevaInstancia()   // Review Focus 5
{
    var almacen = new AlmacenConfiguracionEnMemoria();
    var a = new ConfiguracionService(almacen); await a.InicializarAsync();
    await a.ActualizarAsync(c => c with { BarraLateralFijada = true });
    var b = new ConfiguracionService(almacen); await b.InicializarAsync();
    Assert.True(b.Actual.BarraLateralFijada);
}

[Fact]
public async Task Actualizar_DisparaCambio()
{ /* suscribirse a Cambio, ActualizarAsync → el contador pasa a 1 */ }
```

- [ ] **Step 2: Correr los tests y verificar que fallan**

Run: `dotnet test --filter "RepositorioEnMemoriaTests|ConfiguracionServiceTests"`
Expected: error de compilación (tipos inexistentes).

- [ ] **Step 3: Implementar las interfaces, las versiones en memoria, `Configuracion` y `ConfiguracionService`**

- [ ] **Step 4: Correr los tests y verificar que pasan**

Run: `dotnet test --filter "RepositorioEnMemoriaTests|ConfiguracionServiceTests"`
Expected: 7 passed.

- [ ] **Step 5: Implementar `acordate-db.js`, `RepositorioIndexedDb<T>`, `AlmacenConfiguracionIndexedDb` y el registro en `Program.cs`**

`IJSRuntime` serializa en camelCase, por eso el `keyPath` es `"id"`.

- [ ] **Step 6: Verificación manual en el navegador**

Run: `dotnet run --project src/Acordate`. Abrir la URL `https://localhost:...` que muestra la consola, en Edge. En DevTools → Application → IndexedDB:
Expected: existe la base `acordate` con los stores `recordatorios`, `notas` y `config`, sin errores en la consola.

- [ ] **Step 7: Commit**

```powershell
git add -A
git commit -m "feat: almacenamiento IndexedDB y servicio de configuración"
```

---

### Task 4: Temas claro, oscuro y según el sistema

**Files:**
- Create: `src/Acordate/Services/TemaService.cs`, `Services/TemaResolver.cs`, `Theme/AcordateTheme.cs`, `wwwroot/js/acordate-tema.js`, `wwwroot/css/acordate.css`
- Modify: `src/Acordate/Program.cs`, `wwwroot/index.html` (enlazar `css/acordate.css` y el CSS/JS de MudBlazor)
- Test: `tests/Acordate.Tests/Services/TemaServiceTests.cs`

**Interfaces:**
- Consumes: `ConfiguracionService`, `Tema` (Task 3).
- Produces:
  - `static class TemaResolver { static bool EsOscuro(Tema tema, bool sistemaOscuro) }`
  - `interface IPreferenciaSistema { Task<bool> EsOscuroAsync(); Task SuscribirAsync(Func<bool, Task> alCambiar); }`, con una implementación JS (`PreferenciaSistemaJs`) que usa `matchMedia('(prefers-color-scheme: dark)')`.
  - `interface ITemaDom { Task AplicarAsync(bool esOscuro); }`, con una implementación JS (`TemaDomJs`) que llama a `aplicar(...)` de `acordate-tema.js`.
  - `sealed class TemaService(ConfiguracionService cfg, IPreferenciaSistema sistema, ITemaDom dom)`:
    - `bool EsOscuro { get; }`
    - `Task InicializarAsync()`
    - `event Action? Cambio`

    Se recalcula cuando cambia la configuración o la preferencia del sistema, y llama a `dom.AplicarAsync` cada vez que `EsOscuro` cambia.
  - En `Program.cs`: `IPreferenciaSistema`, `ITemaDom` y `TemaService` como singletons. `TemaService.InicializarAsync()` se llama después de `ConfiguracionService.InicializarAsync()` y antes de `RunAsync()`.
  - `static class AcordateTheme { static MudTheme Tema }`: paletas claro y oscuro de MudBlazor con los colores de Global Constraints. `Primary` = `#0c66e4` en claro y `#85b8ff` en oscuro.
  - CSS (`acordate.css`):
    - Variables `--ac-fondo`, `--ac-panel`, `--ac-card`, `--ac-texto`, `--ac-texto2`, `--ac-linea`, `--ac-hoy`, `--ac-hoy-texto` en `:root`, y sus valores oscuros bajo `.tema-oscuro`.
    - Variables de importancia `--ac-imp-baja` `#4bce97`, `--ac-imp-media` `#f5cd47`, `--ac-imp-alta` `#f5a623`, `--ac-imp-urgente` `#e2483d`.
  - JS `acordate-tema.js`: `aplicar(esOscuro)` hace toggle de la clase `tema-oscuro` en `document.documentElement`, más las funciones del `matchMedia`.

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
[Theory]
[InlineData(Tema.Claro, true, false)]
[InlineData(Tema.Oscuro, false, true)]
[InlineData(Tema.Sistema, true, true)]
[InlineData(Tema.Sistema, false, false)]
public void Resolver(Tema tema, bool sistemaOscuro, bool esperado) =>
    Assert.Equal(esperado, TemaResolver.EsOscuro(tema, sistemaOscuro));

[Fact]
public async Task TemaSistema_SigueElCambioDelSistemaSinRecargar()   // Review Focus 4
{
    var sistema = new PreferenciaSistemaFalsa(oscuro: false);
    var cfg = new ConfiguracionService(new AlmacenConfiguracionEnMemoria()); await cfg.InicializarAsync();
    var tema = new TemaService(cfg, sistema, new TemaDomFalso()); await tema.InicializarAsync();
    Assert.False(tema.EsOscuro);
    await sistema.SimularCambio(true);
    Assert.True(tema.EsOscuro);
}

[Fact]
public async Task CambiarConfiguracionAOscuro_ActualizaYDisparaCambio() { /* ActualizarAsync(Tema = Oscuro) → EsOscuro == true y Cambio se disparó */ }
```

`PreferenciaSistemaFalsa` y `TemaDomFalso` (registra el último valor aplicado) son dobles de prueba que viven en el proyecto de tests.

- [ ] **Step 2: Correr los tests y verificar que fallan**

Run: `dotnet test --filter TemaServiceTests`
Expected: error de compilación.

- [ ] **Step 3: Implementar `TemaResolver`, `TemaService`, `PreferenciaSistemaJs`, `TemaDomJs`, `AcordateTheme`, `acordate-tema.js` y `acordate.css`, y registrar `builder.Services.AddMudServices()` en `Program.cs`**

- [ ] **Step 4: Correr los tests y verificar que pasan**

Run: `dotnet test --filter TemaServiceTests`
Expected: 6 passed.

- [ ] **Step 5: Commit**

```powershell
git add -A
git commit -m "feat: temas claro/oscuro/sistema con variables CSS y tema MudBlazor"
```

---

### Task 5: Layout y barra lateral

**Files:**
- Create: `src/Acordate/Layout/Sidebar.razor`, `Layout/Sidebar.razor.css`, `Layout/NavItems.cs`
- Create: `src/Acordate/Pages/Calendario.razor`, `Pages/Recordatorios.razor`, `Pages/Notas.razor` (placeholders con el título de la página)
- Modify: `src/Acordate/Layout/MainLayout.razor` (+ `.razor.css`), `src/Acordate/Pages/Home.razor` → renombrar a `Pages/Inicio.razor`, `_Imports.razor`
- Test: `tests/Acordate.Tests/Layout/SidebarTests.cs`

**Interfaces:**
- Consumes: `ConfiguracionService` (Task 3), `TemaService` (Task 4).
- Produces:
  - `sealed record NavItem(string Titulo, string Icono, string Ruta)`.
  - `static class NavItems { static IReadOnlyList<NavItem> Principales }`, en este orden:
    - Inicio `/`
    - Calendario `/calendario`
    - Recordatorios `/recordatorios`
    - Notas `/notas`
  - Ruta de Configuración: `/configuracion`.
  - `Sidebar.razor`, sin parámetros:
    - Contenedor raíz `<nav class="sidebar">`, con la clase adicional `fijada` cuando `Configuracion.BarraLateralFijada`.
    - Botón de fijar con `data-test="fijar"`, texto "Fijar abierta" / "Desfijar".
    - Link a Configuración con `data-test="configuracion"`, al final.
  - `MainLayout.razor` incluye:
    - `MudThemeProvider` (`Theme=AcordateTheme.Tema`, `IsDarkMode=TemaService.EsOscuro`), `MudPopoverProvider`, `MudDialogProvider` y `MudSnackbarProvider`.
    - Un `<div class="app">` con `Sidebar` y `<main class="contenido">`.
    - `.contenido` usa `margin-left: 56px`, o `220px` cuando la barra está fijada.

- [ ] **Step 1: Escribir los tests que fallan (bUnit)**

```csharp
[Fact]
public void Muestra_LasCuatroSeccionesYConfiguracion()
{
    // render Sidebar → 4 <a> con los títulos de NavItems.Principales en orden, y [data-test=configuracion] con href "configuracion"
}

[Fact]
public async Task ClickEnFijar_GuardaLaPreferenciaYAgregaClaseFijada()   // Review Focus 5
{
    // render con ConfiguracionService sobre AlmacenConfiguracionEnMemoria
    // click [data-test=fijar] → cfg.Actual.BarraLateralFijada == true, nav tiene clase "fijada", texto "Desfijar"
}

[Fact]
public void ConPreferenciaFijadaGuardada_ArrancaFijada()
{ /* cfg inicializada con BarraLateralFijada = true → nav tiene clase "fijada" al primer render */ }
```

- [ ] **Step 2: Correr los tests y verificar que fallan**

Run: `dotnet test --filter SidebarTests`
Expected: error de compilación.

- [ ] **Step 3: Implementar `NavItems`, `Sidebar`, `MainLayout` y las páginas placeholder**

El comportamiento visual sale de la maqueta (`docs/maqueta-inicio.html`):
- Minimizada: 56 px, solo íconos.
- Con `:hover` se expande a 220 px **por encima** del contenido (`position: fixed`, `z-index`), con una transición de `width` de .18s.
- Con `.fijada` queda en 220 px y el contenido se corre.
- Ítem activo: fondo `--ac-hoy` y texto `--ac-hoy-texto`.
- Los links usan `NavLink` (con `Match="NavLinkMatch.All"` para Inicio). Los íconos son de MudBlazor (`Icons.Material.Outlined.*`).

- [ ] **Step 4: Correr los tests y verificar que pasan**

Run: `dotnet test --filter SidebarTests`
Expected: 3 passed.

- [ ] **Step 5: Verificación visual**

Run: `dotnet run --project src/Acordate`. Abrir en Edge.
Expected:
- La barra está minimizada, se expande con el mouse y se superpone sin mover el contenido.
- "Fijar abierta" la bloquea, y al recargar (F5) sigue fijada.
- Las 4 rutas navegan.
- Se ve igual a la maqueta.

- [ ] **Step 6: Commit**

```powershell
git add -A
git commit -m "feat: layout con barra lateral expandible y fijable"
```

---

### Task 6: Encabezado del Inicio (saludo y fecha)

**Files:**
- Create: `src/Acordate/Services/Saludo.cs`
- Modify: `src/Acordate/Pages/Inicio.razor` (+ `Inicio.razor.css`), `Program.cs` (registrar `TimeProvider.System`)
- Test: `tests/Acordate.Tests/Services/SaludoTests.cs`

**Interfaces:**
- Consumes: `ConfiguracionService` (Task 3).
- Produces:
  - `static class Saludo` (namespace `Acordate.Services`), con:
    - `static string Para(TimeOnly hora, string nombre)`
    - `static string FechaLarga(DateOnly fecha)`
  - `Inicio.razor` inyecta `TimeProvider` y muestra el saludo y la fecha sobre `--ac-fondo`, en blanco, como en la maqueta. El resto del Inicio (calendario y paneles) es de la fase 3.

- [ ] **Step 1: Escribir los tests que fallan**

Rangos (decisión del implementador, el diseño solo dice "según la hora"): **05:00–12:59** "Buen día", **13:00–19:59** "Buenas tardes", **20:00–04:59** "Buenas noches".

```csharp
[Theory]
[InlineData(5, 0, "Buen día, Matías")]
[InlineData(12, 59, "Buen día, Matías")]
[InlineData(13, 0, "Buenas tardes, Matías")]
[InlineData(19, 59, "Buenas tardes, Matías")]
[InlineData(20, 0, "Buenas noches, Matías")]
[InlineData(4, 59, "Buenas noches, Matías")]
public void Para_SegunHora(int h, int m, string esperado) =>
    Assert.Equal(esperado, Saludo.Para(new TimeOnly(h, m), "Matías"));

[Theory]                                                           // Review Focus 2
[InlineData("")]
[InlineData("   ")]
public void Para_SinNombre_NoDejaComaColgando(string nombre) =>
    Assert.Equal("Buenas tardes", Saludo.Para(new TimeOnly(15, 0), nombre));

[Fact]
public void FechaLarga_EnEspanolConDiaCapitalizado() =>
    Assert.Equal("Miércoles 9 de diciembre", Saludo.FechaLarga(new DateOnly(2026, 12, 9)));
```

- [ ] **Step 2: Correr los tests y verificar que fallan**

Run: `dotnet test --filter SaludoTests`
Expected: error de compilación.

- [ ] **Step 3: Implementar `Saludo`**

`FechaLarga` usa arrays propios de días y meses en español. No depende de la cultura del navegador ni de los datos ICU de Blazor WASM.

- [ ] **Step 4: Correr los tests y verificar que pasan**

Run: `dotnet test --filter SaludoTests`
Expected: 9 passed.

- [ ] **Step 5: Usar `Saludo` en `Inicio.razor` y verificar en el navegador**

Expected: se ve "Buenas tardes" (sin nombre todavía) y la fecha de hoy, en blanco sobre el fondo azul.

- [ ] **Step 6: Commit**

```powershell
git add -A
git commit -m "feat: saludo y fecha en el encabezado del Inicio"
```

---

### Task 7: Página de Configuración (General y Diseño)

**Files:**
- Create: `src/Acordate/Pages/Configuracion.razor` (+ `.razor.css`), `Components/Configuracion/SeccionGeneral.razor`, `Components/Configuracion/SeccionDiseno.razor`, `Components/Configuracion/SeccionProximamente.razor`
- Test: `tests/Acordate.Tests/Pages/ConfiguracionPageTests.cs`

**Interfaces:**
- Consumes: `ConfiguracionService` (Task 3), `Tema` (Task 3).
- Produces:
  - Ruta `/configuracion`.
  - Lista de categorías a la izquierda, con `data-test="cat-{clave}"`, en este orden: `general` "General", `pestanas` "Pestañas", `diseno` "Diseño", `notificaciones` "Notificaciones", `integraciones` "Integraciones", `datos` "Datos". Contenido de la categoría elegida a la derecha.
  - **General:**
    - Nombre para el saludo (`data-test="nombre"`).
    - Días hasta archivar (numérico, mínimo 1).
    - Hora de aviso "todo el día".
    - Primer día de la semana.
  - **Diseño:** selector Claro / Oscuro / Según el sistema (`data-test="tema"`).
  - **Pestañas:** por ahora solo "Vista por defecto del Inicio" (2 semanas / Mes). Mostrar, ocultar y reordenar las pestañas queda para una fase posterior.
  - **Notificaciones** e **Integraciones:** `SeccionProximamente`, con el texto "Disponible en una próxima versión".
  - **Datos:** se completa en la Task 8.
  - Cada cambio se guarda en el momento con `ConfiguracionService.ActualizarAsync`, sin botón Guardar.

- [ ] **Step 1: Escribir los tests que fallan (bUnit)**

Setup del contexto bUnit:
- `Services.AddMudServices()`
- `JSInterop.Mode = JSRuntimeMode.Loose`
- `ConfiguracionService` sobre `AlmacenConfiguracionEnMemoria`
- `MudPopoverProvider` renderizado

```csharp
[Fact] public void MuestraLasSeisCategoriasEnOrden() { /* data-test cat-general … cat-datos, en orden */ }
[Fact] public void ArrancaEnGeneral() { /* [data-test=nombre] existe */ }
[Fact] public async Task CambiarNombre_SeGuardaAlInstante() { /* Change("Matías") → cfg.Actual.NombreUsuario == "Matías" */ }
[Fact] public async Task ElegirTemaOscuro_SeGuarda() { /* click cat-diseno, elegir Oscuro → cfg.Actual.Tema == Tema.Oscuro */ }
[Fact] public async Task DiasHastaArchivar_RechazaCeroYMantieneElValorAnterior() { /* ingresar 0 → sigue en 7 */ }
```

- [ ] **Step 2: Correr los tests y verificar que fallan**

Run: `dotnet test --filter ConfiguracionPageTests`
Expected: error de compilación o FAIL.

- [ ] **Step 3: Implementar la página y las secciones**

Usar los controles de MudBlazor (`MudTextField`, `MudNumericField`, `MudTimePicker`, `MudSelect`, `MudRadioGroup`) dentro de paneles con el estilo `--ac-panel`.

- [ ] **Step 4: Correr los tests y verificar que pasan**

Run: `dotnet test --filter ConfiguracionPageTests`
Expected: 5 passed.

- [ ] **Step 5: Verificación en el navegador**

Expected:
- Al poner el nombre "Matías", el Inicio saluda "Buenas tardes, Matías".
- Al cambiar el tema a Oscuro, toda la app cambia de colores al instante.
- Después de F5 todo se mantiene.

- [ ] **Step 6: Commit**

```powershell
git add -A
git commit -m "feat: página de Configuración con General, Pestañas y Diseño"
```

---

### Task 8: Datos — exportar e importar backup JSON

**Files:**
- Create: `src/Acordate/Services/BackupService.cs`, `Models/Backup.cs`, `Components/Configuracion/SeccionDatos.razor`, `wwwroot/js/acordate-util.js`
- Test: `tests/Acordate.Tests/Services/BackupServiceTests.cs`

**Interfaces:**
- Consumes: `IRepositorio<Recordatorio>`, `IRepositorio<Nota>`, `ConfiguracionService` (Task 3), `Recordatorio`, `Nota` (Task 2).
- Produces:
  - `sealed record Backup(int Version, DateTime ExportadoEn, List<Recordatorio> Recordatorios, List<Nota> Notas, Configuracion? Configuracion)`, con `const int VersionActual = 1`.
  - `sealed record ResultadoImportacion(bool Exito, string? Error, int Recordatorios, int Notas)`.
  - `sealed class BackupService(IRepositorio<Recordatorio> recordatorios, IRepositorio<Nota> notas, ConfiguracionService cfg, TimeProvider tiempo)`:
    - `Task<string> ExportarAsync()`: JSON indentado, camelCase.
    - `Task<ResultadoImportacion> ImportarAsync(string json)`
  - JS `acordate-util.js`: `descargarArchivo(nombre, contenido)`. El nombre del archivo es `acordate-backup-yyyy-MM-dd.json`.
  - `SeccionDatos.razor`:
    - Botón "Exportar backup".
    - `InputFile` "Importar backup", que pide confirmación antes de reemplazar ("Esto reemplaza todos tus datos actuales").
    - Snackbar con el resultado.
    - Texto "El Archivo estará disponible en la fase de Recordatorios".
    - Botón "Borrar todo" con doble confirmación (llama a `ReemplazarTodosAsync([])` en ambos repositorios y a `cfg.ReemplazarAsync(new())`).

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
[Fact]
public async Task ExportarEImportar_IdaYVuelta_ConservaTodo()
{ /* 2 recordatorios (uno con Historial y DiasCompletados) + 1 nota + NombreUsuario="Matías";
     exportar → borrar todo → importar → mismos Ids, Historial[0].Texto, DiasCompletados, nombre */ }

[Theory]                                                           // Review Focus 1
[InlineData("esto no es json")]
[InlineData("{\"version\": 99, \"recordatorios\": [], \"notas\": []}")]
[InlineData("")]
public async Task Importar_Invalido_DevuelveErrorYNoTocaLosDatos(string json)
{ /* había 1 recordatorio y nombre "Matías" → Exito == false, Error no vacío, sigue habiendo 1 recordatorio y el nombre "Matías" */ }

[Fact]                                                             // Review Focus 3
public async Task Importar_SinConfiguracionNiCamposOpcionales_UsaValoresPorDefecto()
{ /* json {"version":1,"exportadoEn":"2026-12-09T00:00:00","recordatorios":[{"id":"…","titulo":"x"}],"notas":[]}
     → Exito, cfg.Actual.DiasHastaArchivar == 7, recordatorio.Historial no es null (vacío), DiasCompletados no es null */ }

[Fact]
public async Task Exportar_IncluyeVersionActual()
{ /* JSON contiene "version": 1 */ }
```

- [ ] **Step 2: Correr los tests y verificar que fallan**

Run: `dotnet test --filter BackupServiceTests`
Expected: error de compilación.

- [ ] **Step 3: Implementar `BackupService.ImportarAsync`**

Primero se valida todo y recién después se escribe:
1. Deserializar dentro de `try`. Si falla → `Error = "El archivo no es un backup válido de Acordate."`.
2. Si `Version > VersionActual` → `Error = "Este backup es de una versión más nueva de Acordate."`.
3. Normalizar: colecciones nulas → vacías; `Configuracion` nula → `new Configuracion()`.
4. Recién entonces llamar a `ReemplazarTodosAsync` en los dos repositorios y a `cfg.ReemplazarAsync(...)`.

- [ ] **Step 4: Correr los tests y verificar que pasan**

Run: `dotnet test --filter BackupServiceTests`
Expected: 6 passed.

- [ ] **Step 5: Implementar `SeccionDatos` y `acordate-util.js`, y verificar en el navegador**

Expected:
- "Exportar backup" descarga `acordate-backup-2026-12-09.json`.
- Al importar ese archivo, los datos quedan igual.
- Al importar un `.txt` cualquiera, aparece el snackbar de error y los datos no cambian.

- [ ] **Step 6: Correr la suite completa**

Run: `dotnet test`
Expected: todos los tests pasan (41).

- [ ] **Step 7: Commit**

```powershell
git add -A
git commit -m "feat: exportar, importar y borrar datos desde Configuración"
```
