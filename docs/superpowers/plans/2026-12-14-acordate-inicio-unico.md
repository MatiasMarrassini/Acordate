# Un solo inicio de sesión con Google — plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Un solo «Entrar con Google» que pide Drive y Calendar juntos, y un interruptor de Calendar en Cuenta y sincronización que viaja con la cuenta.

**Architecture:** Una `SesionGoogle` por dispositivo guarda el único token y los permisos dados. `ClienteDrive` y `ClienteGoogle` le piden el token en vez de pedirlo cada uno. `GoogleCalendarService` arranca solo con la sesión activa y la preferencia `UsarCalendarGoogle`, que viaja en la configuración. La sección Integraciones se funde en Cuenta y sincronización.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9.15, Google Identity Services (modelo de token), xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-14-acordate-inicio-unico-design.md`

## Global Constraints

- **Permisos:** `drive.appdata`, `calendar.readonly` y `calendar.app.created`, con las constantes `ClienteDrive.Permiso` y `ClienteGoogle.Permisos`, que no cambian.
- **Textos de la pantalla:** en castellano rioplatense, con el tono de los que ya hay en `SeccionCuenta.razor`.
- **Matías no vuelve a entrar:** un dispositivo con `GoogleConectado = true` y la sesión de Drive activa queda con Calendar prendido, sin pedir nada.
- **Nada nuevo en el backup ni en Drive** más allá de `UsarCalendarGoogle`. Los permisos dados son del dispositivo.
- **Tests:** se corren con `.superpowers/sdd/t.sh [filtro]` y la suite completa queda en verde al final de cada tarea.

## Review Focus

1. **Permiso de Calendar destildado:** entrar funciona, Drive sincroniza y el interruptor de Calendar muestra «Falta permiso», no un error genérico.
2. **Interruptor prendido en otro dispositivo:** al bajar por Drive, este dispositivo arranca Calendar sin abrir ventanas. Si no tiene el permiso, queda en «Falta permiso».
3. **Renovación en silencio:** no pide permisos que no se dieron. Si los pidiera, GIS falla en silencio y deja a Drive en «Reconectar».
4. **«Salir» con Calendar prendido:** apaga Calendar en este dispositivo pero no cambia `UsarCalendarGoogle`, así los demás siguen igual.
5. **Apagar Calendar:** no revoca el token, así Drive sigue andando.

---

### Task 1: Sesión única de Google

**Files:**
- Create: `src/Acordate/Services/Google/SesionGoogle.cs`, `src/Acordate/Services/Google/PuertaGis.cs`
- Modify: `src/Acordate/wwwroot/js/acordate-google.js` (`pedirToken` también devuelve `scope`, los permisos que Google dio), `Services/Sync/ClienteDrive.cs`, `Services/Google/ClienteGoogle.cs`, `Models/Borrado.cs` (`EstadoSync.PermisosGoogle`), `Program.cs`
- Test: `tests/Acordate.Tests/Services/SesionGoogleTests.cs`

**Interfaces:**
- Produces:
  - `IPuertaGis`:
    - `Task<RespuestaGis?> PedirAsync(string clientId, string permisos, bool interactivo)`
    - `Task RevocarAsync(string token)`
    - `record RespuestaGis(string? Token, int ExpiraEnSeg, string? Error, string? Scope)`
    - La implementación real es `PuertaGis`, sobre el módulo JS.
  - `SesionGoogle(IPuertaGis gis, IConfiguration config, IAlmacenSync almacen, TimeProvider tiempo)`:
    - `bool Configurado`
    - `Task<string?> TokenAsync(string permisos, bool interactivo)`: devuelve null si no hay token con esos permisos.
    - `Task<bool> EntrarAsync()`: pide los tres permisos con ventana. Devuelve false si se canceló o si falta `drive.appdata`.
    - `bool Tiene(string permisos)`
    - `Task RevocarAsync()`
    - `const string Todos` = `ClienteDrive.Permiso + " " + ClienteGoogle.Permisos`.
    - Lanza `ErrorSesionGoogle(Error = "red")` cuando no se pudo cargar Google. Los clientes lo traducen a `ErrorDrive(null, …)` y `ErrorGoogle(null, …)`.
  - `ClienteDrive` y `ClienteGoogle` reciben `SesionGoogle` en lugar de `IJSRuntime` para el token:
    - `ClienteDrive.PedirTokenAsync(true)` → `EntrarAsync`.
    - `ClienteDrive.PedirTokenAsync(false)` → `TokenAsync(Permiso, false)`.
    - `ClienteGoogle.PedirTokenAsync(i)` → `TokenAsync(Permisos, i)`.
    - `RevocarAsync` de los dos → `SesionGoogle.RevocarAsync`.

- [ ] **Step 1: Write the failing tests** in `SesionGoogleTests.cs`, con un `PuertaGisFalsa` que devuelve respuestas armadas y anota cada pedido (`clientId`, `permisos`, `interactivo`):
  - `EntrarAsync_PideLosTresPermisosConVentana`: verifica que el único pedido fue `(permisos: SesionGoogle.Todos, interactivo: true)`.
  - `EntrarAsync_SinDrive_DevuelveFalse`: con `Scope` sin `drive.appdata`, devuelve `false` y `Tiene(ClienteDrive.Permiso)` es `false`.
  - `EntrarAsync_GuardaLosPermisosDados`: con `Scope` = drive + `calendar.readonly` (sin `app.created`):
    - `Tiene(ClienteGoogle.Permisos)` es `false`;
    - `(await almacen.LeerAsync()).PermisosGoogle` contiene los dos permisos dados.
  - `TokenAsync_EnSilencio_PideSoloLosPermisosDados`: con `PermisosGoogle = [drive]` y sin token en memoria, `TokenAsync(ClienteDrive.Permiso, false)` hace un pedido `(permisos: "…drive.appdata", interactivo: false)`.
  - `TokenAsync_PermisoNoDado_EnSilencio_DevuelveNullSinPedir`: `TokenAsync(ClienteGoogle.Permisos, false)` sin esos permisos devuelve null y no hace ningún pedido.
  - `TokenAsync_PermisoNoDado_ConVentana_PideSoloEsos`: el pedido es `(ClienteGoogle.Permisos, true)` y, si Google los da, quedan sumados a `PermisosGoogle`.
  - `TokenAsync_TokenVigente_NoVuelveAPedir`: dos llamadas seguidas hacen un solo pedido.
  - `RevocarAsync_BorraTokenYPermisos`.

- [ ] **Step 2: Run to verify RED.** Run: `.superpowers/sdd/t.sh SesionGoogle`. Expected: error de compilación (`SesionGoogle` no existe).

- [ ] **Step 3: Implement**
  - `SesionGoogle` y `PuertaGis`.
  - El JS devuelve `scope: r.scope`.
  - Agregar `EstadoSync.PermisosGoogle` (`IReadOnlyList<string>`, por defecto vacío), escrito con `AlmacenSync` vía `RegistroBorrados.ActualizarAsync` o el almacén. Mismo cuidado que hoy: no pisar `Borrados`.
  - Cambiar los dos clientes y registrar en `Program.cs` `IPuertaGis` → `PuertaGis` y `SesionGoogle` como singletons.
  - El token se pide para el conjunto de permisos ya dados (`PermisosGoogle`) y vale para todos. Un pedido con ventana suma permisos, porque GIS usa `include_granted_scopes`.

- [ ] **Step 4: Run to verify GREEN.** Run: `.superpowers/sdd/t.sh SesionGoogle`, luego `.superpowers/sdd/t.sh`. Expected: todo en verde.

- [ ] **Step 5: Commit** `feat(google): una sola sesión con todos los permisos`.

### Task 2: La preferencia de Calendar viaja con la cuenta

**Files:**
- Modify: `Models/Configuracion.cs` (`UsarCalendarGoogle`, bool, viaja), `Services/Google/GoogleCalendarService.cs`, `Services/Sync/SincronizacionDrive.cs` (`SalirAsync` revoca siempre)
- Test: `tests/Acordate.Tests/Services/GoogleCalendarServiceTests.cs`, `SincronizacionDriveTests.cs`, `CombinadorSyncTests.cs`

**Interfaces:**
- Consumes: Task 1 (`ClienteGoogle.PedirTokenAsync` devuelve false sin permiso de Calendar; los falsos siguen igual).
- Produces, en `GoogleCalendarService`:
  - `bool FaltaPermiso`: con la preferencia prendida, sesión activa y `PedirTokenAsync(false)` en false. Se muestra como estado `Reconectar`.
  - `Task PrenderAsync()`: el interruptor en on. Hace lo de `ConectarAsync` y además guarda `UsarCalendarGoogle = true`.
  - `Task ApagarAsync()`: el interruptor en off. Guarda `UsarCalendarGoogle = false`, `GoogleConectado = false`, vacía la caché y no revoca. **Conserva** `CalendarioAcordateId`.
  - `Task DetenerEnDispositivoAsync()`: para «Salir». `GoogleConectado = false`, caché vacía; no toca `UsarCalendarGoogle`.
  - `ConectarAsync`, `ReconectarAsync` y `DesconectarAsync` se renombran o quedan como alias de los anteriores, como convenga a la Task 4.

- [ ] **Step 1: Write the failing tests**
  - `IniciarAsync_PreferenciaPrendida_SesionActiva_Arranca`: `UsarCalendarGoogle = true`, `EstadoSync.Activa = true` y el cliente con token dejan `Estado == Conectado` y `GoogleConectado == true`.
  - `IniciarAsync_PreferenciaPrendida_SinSesion_NoArranca`: con `Activa = false` queda `Desconectado`.
  - `IniciarAsync_PreferenciaPrendida_SinPermiso_FaltaPermiso`: el cliente sin token deja `Estado == Reconectar` y `FaltaPermiso == true`.
  - `IniciarAsync_Legado_GoogleConectadoConSesion_PrendePreferencia`: con `GoogleConectado = true`, `UsarCalendarGoogle = false` y `Activa = true` queda `UsarCalendarGoogle == true` y `Estado == Conectado`.
  - `ApagarAsync_GuardaPreferenciaYConservaCalendarioAcordate`: `CalendarioAcordateId` sigue con su valor, `UsarCalendarGoogle == false` y el cliente no recibió `RevocarAsync`.
  - `DetenerEnDispositivoAsync_NoTocaLaPreferencia`.
  - `PreferenciaLlegaPorSync_Arranca`: con el servicio en `Desconectado`, `cfg.ReemplazarDesdeSyncAsync(c => c with { UsarCalendarGoogle = true })` lo deja en `Conectado` sin ventanas, con todas las llamadas del cliente en `interactivo: false`.
  - `PreferenciaApagadaPorSync_Frena`.
  - En `CombinadorSyncTests`: `UsarCalendarGoogle_Viaja`, que verifica que `ConfigViajera.Extraer` lo conserva.
  - En `SincronizacionDriveTests`: `SalirAsync_RevocaSiempre`, aun con `GoogleConectado = true`. Reemplaza el test que esperaba no revocar.

- [ ] **Step 2: Run to verify RED.** Run: `.superpowers/sdd/t.sh "GoogleCalendarService|CombinadorSync|SincronizacionDrive"`. Expected: fallan por compilación o por aserción.

- [ ] **Step 3: Implement**
  - La regla para arrancar es `(sync is null || sync.Activa) && (UsarCalendarGoogle || GoogleConectado legado)`. Con `sync` null, como en los tests viejos, se comporta como hoy.
  - `GoogleCalendarService` escucha `cfg.Cambio`: si cambió `UsarCalendarGoogle`, arranca en silencio o frena. Si no hay sesión, no hace nada.
  - `SincronizacionDrive.SalirAsync` revoca siempre, porque la sesión es una sola y salir es salir de todo.

- [ ] **Step 4: Run to verify GREEN.** Run: el filtro del Step 2 y luego `.superpowers/sdd/t.sh`. Expected: todo en verde. Si hay tests viejos que asumían «Calendar sin Drive», se ajustan según el diseño y se anota cada uno como Ruling en el registro.

- [ ] **Step 5: Commit** `feat(google): la preferencia de Calendar viaja con la cuenta`.

### Task 3: Entrar y salir de las dos cosas juntas

**Files:**
- Create: `src/Acordate/Services/Google/CuentaGoogle.cs`
- Modify: `Program.cs`, `Components/Configuracion/SeccionDatos.razor` (usa `CuentaGoogle.SalirAsync`)
- Test: `tests/Acordate.Tests/Services/CuentaGoogleTests.cs`

**Interfaces:**
- Consumes: Task 1 y Task 2.
- Produces: `CuentaGoogle(SincronizacionDrive drive, GoogleCalendarService calendar)`:
  - `Task<ResultadoEntrar> EntrarAsync()`: `drive.EntrarAsync()` y, si quedó `Listo`, `calendar.IniciarAsync()`.
  - `Task ConfirmarEntrarAsync(bool sumarLocal)`: lo mismo para el aviso de juntar.
  - `Task SalirAsync()`: `calendar.DetenerEnDispositivoAsync()` y después `drive.SalirAsync()`.

- [ ] **Step 1: Write the failing tests**
  - `EntrarAsync_ConPreferenciaPrendida_ArrancaCalendar`.
  - `EntrarAsync_Cancelado_NoArrancaCalendar`.
  - `SalirAsync_FrenaCalendarYDrive`: queda `calendar.Estado == Desconectado`, Drive en `Desactivada` y `UsarCalendarGoogle` sin cambiar.

- [ ] **Step 2: Run to verify RED.** Run: `.superpowers/sdd/t.sh CuentaGoogle`. Expected: no compila.

- [ ] **Step 3: Implement** `CuentaGoogle`, registrarla y usarla en `SeccionDatos` para salir antes de borrar todo.

- [ ] **Step 4: Run to verify GREEN.** Run: `.superpowers/sdd/t.sh CuentaGoogle`, luego `.superpowers/sdd/t.sh`. Expected: verde.

- [ ] **Step 5: Commit** `feat(google): entrar y salir de Drive y Calendar juntos`.

### Task 4: Cuenta y sincronización con el interruptor de Calendar

**Files:**
- Modify: `Components/Configuracion/SeccionCuenta.razor` (+ `.razor.css`), `Pages/Configuracion.razor` (saca la categoría `integraciones`)
- Delete: `Components/Configuracion/SeccionIntegraciones.razor` (+ css si tiene)
- Test: mover los casos vigentes de `tests/Acordate.Tests/Components/IntegracionesTests.cs` a `SeccionCuentaTests.cs` y borrar el archivo viejo; ajustar el test del orden de categorías.

**Interfaces:**
- Consumes: `CuentaGoogle` (Task 3) y `GoogleCalendarService.PrenderAsync`, `ApagarAsync` y `FaltaPermiso` (Task 2).
- Produces, con estos `data-test`:
  - `interruptor-calendar`: un `input type=checkbox` con `role="switch"`;
  - `falta-permiso-calendar`;
  - `dar-permiso-calendar`;
  - y los que ya existían para la lista de calendarios, «Sincronizar», pendientes y errores (`calendario-@id`, `sincronizar-google`, `pendientes-google`, `error-google`, `ultima-sync`).

- [ ] **Step 1: Write the failing tests** en `SeccionCuentaTests.cs`:
  - `Dentro_MuestraInterruptorCalendar`.
  - `Interruptor_Prender_LlamaPrender`: el cliente falso da token, el estado queda `Conectado` y aparece la lista de calendarios.
  - `Interruptor_Apagar_OcultaCalendarios`.
  - `FaltaPermiso_MuestraAvisoYBoton`.
  - `Salir_UsaCuentaGoogle`: después de tocar `salir-cuenta`, Calendar queda `Desconectado`.
  - `Fuera_NoMuestraInterruptor`.
  - `Categorias_SinIntegraciones`: el test de orden ya no tiene `cat-integraciones`.

- [ ] **Step 2: Run to verify RED.** Run: `.superpowers/sdd/t.sh "SeccionCuenta|Configuracion"`. Expected: fallan.

- [ ] **Step 3: Implement**
  - El bloque de Calendar va debajo de la cuenta, con el texto de ayuda: «Tus recordatorios marcados «Enviar a Google» van al calendario «Acordate». Elegí qué calendarios querés ver; sus eventos son de solo lectura.»
  - «Entrar con Google», confirmar al juntar y «Salir» pasan por `CuentaGoogle`.
  - Borrar `SeccionIntegraciones` y su categoría.

- [ ] **Step 4: Run to verify GREEN.** Run: `.superpowers/sdd/t.sh`. Expected: toda la suite en verde.

- [ ] **Step 5: Verificar en el navegador**
  - Reiniciar el preview `acordate` y abrir Configuración.
  - Debe haber una sola sección «Cuenta y sincronización» y ninguna «Integraciones».
  - La consola no debe mostrar errores nuevos.
  - No se puede probar el inicio de sesión real: lo prueba Matías.

- [ ] **Step 6: Commit** `feat(cuenta): Calendar dentro de Cuenta y sincronización`.
