# Acordate fase 6a (Google Calendar: conectar y leer) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Conectar Acordate con la cuenta de Google y mostrar en el Inicio y en el Calendario los eventos de los calendarios que el usuario elija. Esos eventos son de solo lectura, se guardan en un caché local para verlos sin conexión y pueden avisar como opción.

**Alcance:** la fase 6 de §14 se parte en dos.
- **6a (este plan):** conectar y leer.
- **6b (plan aparte):** escribir. Incluye el calendario "Acordate", mandar recordatorios, el ciclo de vida de los eventos, las RRULE, traer los cambios hechos en Google al calendario "Acordate", los conflictos y la cola sin conexión.

Cada parte termina con algo usable. La 6b se apoya en el cliente, en el estado de conexión y en el caché que deja la 6a.

**Architecture:**
- **`IClienteGoogle`** separa al resto de la app de Google.
  - La implementación real, `ClienteGoogle`, pide el token con Google Identity Services (un módulo JS) y llama a la API REST de Calendar v3 con `HttpClient`.
  - Los tests usan `ClienteGoogleFalso`.
- **`GoogleCalendarService`** maneja:
  - el estado de la conexión;
  - qué calendarios se eligieron;
  - el caché `EventoExterno` en IndexedDB, que es un store nuevo y requiere pasar la base a la versión 2;
  - la sincronización.
- **`TareasPeriodicas`** dispara la sincronización cada 5 minutos.
- **Vistas:**
  - el Inicio y el Calendario reciben los eventos externos como un parámetro aparte;
  - la tarjeta de detalle de un evento ofrece "Crear recordatorio a partir de este evento";
  - `CalculadorAvisos` suma los avisos de esos eventos 10 minutos antes, solo si la opción está activa.

**Tech Stack:** .NET 10, Blazor WASM, MudBlazor 9.15, Google Identity Services (token model), Google Calendar API v3 (REST), xUnit + bUnit 2.15, `FakeTimeProvider`.

**Spec:** `docs/diseno.md` §11.2 (Qué se trae, solo lectura, eventos traídos, frecuencia), §5 (OAuth sin backend), §7 y §9 (los chips de Google usan el color de su calendario) y §8.4 (avisos).

## Preparación (la hace Matías y no bloquea la ejecución)

Para probar con Google de verdad hace falta un Client ID de OAuth:
1. Entrá a https://console.cloud.google.com y creá un proyecto, por ejemplo "Acordate".
2. En **APIs y servicios → Biblioteca**, habilitá **Google Calendar API**.
3. En **Pantalla de consentimiento de OAuth**:
   - elegí tipo **Externo**, modo **Prueba**;
   - agregá tu mail en **Usuarios de prueba**;
   - en permisos, agregá `.../auth/calendar.readonly`.
4. En **Credenciales → Crear credenciales → ID de cliente de OAuth**:
   - tipo **Aplicación web**;
   - en **Orígenes de JavaScript autorizados**, agregá `http://localhost:5278` (y más adelante la URL de GitHub Pages).
5. Copiá el Client ID (termina en `.apps.googleusercontent.com`) en `src/Acordate/wwwroot/appsettings.json`, en `Google:ClientId`.

El Client ID de una app que corre en el navegador es público por diseño y se puede commitear. Es distinto de un *client secret*, que esta app no usa.

Sin Client ID la app sigue funcionando igual. Configuración → Integraciones explica que falta configurarlo.

## Global Constraints

- **Solo lectura.** Esta fase no crea, modifica ni borra nada en Google. El único permiso que pide es `https://www.googleapis.com/auth/calendar.readonly`, que también alcanza para listar los calendarios. La 6b va a pedir permisos extra de forma incremental (`include_granted_scopes`).
- **Token:**
  - vive solo en memoria y no se persiste;
  - dura alrededor de 1 hora;
  - antes de cada sincronización, si venció o vence en menos de 2 minutos, se intenta renovar en silencio (`prompt: ''`);
  - si la renovación falla, el estado pasa a `Reconectar` y se espera un clic del usuario en "Reconectar". La sincronización automática nunca abre ventanas emergentes.
- **Eventos traídos:**
  - no son recordatorios: no tienen importancia, no aparecen en "Lo importante" ni van al tablero;
  - no se pueden arrastrar ni editar;
  - se ven aunque no haya conexión, gracias al caché;
  - los cancelados no se muestran.
- **Ventana de sincronización:** desde el día 1 del mes anterior al de hoy hasta hoy + 6 meses.
  - Se pide con `singleEvents=true` (Google ya devuelve expandidas las repeticiones) y `timeMin`/`timeMax`.
  - Cada sincronización reemplaza en el caché los eventos de ese calendario.
  - Esto reemplaza al `syncToken` de §11.2 para la lectura, porque el `syncToken` no se puede combinar con `timeMin`/`timeMax` y la expansión de series infinitas sin ventana no tiene límite. Con una cuenta personal son pocas llamadas cada 5 minutos. El `syncToken` queda para el calendario propio en la 6b.
- **Frecuencia:** al abrir la app, cada 5 minutos (`GoogleCalendarService.Intervalo`) y con el botón "Sincronizar ahora". Solo sincroniza si hay conexión y al menos un calendario elegido.
- **Colores:** cada evento usa el `backgroundColor` de su calendario, tal como lo devuelve `calendarList`.
- **Avisos:**
  - solo si `Configuracion.AvisarEventosGoogle` está activo (esa propiedad ya existe y viene desactivada);
  - se avisa 10 minutos antes;
  - los eventos de todo el día no avisan.
- **Configuración:**
  - los calendarios elegidos se guardan en `Configuracion.CalendariosGoogle` (`IReadOnlyList<string>`, vacía por defecto) y entran en el backup;
  - si el usuario tenía la sesión iniciada, se guarda `Configuracion.GoogleConectado = true` para intentar la reconexión silenciosa al abrir la app.
- **Textos en español rioplatense.** La fecha y la hora salen siempre de `TimeProvider`.

## Review Focus

1. **Token vencido o renovación silenciosa que falla mientras la pestaña está abierta todo el día.** La app no abre ventanas emergentes sola, sigue mostrando el caché y avisa "Reconectar". → test en la Tarea 3.
2. **Sin conexión, o Google responde un error (5xx o red caída).** El caché queda intacto, no se borran eventos y el estado muestra el error. Un 401 dispara una sola renovación silenciosa y un único reintento. → test en la Tarea 3.
3. **Eventos que la grilla puede romper:**
   - de todo el día que duran varios días (el `end.date` de Google es exclusivo);
   - con hora que cruzan la medianoche;
   - con un horario con offset distinto al local (se convierten a hora local);
   - cancelados (no aparecen).
   → tests en la Tarea 2.
4. **Destildar un calendario** saca enseguida sus eventos del caché y de la vista. **Desconectar** borra el caché, pero conserva la lista de calendarios elegidos. → tests en la Tarea 3.
5. **Celdas que mezclan recordatorios y eventos de Google.** El "+N más" cuenta los dos. Un evento de Google no es arrastrable y abre su propio detalle, no el diálogo de recordatorio. → tests en la Tarea 5.

---

### Task 1: Modelo, caché y configuración

**Files:**
- Create: `src/Acordate/Models/EventoExterno.cs`, `src/Acordate/Models/CalendarioGoogle.cs`
- Modify:
  - `src/Acordate/Models/Configuracion.cs`: `CalendariosGoogle` y `GoogleConectado`;
  - `src/Acordate/wwwroot/js/acordate-db.js`: `VERSION_DB = 2` y el store `eventos` con `keyPath: "id"`;
  - `src/Acordate/Program.cs`: registrar `IRepositorio<EventoExterno>` igual que el de notas, con el store `"eventos"`.
- Test: `tests/Acordate.Tests/Services/EventoExternoTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class EventoExterno : IEntidad`, con:
    - `Guid Id`
    - `string GoogleId`
    - `string CalendarioId`
    - `string Titulo`
    - `DateTime Inicio`
    - `DateTime Fin`
    - `bool TodoElDia`
    - `string? Color`
    - `string? Ubicacion`
    - `string? Enlace` (el `htmlLink`)
    - `DateTime ActualizadoEn` (el `updated` de Google, en hora local)
  - `public static Guid EventoExterno.IdPara(string calendarioId, string googleId)`: un Guid determinista, calculado con los primeros 16 bytes de SHA-256 sobre `"{calendarioId}|{googleId}"`. Así el mismo evento conserva el mismo Id entre sincronizaciones y en las claves de aviso.
  - `public DateOnly PrimerDia => DateOnly.FromDateTime(Inicio)`.
  - `public DateOnly UltimoDia`: si es de todo el día, `DateOnly.FromDateTime(Fin).AddDays(-1)` porque el fin es exclusivo; si no, el día de `Fin` (o el de `Fin - 1 tick` cuando `Fin` cae justo a las 00:00); y nunca menos que `PrimerDia`.
  - `public sealed record CalendarioGoogle(string Id, string Nombre, string? Color, bool Principal);`
  - `Configuracion.CalendariosGoogle` (`IReadOnlyList<string>`, `[]` por defecto) y `Configuracion.GoogleConectado` (`bool`).

- [ ] **Step 1: Escribir los tests que fallan.**
  - `IdPara_EsEstableYDistinguePorCalendario`: el mismo par da el mismo Guid; otro `calendarioId` da otro.
  - `UltimoDia_TodoElDiaDeTresDias_EsElFinMenosUno`: con inicio 2026-12-10 00:00 y fin 2026-12-13 00:00, `UltimoDia == 2026-12-12`.
  - `UltimoDia_TodoElDiaDeUnDia_EsElMismoDia`.
  - `UltimoDia_ConHoraQueCruzaMedianoche_EsElDiaSiguiente`: de 23:00 a 01:00 del día siguiente.
  - `UltimoDia_TerminaJustoALasCero_EsElMismoDia`: de 22:00 a 00:00.
  - `Configuracion_SinCalendariosElegidosPorDefecto`: `new Configuracion().CalendariosGoogle` está vacía y `GoogleConectado` es false.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh EventoExternoTests` → falla por compilación.
- [ ] **Step 3: Implementar.** Incluye la base en versión 2: el `onupgradeneeded` que ya existe crea solo lo que falta, así que un usuario que viene de la versión 1 conserva sus datos.
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh EventoExternoTests` → 6 correctas. La suite completa → todas correctas, incluido el backup (`Configuracion` gana dos campos con valores por defecto).
- [ ] **Step 5: Commit.** `feat: modelo y caché de eventos de Google`.

### Task 2: `MapeoGoogle`: de la respuesta de la API a `EventoExterno`

**Files:**
- Create: `src/Acordate/Services/Google/MapeoGoogle.cs`
- Test: `tests/Acordate.Tests/Services/MapeoGoogleTests.cs`

**Interfaces:**
- Consumes: `EventoExterno`, `EventoExterno.IdPara`, `CalendarioGoogle`.
- Produces:
  - `public static IReadOnlyList<CalendarioGoogle> MapeoGoogle.Calendarios(JsonElement respuestaCalendarList)`: lee `items[]` con `id`, `summary` (o `summaryOverride` si existe), `backgroundColor` y `primary` (que falta si es false). El principal va primero y el resto se ordena por nombre.
  - `public static IReadOnlyList<EventoExterno> MapeoGoogle.Eventos(JsonElement respuestaEvents, string calendarioId, string? color, TimeZoneInfo zona)`:
    - lee `items[]`;
    - descarta los que tienen `status == "cancelled"`;
    - `start.date`/`end.date` significa todo el día (`Inicio` = fecha a las 00:00, `Fin` = `end.date` a las 00:00, que es exclusivo);
    - `start.dateTime`/`end.dateTime` se parsean como `DateTimeOffset` y se convierten a `zona`; se guarda el `DateTime` local;
    - sin `summary` el título es `"(Sin título)"`;
    - `updated` también se convierte a `zona`.
  - `public static string? MapeoGoogle.SiguientePagina(JsonElement respuesta)`: devuelve `nextPageToken` o `null`.

- [ ] **Step 1: Escribir los tests que fallan.** Las respuestas JSON van como strings literales en el test (`JsonDocument.Parse`) y la zona es `TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires")`.
  - `Eventos_ConHora_ConvierteAHoraLocal`: con `"2026-12-10T15:00:00Z"`, `Inicio == 2026-12-10 12:00`.
  - `Eventos_TodoElDia_FinExclusivo`: con `start.date` 2026-12-24 y `end.date` 2026-12-26, el evento es de todo el día, `UltimoDia == 2026-12-25`.
  - `Eventos_Cancelado_SeDescarta`.
  - `Eventos_SinTitulo_UsaSinTitulo`.
  - `Eventos_UsaColorDelCalendarioYIdDeterminista`: `Color == "#9fe1e7"` y `Id == EventoExterno.IdPara("cal1", "abc")`.
  - `Calendarios_PrincipalPrimeroLuegoPorNombre_YSummaryOverride`.
  - `SiguientePagina_DevuelveTokenONull`.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh MapeoGoogleTests` → falla por compilación.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh MapeoGoogleTests` → 7 correctas.
- [ ] **Step 5: Commit.** `feat: mapeo de calendarios y eventos de Google`.

### Task 3: `IClienteGoogle` y `GoogleCalendarService`

**Files:**
- Create:
  - `src/Acordate/Services/Google/IClienteGoogle.cs`
  - `src/Acordate/Services/Google/GoogleCalendarService.cs`
  - `tests/Acordate.Tests/Fakes/ClienteGoogleFalso.cs`
- Modify: `src/Acordate/Services/TareasPeriodicas.cs`, que en cada tick llama a `google.SincronizarSiTocaAsync()` dentro del mismo try/catch.
- Test: `tests/Acordate.Tests/Services/GoogleCalendarServiceTests.cs`

**Interfaces:**
- Consumes: `IRepositorio<EventoExterno>`, `ConfiguracionService`, `TimeProvider`, `MapeoGoogle` (a través del cliente).
- Produces:
  - `public enum EstadoGoogle { SinConfigurar, Desconectado, Conectando, Conectado, Reconectar, Error }`
  - `public sealed class ErrorGoogle(int? status, string mensaje) : Exception(mensaje)`, con `public int? Status`. `null` significa error de red.
  - `public interface IClienteGoogle`:
    - `bool Configurado { get; }`: hay Client ID.
    - `Task<bool> PedirTokenAsync(bool interactivo)`: con `interactivo=false` usa `prompt: ''`. Devuelve si quedó un token válido.
    - `DateTime? TokenVenceEn { get; }`
    - `Task RevocarAsync()`
    - `Task<IReadOnlyList<CalendarioGoogle>> CalendariosAsync()`
    - `Task<IReadOnlyList<EventoExterno>> EventosAsync(CalendarioGoogle cal, DateTime desde, DateTime hasta)`: junta todas las páginas.
    - Lanza `ErrorGoogle` ante una respuesta que no sea 2xx o ante una falla de red.
  - `public sealed class GoogleCalendarService(IClienteGoogle cliente, IRepositorio<EventoExterno> cache, ConfiguracionService cfg, TimeProvider tiempo)`, con:
    - `public static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(5);`
    - `public EstadoGoogle Estado { get; }`
    - `public string? MensajeError { get; }`
    - `public DateTime? UltimaSync { get; }`
    - `public IReadOnlyList<CalendarioGoogle> Calendarios { get; }`: la última lista traída.
    - `public event Action? Cambio;`
    - `public Task<IReadOnlyList<EventoExterno>> EventosAsync()`: el caché, solo de los calendarios elegidos.
    - `public Task IniciarAsync()`:
      - sin configurar → `SinConfigurar`;
      - si `GoogleConectado`, intenta `PedirTokenAsync(false)`: si funciona → `Conectado` y sincroniza; si falla → `Reconectar`;
      - si no → `Desconectado`.
    - `public Task ConectarAsync()`: `PedirTokenAsync(true)`. Si funciona: `GoogleConectado = true`, trae los calendarios, y si todavía no se eligió ninguno elige el principal. Después sincroniza.
    - `public Task DesconectarAsync()`: revoca el token, borra todo el caché, `GoogleConectado = false`, queda `Desconectado`. Conserva `CalendariosGoogle`.
    - `public Task ElegirCalendarioAsync(string id, bool elegido)`: actualiza `CalendariosGoogle`. Al destildar, borra del caché los eventos de ese calendario. Al tildar, sincroniza.
    - `public Task SincronizarAsync()`:
      - solo si está `Conectado` (o en `Reconectar` cuando el llamado es manual, ver abajo);
      - asegura el token: si vence en menos de 2 minutos, `PedirTokenAsync(false)`; si falla → `Reconectar`;
      - refresca `Calendarios`;
      - para cada calendario elegido trae la ventana y reemplaza en el caché los de ese `CalendarioId`;
      - borra del caché los eventos de calendarios no elegidos;
      - actualiza `UltimaSync` y dispara `Cambio`;
      - un `ErrorGoogle` con status 401 provoca una renovación silenciosa y un único reintento; si vuelve a fallar → `Reconectar`;
      - cualquier otro `ErrorGoogle` → `Error` con `MensajeError` ("Sin conexión con Google" si `Status` es null, y si no "Google respondió {status}"), y el caché queda intacto;
      - la próxima sincronización correcta vuelve a `Conectado`.
    - `public Task SincronizarSiTocaAsync()`: sincroniza si el estado es `Conectado` o `Error` y pasó `Intervalo` desde `UltimaSync` (o nunca hubo una).
    - `public Task ReconectarAsync()`: como `ConectarAsync`, para cuando el usuario hace clic.
    - `public static (DateTime Desde, DateTime Hasta) Ventana(DateOnly hoy)`: desde el día 1 del mes anterior a las 00:00 hasta `hoy + 6 meses` a las 00:00.
  - `ClienteGoogleFalso` (en los tests): calendarios y eventos que se pueden cargar a mano; `RespuestaToken` (bool) y `ErrorSiguiente` (un `ErrorGoogle?` que se lanza una sola vez); contadores `PedidosInteractivos` y `PedidosSilenciosos`.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `Iniciar_SinClientId_SinConfigurar`
  - `Conectar_EligeElPrincipalYTraeSusEventos`: queda `Conectado`, `CalendariosGoogle == ["principal@x"]` y el caché tiene los eventos del falso.
  - `Sincronizar_ReemplazaLosDelCalendario`: un evento que ya no viene se borra del caché.
  - `Destildar_SacaSusEventosDelCache`
  - `Desconectar_BorraCacheYConservaElegidos`
  - `Error500_ConservaCacheYQuedaEnError`: con `ErrorSiguiente = new ErrorGoogle(500, "x")`, el caché sigue igual, el estado es `Error` y el mensaje es "Google respondió 500".
  - `SinRed_MensajeSinConexion`
  - `Error401_RenuevaEnSilencioYReintentaUnaVez`: después de un 401, `PedidosSilenciosos == 1` y queda `Conectado`.
  - `TokenPorVencer_RenovacionFalla_QuedaReconectarSinVentanas`: `TokenVenceEn = ahora + 1 min` y `RespuestaToken = false` → `Reconectar` y `PedidosInteractivos == 0`.
  - `SincronizarSiToca_RespetaElIntervalo`: no vuelve a llamar antes de 5 minutos; después de `Advance(5 min)` sí.
  - `Ventana_DesdeElPrimeroDelMesAnteriorHastaSeisMeses`: para hoy 2026-01-15 → (2025-12-01, 2026-07-15).
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh GoogleCalendarServiceTests` → falla por compilación.
- [ ] **Step 3: Implementar el servicio, el falso y la llamada desde `TareasPeriodicas`.** Los tests que ya existen de `TareasPeriodicas` construyen el servicio con el cliente falso, sin configurar, así que la sincronización no hace nada.
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh GoogleCalendarServiceTests` → 11 correctas. La suite completa → todas correctas.
- [ ] **Step 5: Commit.** `feat: servicio de sincronización de lectura con Google Calendar`.

### Task 4: Cliente real (Google Identity Services y la API REST) y Configuración → Integraciones

**Files:**
- Create:
  - `src/Acordate/wwwroot/js/acordate-google.js`
  - `src/Acordate/Services/Google/ClienteGoogle.cs`
  - `src/Acordate/wwwroot/appsettings.json` (`{ "Google": { "ClientId": "" } }`)
  - `src/Acordate/Components/Configuracion/SeccionIntegraciones.razor` (+ `.razor.css`)
- Modify:
  - `src/Acordate/Pages/Configuracion.razor`: `case "integraciones": <SeccionIntegraciones />`;
  - `src/Acordate/Components/Configuracion/SeccionNotificaciones.razor`: el switch "Avisar también eventos de Google" (`data-test=avisar-google`, ligado a `AvisarEventosGoogle`), que solo aparece si el estado no es `SinConfigurar`;
  - `src/Acordate/Program.cs`: registrar `IClienteGoogle → ClienteGoogle` y `GoogleCalendarService` como singletons, más `HttpClient`, y llamar a `google.IniciarAsync()` después de inicializar la configuración, sin bloquear el arranque si falla.
- Test: `tests/Acordate.Tests/Components/IntegracionesTests.cs`

**Interfaces:**
- Consumes: `GoogleCalendarService` y su API completa.
- **`acordate-google.js`** exporta:
  - `cargar()`: inyecta `https://accounts.google.com/gsi/client` una sola vez y espera el `onload`.
  - `pedirToken(clientId, scope, interactivo)`: devuelve `{ token, expiraEnSeg }` o `null`. Usa `google.accounts.oauth2.initTokenClient` con `callback` y `error_callback` resolviendo una Promise, y llama a `requestAccessToken({ prompt: interactivo ? 'consent' : '' })` la primera vez. Después, `prompt: interactivo ? 'select_account' : ''`. Tiene un timeout de 15 s que resuelve `null`.
  - `revocar(token)`: `google.accounts.oauth2.revoke`.
- **`ClienteGoogle`:**
  - `IConfiguration["Google:ClientId"]` → `Configurado`;
  - llama a `https://www.googleapis.com/calendar/v3/users/me/calendarList` y a `/calendars/{id codificado}/events?singleEvents=true&timeMin=…&timeMax=…&maxResults=250&pageToken=…`, con `Authorization: Bearer`;
  - `timeMin`/`timeMax` van en RFC3339 con el offset local;
  - una respuesta que no sea 2xx → `ErrorGoogle(status)`, y una `HttpRequestException` → `ErrorGoogle(null)`.
  - Este archivo es pegamento hacia el navegador y no lleva tests unitarios. Se verifica en el paso del navegador.
- **`SeccionIntegraciones`**, según el estado:
  - `SinConfigurar`: el texto "Falta el Client ID de Google. Seguí los pasos de «Preparación» en el plan de la fase 6a y pegalo en wwwroot/appsettings.json." y nada más.
  - `Desconectado`: el texto "Conectá tu cuenta para ver tus eventos de Google en el Inicio y el Calendario. Acordate solo los lee." y el botón `conectar-google` ("Conectar con Google").
  - `Reconectar`: el aviso "La sesión con Google venció." y el botón `reconectar-google`.
  - `Conectado` o `Error`:
    - la lista de calendarios, cada uno con un checkbox `calendario-{id}` y un punto del color del calendario;
    - "Última sincronización: hoy 14:05" (o "todavía no");
    - el botón `sincronizar-google` ("Sincronizar ahora");
    - el botón `desconectar-google` ("Desconectar");
    - con `Error`, el `MensajeError` en rojo.
  - Se suscribe a `Google.Cambio`.

- [ ] **Step 1: Escribir los tests que fallan** (con `ClienteGoogleFalso` y el servicio real).
  - `Integraciones_SinClientId_ExplicaQueFalta`
  - `Integraciones_Desconectado_ConectarMuestraCalendarios`: click en `conectar-google` → aparecen los checkboxes y el principal queda tildado.
  - `Integraciones_DestildarCalendario_LoSacaDeLaConfig`
  - `Integraciones_Reconectar_MuestraAviso`
  - `Notificaciones_SwitchAvisarGoogle_SoloConGoogleConfigurado`
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "IntegracionesTests"` → falla por compilación.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh "IntegracionesTests"` → 5 correctas. La suite completa → todas correctas.
- [ ] **Step 5: Commit.** `feat: conectar con Google desde Configuración → Integraciones`.

### Task 5: Eventos de Google en el Inicio y en el Calendario

**Files:**
- Modify:
  - `src/Acordate/Services/AgendaInicio.cs`: `ExternosPorDia`;
  - `src/Acordate/Components/Calendario/GrillaMes.razor` (+css) y `VistaSemana.razor` (+css): parámetros `Externos` y `AlAbrirExterno`;
  - `src/Acordate/Pages/Inicio.razor` y `src/Acordate/Pages/Calendario.razor`: cargan `Google.EventosAsync()`, se suscriben a `Google.Cambio` y los pasan a la grilla.
- Create: `src/Acordate/Components/Calendario/DetalleEventoGoogle.razor` (un diálogo)
- Test: `tests/Acordate.Tests/Services/AgendaInicioTests.cs` y `tests/Acordate.Tests/Components/CalendarioTests.cs`

**Interfaces:**
- Consumes: `EventoExterno` (`PrimerDia`, `UltimoDia`), `GoogleCalendarService.EventosAsync`, `.Cambio`, `.Calendarios` (para el nombre del calendario en el detalle).
- Produces:
  - `public static IReadOnlyDictionary<DateOnly, IReadOnlyList<EventoExterno>> AgendaInicio.ExternosPorDia(IEnumerable<EventoExterno> externos, DateOnly desde, DateOnly hasta)`:
    - un evento aparece en cada día entre `PrimerDia` y `UltimoDia` que cae dentro del rango;
    - dentro de un día van primero los de todo el día, después por `Inicio`, y después por título.
  - **`GrillaMes`:**
    - `[Parameter] IReadOnlyList<EventoExterno> Externos = []` y `[Parameter] EventCallback<EventoExterno> AlAbrirExterno`;
    - en cada celda se muestran primero los recordatorios y después los externos;
    - `MaxPorCelda` y el "+N más" cuentan los dos;
    - el chip externo es `.evento.externo[data-externo={Id}]`, con `border-left-color` igual al `Color` del evento, sin `draggable`, y con `@onclick:stopPropagation`.
  - **`VistaSemana`:** los mismos dos parámetros.
    - Un evento de todo el día va en la fila "Todo el día" en cada día que abarca.
    - Uno con hora va en `AgendaCalendario.Franja(TimeOnly.FromDateTime(Inicio))` el primer día. Los días siguientes, si cruza la medianoche, va en "Todo el día".
    - El chip muestra "HH:mm Título".
  - **`DetalleEventoGoogle`** (parámetros `EventoExterno Evento` y `string? NombreCalendario`) muestra:
    - el título, el punto de color con el nombre del calendario;
    - la fecha con `PresentacionRecordatorio.TextoFecha`, o "Todo el día", o el rango si dura varios días;
    - la ubicación, si tiene;
    - el enlace "Abrir en Google Calendar" (`target=_blank`), si tiene;
    - el botón `crear-desde-evento` ("Crear recordatorio a partir de este evento"), que cierra y abre `AbrirRecordatorio.NuevoAsync(d, TipoRecordatorio.Importante, evento.PrimerDia, todoElDia ? null : TimeOnly.FromDateTime(evento.Inicio), titulo: evento.Titulo)`.
  - **`AbrirRecordatorio.NuevoAsync`** gana `string? titulo = null`, y `DialogoRecordatorio` gana `[Parameter] string? TituloInicial`, que se aplica en modo crear.

- [ ] **Step 1: Escribir los tests que fallan.**
  - En `AgendaInicioTests`:
    - `Externos_TodoElDiaDeVariosDias_AparecenCadaDia`: del 24 al 26 exclusivo → claves 24 y 25.
    - `Externos_CruzaMedianoche_AparecenAmbosDias`.
    - `Externos_FueraDelRango_NoAparecen`.
  - En `CalendarioTests`:
    - `Grilla_Externos_SeVenConSuColorYNoSonArrastrables`: el `style` del chip contiene `#9fe1e7` y `draggable` es false.
    - `Grilla_MasCuentaRecordatoriosYExternos`: con 2 de cada uno en el mismo día aparece "+1 más".
    - `Grilla_ClickEnExterno_LlamaAlAbrirExterno_NoAlAbrir`.
    - `Semana_ExternoConHora_EnSuFranja`: un evento a las 15:30 queda en `data-franja="15"`.
    - `Pagina_DetalleExterno_CrearRecordatorio_PrellenaTituloFechaYHora`: el diálogo de recordatorio tiene un input con el título del evento, otro con "10/12/2026" y otro con "15:30".
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "Externos_|Grilla_Externos|Grilla_MasCuenta|Grilla_ClickEnExterno|Semana_ExternoConHora|Pagina_DetalleExterno"` → falla por compilación.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr y ver que pasan.** Mismo filtro → 8 correctas. La suite completa → todas correctas.
- [ ] **Step 5: Commit.** `feat: eventos de Google en el Inicio y el Calendario`.

### Task 6: Avisos opcionales de eventos de Google

**Files:**
- Modify:
  - `src/Acordate/Models/Aviso.cs`: `public bool Externo { get; init; }`;
  - `src/Acordate/Services/CalculadorAvisos.cs`: `CalcularExternos`;
  - `src/Acordate/Services/NotificacionesService.cs`: suma `IRepositorio<EventoExterno>` y `GoogleCalendarService`, solo para filtrar por los calendarios elegidos (usa `EventosAsync()`).
- Test: `tests/Acordate.Tests/Services/CalculadorAvisosTests.cs` y `tests/Acordate.Tests/Services/NotificacionesServiceTests.cs`

**Interfaces:**
- Produces:
  - `public static readonly TimeSpan CalculadorAvisos.AnticipacionExternos = TimeSpan.FromMinutes(10);`
  - `public static IReadOnlyList<Aviso> CalculadorAvisos.CalcularExternos(IEnumerable<EventoExterno> eventos, DateTime desdeExclusivo, DateTime hastaInclusivo, IReadOnlySet<string> yaAvisados)`:
    - solo eventos con hora;
    - el momento es `Inicio - 10 min`;
    - `new Aviso(e.Id, e.PrimerDia, momento, e.Titulo, detalle, Importancia.Media) { Externo = true }`, donde el detalle es `PresentacionRecordatorio.TextoFecha(e.PrimerDia, TimeOnly.FromDateTime(e.Inicio), hoy)`.
  - **`NotificacionesService.ChequearAsync`:**
    - si `cfg.Actual.AvisarEventosGoogle`, suma `CalcularExternos(await google.EventosAsync(), …)`;
    - los avisos externos se muestran con el título `"📅 Acordate: {Titulo}"` y `abrirId: null`;
    - entran al resumen de atrasados igual que los demás.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `CalcularExternos_DiezMinutosAntes_SoloConHora`: un evento a las 15:00 da un momento de 14:50 y uno de todo el día no da aviso.
  - `CalcularExternos_YaAvisado_NoRepite`.
  - `Chequear_EventoGoogle_SinOpcion_NoAvisa`.
  - `Chequear_EventoGoogle_ConOpcion_AvisaConTituloYSinAbrir`: el notificador falso recibe `"📅 Acordate: Dentista"` y `abrirId == null`.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "CalcularExternos|Chequear_EventoGoogle"` → falla por compilación.
- [ ] **Step 3: Implementar.** Actualizar las construcciones de `NotificacionesService` que ya hay en los tests para que pasen las dependencias nuevas, usando el repo en memoria y el servicio con el cliente falso.
- [ ] **Step 4: Correr la suite completa.** `.superpowers/sdd/t.sh` → todas correctas (fase 5: 236, más las 41 nuevas = 277).
- [ ] **Step 5: Verificar en el navegador** (reiniciar el preview después de los tests).
  - **Sin Client ID:** Integraciones explica qué falta y la app funciona igual. La base pasa a la versión 2 sin perder recordatorios ni notas.
  - **Con Client ID (si Matías ya lo cargó):**
    - conectar;
    - elegir calendarios;
    - ver los eventos con su color en el Inicio y en el Calendario, en mes y en semana;
    - abrir el detalle y crear un recordatorio desde un evento;
    - "Sincronizar ahora";
    - recargar y ver que la reconexión es silenciosa;
    - desconectar.
- [ ] **Step 6: Commit.** `feat: avisos opcionales de eventos de Google`.
