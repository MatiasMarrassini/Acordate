# Acordate — Fase 6b: escribir en Google Calendar — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que los recordatorios con fecha y «Enviar a Google» aparezcan en un calendario propio «Acordate» en Google, sigan su ciclo de vida (finalizar, restaurar, borrar) y reciban de vuelta los cambios que Matías haga en Google, incluso si estuvo sin conexión.

**Architecture:**
- **Estado deseado, no cola de operaciones.** Una función pura (`MapeoRecordatorio.Deseado`) dice cómo debería verse en Google cada recordatorio. Un recordatorio está "pendiente de mandar" cuando `ActualizadoEn > UltimaSync`, o cuando debería existir y no tiene `GoogleEventId`. Esa marca persiste en IndexedDB, así que lo hecho sin conexión se manda solo en la próxima sincronización: esa es la "cola sin conexión" de §11.2. Lo único que necesita una lista aparte son los borrados definitivos, porque el recordatorio desaparece: sus ids de evento van a `Configuracion.EventosGoogleABorrar`.
- **Una sincronización = traer y después mandar.** `CalendarioAcordateSync` primero trae los cambios del calendario «Acordate» con `syncToken` y los resuelve con `ConciliadorGoogle` (gana el más reciente). Después manda lo pendiente. Corre dentro de `GoogleCalendarService.SincronizarAsync`, así reusa el token, los estados (`Error`, `Reconectar`), la generación y el aviso visible de la 6a.
- **El calendario «Acordate» no se muestra como calendario externo.** Sus eventos ya son recordatorios en la grilla; mostrarlo también como externo los duplicaría.

**Tech Stack:** .NET 10, Blazor WASM, MudBlazor 9.15, xUnit + bUnit 2.15, `FakeTimeProvider`, Google Calendar API v3 (REST), Google Identity Services.

**Spec:** `docs/diseno.md` §11.2 (sincronización en ambos sentidos), §8.2 (campos `EnviarAGoogle`, `GoogleEventId`, `GoogleEtag`, `UltimaSync`), §7 (ícono Google en las cards), §13 (Integraciones). Se apoya en el plan de la 6a: `docs/superpowers/plans/2026-12-09-acordate-fase6a-google-lectura.md`.

## Preparación (la hace Matías y no bloquea la ejecución)

Si ya creaste el Client ID de la 6a, sumá el permiso nuevo en Google Cloud → «Google Auth Platform» → «Acceso a los datos» → «Agregar o quitar permisos»: `.../auth/calendar.app.created`. En modo prueba Google lo pide igual en la pantalla de consentimiento, pero así queda declarado. Al abrir la app después de esta fase, la sesión va a pedir «Reconectar» una vez para aceptar el permiso nuevo.

## Global Constraints

- Acordate **escribe solo en su calendario «Acordate»**. Nunca crea, edita ni borra en otro calendario (§2 anti-objetivo: "Ensuciar el calendario principal de Google del usuario").
- Permisos: `https://www.googleapis.com/auth/calendar.readonly` y `https://www.googleapis.com/auth/calendar.app.created`, pedidos juntos con `include_granted_scopes` (§11.2).
- Qué se manda: recordatorios con `Fecha` y `EnviarAGoogle = true`. Por defecto **sí** en Importantes y **no** en Rutinas; los Generales sin fecha no aplican (ya está en `RecordatorioFactory`).
- Los avisos de Google del evento quedan desactivados: `reminders = { useDefault: false, overrides: [] }`.
- Eventos con hora duran **30 minutos** (`MapeoRecordatorio.DuracionConHora`). Sin hora = evento de todo el día (`end.date` exclusivo = fecha + 1).
- Cada evento lleva `extendedProperties.private.acordateId = <Id del recordatorio>`.
- Ciclo de vida (§11.2), tal cual:
  - Finalizar → el título queda con el prefijo `✓ ` (con un espacio).
  - Archivar → no se toca el evento.
  - Restaurar → se quita el `✓ `; si el evento ya no existe, se vuelve a crear.
  - Borrar definitivamente → se borra el evento.
  - Desactivar `EnviarAGoogle` → se borra el evento.
  - Evento no recurrente borrado en Google → el recordatorio se archiva (no se borra).
  - Serie (rutina) borrada entera en Google → `EnviarAGoogle = false`; el recordatorio no se borra.
- Repeticiones: las rutinas van como **una serie (RRULE)**; los Importantes o Generales con repetición van como **un solo evento** en su próxima fecha, que se mueve al finalizar (eso ya lo hace `RecordatoriosService.MoverAsync`).
- Cambios en Google sobre eventos **no recurrentes**: título, fecha y hora se reflejan en el recordatorio. Sobre series y ocurrencias sueltas: manda Acordate, se ignoran.
- Conflictos: gana el más reciente (`updated` de Google contra `ActualizadoEn`).
- Frecuencia: al abrir, cada 5 minutos (la de la 6a) y **3 segundos después de guardar un cambio** (`GoogleCalendarService.EsperaTrasCambio`).
- Todo el texto de la interfaz en español rioplatense.

## Review Focus

1. **Echo de lo propio.** Lo que Acordate manda vuelve en el próximo `syncToken`. No tiene que pisar un cambio local hecho entre medio ni rebotar para siempre. Se detecta por `etag` igual al guardado (`GoogleEtag`). Test: `Traer_EcoDeLoMandado_NoCambiaNada` (Tarea 4).
2. **Mensual el 29, 30 o 31.** Localmente cae el último día de los meses cortos (`Recurrencia.OcurreEn`). La RRULE tiene que hacer lo mismo y no saltearse febrero. Test: `Rrule_Mensual31_UltimoDiaEnMesesCortos` (Tarea 1).
3. **Sin conexión a mitad de mandar.** Lo mandado antes del corte queda guardado y no se repite; lo que falta sale en la próxima. Test: `Mandar_SeCortaLaRed_LoYaMandadoNoSeRepite` (Tarea 4).
4. **`syncToken` vencido (410).** Se descarta y se hace una lectura completa, sin borrar ni duplicar nada. Test: `Traer_SyncTokenVencido_LeeTodoDeNuevo` (Tarea 4).
5. **El calendario «Acordate» borrado a mano en Google (404) o reconectar con otra cuenta.** Se vuelve a buscar o crear el calendario y los eventos se crean de nuevo, sin quedar en error para siempre. Test: `CalendarioBorradoEnGoogle_LoRecreaYReenvia` (Tarea 4).

---

### Task 1: Del recordatorio al evento deseado

**Files:**
- Create: `src/Acordate/Services/Google/MapeoRecordatorio.cs`
- Create: `src/Acordate/Models/EventoGoogleDeseado.cs`
- Test: `tests/Acordate.Tests/Services/MapeoRecordatorioTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record EventoGoogleDeseado(Guid AcordateId, string Titulo, string? Descripcion, DateOnly Fecha, TimeOnly? Hora, string? Rrule);`
  - `public static class MapeoRecordatorio`:
    - `public static readonly TimeSpan DuracionConHora = TimeSpan.FromMinutes(30);`
    - `public const string PrefijoFinalizado = "✓ ";`
    - `public static EventoGoogleDeseado? Deseado(Recordatorio r)`: null si no debe existir en Google (`!EnviarAGoogle`, o sin fecha y no es rutina). No mira `Archivado`: eso lo decide la Tarea 4.
    - `public static string? Rrule(Recordatorio r)`: solo rutinas; null en otro caso.
    - `public static string SinPrefijo(string titulo)`: saca un `✓ ` inicial, si lo hay.

- [ ] **Step 1: Write the failing tests**

```csharp
// Helpers: Importante(fecha, hora), Rutina(rep, fecha) armados con RecordatorioFactory y CreadoEn = 2026-12-01.
[Fact] public void Deseado_ImportanteConHora_TituloFechaHoraSinRrule()
{   var d = MapeoRecordatorio.Deseado(Importante(new(2026, 12, 10), new(15, 30)))!;
    Assert.Equal(("Comida perro", new DateOnly(2026, 12, 10), (TimeOnly?)new TimeOnly(15, 30), (string?)null), (d.Titulo, d.Fecha, d.Hora, d.Rrule)); }
[Fact] public void Deseado_SinEnviarAGoogle_Null()          // EnviarAGoogle = false → null
[Fact] public void Deseado_GeneralSinFecha_Null()
[Fact] public void Deseado_Finalizado_TituloConTilde()      // Estado = Finalizado → "✓ Comida perro"
[Fact] public void Deseado_ImportanteRepetido_UnSoloEventoEnSuFecha()   // Repeticion semanal, Fecha 10/12 → Fecha 10/12, Rrule null
[Fact] public void Deseado_Rutina_EmpiezaEnLaPrimeraOcurrencia()
// Rutina semanal Dias=[Lunes], Fecha = miércoles 9/12/2026, EnviarAGoogle = true → Fecha = lunes 14/12, Hora null
[Fact] public void Rrule_Diaria() => "RRULE:FREQ=DAILY"
[Fact] public void Rrule_SemanalConDias() => Dias = [Monday, Thursday] → "RRULE:FREQ=WEEKLY;BYDAY=MO,TH"
[Fact] public void Rrule_SemanalSinDias_DiaDeLaFecha() => Fecha miércoles → "RRULE:FREQ=WEEKLY;BYDAY=WE"
[Fact] public void Rrule_Mensual15() => DiaDelMes = 15 → "RRULE:FREQ=MONTHLY;BYMONTHDAY=15"
[Fact] public void Rrule_Mensual31_UltimoDiaEnMesesCortos()
=> DiaDelMes = 31 → "RRULE:FREQ=MONTHLY;BYMONTHDAY=28,29,30,31;BYSETPOS=-1"   // y 30 → "28,29,30"
[Fact] public void SinPrefijo_SacaLaTildeInicial() => "✓ Banco" → "Banco"; "Banco" → "Banco"
```

- [ ] **Step 2: Run** `.superpowers/sdd/t.sh MapeoRecordatorio` — Expected: no compila (`MapeoRecordatorio` no existe).

- [ ] **Step 3: Implement** `MapeoRecordatorio` y `EventoGoogleDeseado`. El día de inicio de una rutina es `Recurrencia.ProximaOcurrencia(r, r.Fecha ?? fecha de CreadoEn)`; si es null, `Deseado` devuelve null. Mensual: `d = DiaDelMes ?? inicio.Day`; con `d >= 29`, `BYMONTHDAY=28..d;BYSETPOS=-1` (equivale a `min(d, días del mes)`, igual que `Recurrencia.OcurreEn`).

- [ ] **Step 4: Run** `.superpowers/sdd/t.sh MapeoRecordatorio` — Expected: 12 passing.

- [ ] **Step 5: Commit** `feat: mapeo de recordatorios a eventos de Google`

---

### Task 2: Resolver un cambio que vino de Google

**Files:**
- Create: `src/Acordate/Models/EventoRemoto.cs`
- Create: `src/Acordate/Services/Google/ConciliadorGoogle.cs`
- Test: `tests/Acordate.Tests/Services/ConciliadorGoogleTests.cs`

**Interfaces:**
- Consumes: `MapeoRecordatorio.SinPrefijo` (Tarea 1).
- Produces:
  - `public sealed record EventoRemoto(string Id, string Etag, bool Cancelado, string Titulo, DateOnly? Fecha, TimeOnly? Hora, bool EsSerie, bool EsOcurrencia, DateTime Actualizado, Guid? AcordateId);` (`Fecha`/`Hora` en hora local; `EsSerie` = tiene `recurrence`; `EsOcurrencia` = tiene `recurringEventId`.)
  - `public enum ResultadoRemoto { Ignorado, Actualizado, Archivado, DejoDeEnviarse }`
  - `public static class ConciliadorGoogle { public static ResultadoRemoto Aplicar(Recordatorio r, EventoRemoto e, DateTime ahora); }` Modifica `r` en el lugar. Cuando devuelve algo distinto de `Ignorado`, deja `ActualizadoEn = UltimaSync = ahora` (así no queda pendiente de mandar).

Reglas, en este orden:
1. `e.EsOcurrencia` → `Ignorado` (manda Acordate).
2. `e.Etag == r.GoogleEtag` → `Ignorado` (es el eco de lo que mandó Acordate).
3. `e.Cancelado`: si `e.EsSerie` o `r.Tipo == Rutina` → `EnviarAGoogle = false`, `GoogleEventId = GoogleEtag = null` → `DejoDeEnviarse`. Si no → `Archivado = true`, `GoogleEventId = GoogleEtag = null` → `Archivado`. Si ya estaba archivado, igual se limpian los ids.
4. `e.EsSerie` → solo `GoogleEtag = e.Etag` → `Ignorado`.
5. `e.Actualizado <= r.ActualizadoEn` → `Ignorado` (gana lo local; se manda después).
6. Si no: `Titulo = SinPrefijo(e.Titulo)`, `Fecha = e.Fecha`, `Hora = e.Hora`, `GoogleEtag = e.Etag` → `Actualizado`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Remoto_MasNuevo_CambiaTituloFechaYHora()      // r.ActualizadoEn 9/12 10:00; e.Actualizado 9/12 11:00, "Banco 2", 12/12 09:00 → Actualizado
[Fact] public void Remoto_MasViejo_GanaLoLocal()                 // e.Actualizado 9:00 → Ignorado; título sin cambios
[Fact] public void Remoto_PasaATodoElDia_SinHora()                // e.Hora null → r.Hora null
[Fact] public void Remoto_TituloConTilde_SeGuardaSinTilde()       // "✓ Banco" → "Banco"
[Fact] public void Remoto_MismoEtag_Ignorado()                    // r.GoogleEtag == e.Etag, aunque sea más nuevo → Ignorado
[Fact] public void Remoto_Borrado_ArchivaYNoBorra()               // Cancelado, no serie → Archivado = true, GoogleEventId null, EnviarAGoogle sigue true
[Fact] public void Remoto_SerieBorrada_DejaDeEnviarse()           // Rutina, Cancelado → EnviarAGoogle false, Archivado false
[Fact] public void Remoto_OcurrenciaSuelta_Ignorada()             // EsOcurrencia → nada cambia
[Fact] public void Remoto_SerieEditada_GanaAcordate()             // EsSerie, más nuevo, título distinto → título sin cambios
[Fact] public void Aplicado_QuedaSinPendientes()                  // tras Actualizado: r.ActualizadoEn == r.UltimaSync == ahora
```

- [ ] **Step 2: Run** `.superpowers/sdd/t.sh ConciliadorGoogle` — Expected: no compila.
- [ ] **Step 3: Implement** `EventoRemoto`, `ResultadoRemoto` y `ConciliadorGoogle.Aplicar` con las reglas de arriba.
- [ ] **Step 4: Run** `.superpowers/sdd/t.sh ConciliadorGoogle` — Expected: 10 passing.
- [ ] **Step 5: Commit** `feat: resolver cambios hechos en Google sobre el calendario Acordate`

---

### Task 3: El cliente escribe en Google

**Files:**
- Modify: `src/Acordate/Services/Google/IClienteGoogle.cs`, `ClienteGoogle.cs`, `MapeoGoogle.cs`
- Modify: `src/Acordate/Models/CalendarioGoogle.cs` (sumar `bool EsPropietario = false` al final)
- Modify: `tests/Acordate.Tests/Fakes/ClienteGoogleFalso.cs`
- Test: `tests/Acordate.Tests/Services/ClienteGoogleTests.cs`, `MapeoGoogleTests.cs`

**Interfaces:**
- Consumes: `EventoGoogleDeseado`, `MapeoRecordatorio.DuracionConHora` (Tarea 1); `EventoRemoto` (Tarea 2).
- Produces, en `IClienteGoogle`:
  - `Task<string> CrearCalendarioAsync(string nombre);` → id. Cuerpo: `{ summary, timeZone }`.
  - `Task<EventoRemoto> CrearEventoAsync(string calendarioId, EventoGoogleDeseado e);` (POST)
  - `Task<EventoRemoto> ReemplazarEventoAsync(string calendarioId, string eventoId, EventoGoogleDeseado e);` (PUT: reemplaza todo, así quitar una RRULE también se refleja)
  - `Task BorrarEventoAsync(string calendarioId, string eventoId);` (DELETE; 404 y 410 cuentan como borrado)
  - `Task<(IReadOnlyList<EventoRemoto> Eventos, string SyncToken)> CambiosAsync(string calendarioId, string? syncToken);` Sin token: lectura completa con `showDeleted=true` (sin `timeMin`); con token: `syncToken=...`. Junta páginas. Un 410 lanza `ErrorGoogle(410)`.
- Produces, en `MapeoGoogle`:
  - `public static JsonObject Cuerpo(EventoGoogleDeseado e, string zonaIana)`: `summary`, `description`, `start`/`end` (`date` o `dateTime` + `timeZone`), `recurrence: [rrule]` solo si hay, `reminders`, `extendedProperties.private.acordateId`.
  - `public static EventoRemoto Remoto(JsonElement evento, TimeZoneInfo zona)`.
  - `public static string ZonaIana(TimeZoneInfo zona)`: `HasIanaId ? Id :` conversión desde Windows.
- `CalendarioGoogle.EsPropietario` = `accessRole == "owner"`.
- `ClienteGoogle.Permisos` pasa a `"https://www.googleapis.com/auth/calendar.readonly https://www.googleapis.com/auth/calendar.app.created"`.
- `ClienteGoogleFalso` guarda en memoria lo que se le manda: `Dictionary<string, Dictionary<string, EventoGoogleDeseado>> Escritos`, `List<string> Borrados`, `Queue<(List<EventoRemoto>, string)> CambiosPendientes`, `int CalendariosCreados`, `ErrorGoogle? ErrorEscritura` (se lanza una vez, en la próxima escritura), y un `ErrorCambios` (se lanza una vez). Cada escritura devuelve un `EventoRemoto` con etag `"e{n}"` creciente.

- [ ] **Step 1: Write the failing tests**

```csharp
// MapeoGoogleTests
[Fact] public void Cuerpo_ConHora_DateTimeDe30MinutosYSinAvisos()
// 10/12 15:30, zona Buenos Aires → start.dateTime "2026-12-10T15:30:00-03:00", end "…T16:00:00-03:00",
// start.timeZone "America/Argentina/Buenos_Aires", reminders.useDefault false, overrides []
[Fact] public void Cuerpo_TodoElDia_FinExclusivo()               // start.date 2026-12-10, end.date 2026-12-11
[Fact] public void Cuerpo_Rutina_ConRecurrenceYAcordateId()      // recurrence[0] == rrule; extendedProperties.private.acordateId == Id
[Fact] public void Remoto_LeeEtagCanceladoSerieYAcordateId()
// {"id","etag","status":"cancelled","recurrence":[...],"updated":"2026-12-09T14:00:00.000Z","extendedProperties":{"private":{"acordateId":...}}}
// → Cancelado, EsSerie, Actualizado = 9/12 11:00 local, AcordateId
// ClienteGoogleTests (mismo ManejadorFalso y JsFalso de la 6a)
[Fact] public void PedirToken_PideLosDosPermisos()               // el scope que llega a pedirToken contiene calendar.readonly y calendar.app.created
[Fact] public async Task ReemplazarEvento_HacePutEnElCalendarioYDevuelveElEtag()
[Fact] public async Task BorrarEvento_404_NoEsError()
[Fact] public async Task Cambios_SinToken_LecturaCompletaConBorrados_YConToken_UsaElToken()
[Fact] public async Task Cambios_410_LanzaErrorGoogle410()
```

- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "MapeoGoogle|ClienteGoogle"` — Expected: no compila.
- [ ] **Step 3: Implement** los métodos de `IClienteGoogle` en `ClienteGoogle` (POST/PUT con `JsonContent`, mismo manejo de errores que `GetAsync`) y en `ClienteGoogleFalso`; `MapeoGoogle.Cuerpo`, `Remoto` y `ZonaIana`; `EsPropietario` en `Calendarios`. `JsFalso` (en los tests) guarda los argumentos de `pedirToken`.
- [ ] **Step 4: Run** `.superpowers/sdd/t.sh` — Expected: la suite entera pasa (291 + 12 + 10 + 9 = 322).
- [ ] **Step 5: Commit** `feat: el cliente de Google crea, reemplaza y borra eventos`

---

### Task 4: Sincronizar el calendario «Acordate»

**Files:**
- Create: `src/Acordate/Services/Google/CalendarioAcordateSync.cs`
- Modify: `src/Acordate/Models/Configuracion.cs`, `src/Acordate/Services/RecordatoriosService.cs`, `src/Acordate/Services/Google/GoogleCalendarService.cs`, `src/Acordate/Program.cs`
- Test: `tests/Acordate.Tests/Services/CalendarioAcordateSyncTests.cs`, `GoogleCalendarServiceTests.cs`, `RecordatoriosServiceTests.cs`

**Interfaces:**
- Consumes: Tareas 1 a 3.
- Produces:
  - `Configuracion`: `string? CalendarioAcordateId`, `string? SyncTokenAcordate`, `IReadOnlyList<string> EventosGoogleABorrar = []`.
  - `RecordatoriosService.BorrarDefinitivoAsync`: si el recordatorio tenía `GoogleEventId`, lo suma a `EventosGoogleABorrar` antes de borrar.
  - `RecordatoriosService.GuardarDesdeGoogleAsync(Recordatorio r)`: guarda sin tocar `ActualizadoEn` y dispara `Cambio`.
  - `public sealed class CalendarioAcordateSync(IClienteGoogle cliente, IRepositorio<Recordatorio> repo, RecordatoriosService recordatorios, ConfiguracionService cfg, TimeProvider tiempo)`:
    - `public const string Nombre = "Acordate";`
    - `public Task SincronizarAsync(IReadOnlyList<CalendarioGoogle> calendarios)`: lanza `ErrorGoogle` como el resto; recibe la lista que ya trajo la lectura.
    - `public async Task<int> PendientesAsync()`: recordatorios pendientes de mandar + `EventosGoogleABorrar.Count`.
    - `public static bool Pendiente(Recordatorio r)`: `!r.Archivado && (r.GoogleEventId is null ? MapeoRecordatorio.Deseado(r) is not null : r.UltimaSync is null || r.ActualizadoEn > r.UltimaSync)`.
  - `GoogleCalendarService`:
    - constructor con un último parámetro opcional `CalendarioAcordateSync? propio = null`;
    - `Calendarios` excluye el de id `CalendarioAcordateId` (y el que se llame «Acordate» y sea propio);
    - `public static readonly TimeSpan EsperaTrasCambio = TimeSpan.FromSeconds(3);` y `public void SolicitarSincronizacion()`: con `Estado` Conectado o Error, programa un `SincronizarAsync` a los 3 s con `TimeProvider.CreateTimer`; varios pedidos seguidos dejan uno solo;
    - `public int Pendientes { get; private set; }`, actualizado al final de cada sincronización;
    - `DesconectarAsync` también limpia `CalendarioAcordateId` y `SyncTokenAcordate` (los `GoogleEventId` de los recordatorios quedan).
  - `Program.cs`: registrar `CalendarioAcordateSync` y suscribir `RecordatoriosService.Cambio += google.SolicitarSincronizacion`.

`SincronizarAsync`, en este orden:
1. **Calendario.** Si `CalendarioAcordateId` es null: usar el de `calendarios` que se llame «Acordate» y sea propio; si no hay, `CrearCalendarioAsync`. Guardarlo en la configuración.
2. **Traer.** `CambiosAsync(id, SyncTokenAcordate)`. Un 410 → token null y lectura completa. Un 404 → el calendario ya no existe: limpiar `CalendarioAcordateId`, `SyncTokenAcordate` y `GoogleEventId`/`GoogleEtag` de todos los recordatorios (con `GuardarDesdeGoogleAsync`), y volver al paso 1 una sola vez. Cada evento se busca por `GoogleEventId` o, si no aparece, por `AcordateId`; sin recordatorio, se ignora. Se aplica `ConciliadorGoogle.Aplicar` y, si no fue `Ignorado`, se guarda con `GuardarDesdeGoogleAsync`. Al final, guardar el `SyncToken` nuevo.
3. **Borrar.** Cada id de `EventosGoogleABorrar`: `BorrarEventoAsync` y sacarlo de la lista uno por uno.
4. **Mandar.** Cada recordatorio con `Pendiente(r)`:
   - deseado null y tiene id → borrar; `GoogleEventId = GoogleEtag = null`;
   - deseado y sin id → crear;
   - deseado y con id → reemplazar; un `ErrorGoogle` 404 o 410 → crear.
   Después de cada uno: `GoogleEtag` = el devuelto, `UltimaSync = ActualizadoEn = Ahora`, y `GuardarDesdeGoogleAsync`. Un error corta el resto; lo ya mandado quedó guardado.

- [ ] **Step 1: Write the failing tests**

```csharp
// CalendarioAcordateSyncTests: FakeTimeProvider (zona Buenos Aires), RepositorioEnMemoria<Recordatorio>, RecordatoriosService, ClienteGoogleFalso.
[Fact] public async Task PrimeraVez_CreaElCalendarioUnaSolaVez()         // dos sync → CalendariosCreados == 1; cfg.CalendarioAcordateId != null
[Fact] public async Task YaExisteUnoPropio_LoReusa()                       // ListaCalendarios trae ("cal-a","Acordate",…, EsPropietario: true) → no crea; id = "cal-a"
[Fact] public async Task Mandar_ImportanteNuevo_LoCreaYQuedaAlDia()        // Escritos tiene el evento; r.GoogleEventId != null; Pendiente(r) == false
[Fact] public async Task Mandar_GeneralSinEnviar_NoManda()
[Fact] public async Task Finalizar_ReemplazaConTilde()                     // MoverAsync a Finalizado → título "✓ …" en Escritos
[Fact] public async Task Archivar_NoTocaElEvento()                         // ArchivarVencidosAsync → ninguna escritura nueva
[Fact] public async Task Restaurar_EventoBorradoEnGoogle_LoVuelveACrear()  // ReemplazarEvento lanza 404 → crea uno nuevo, id distinto
[Fact] public async Task DesactivarEnviar_BorraElEvento()                  // EnviarAGoogle = false + GuardarAsync → Borrados contiene el id; GoogleEventId null
[Fact] public async Task BorrarDefinitivo_BorraElEventoEnLaProxima()       // EventosGoogleABorrar se vacía tras la sync
[Fact] public async Task Mandar_SeCortaLaRed_LoYaMandadoNoSeRepite()
// 2 pendientes; ErrorEscritura = ErrorGoogle(null) en la 2.ª → lanza; la 1.ª quedó con id; en la próxima sync solo se escribe la 2.ª
[Fact] public async Task Traer_CambioEnGoogleMasNuevo_SeReflejaEnElRecordatorio()
[Fact] public async Task Traer_EcoDeLoMandado_NoCambiaNada()
// tras mandar, CambiosPendientes devuelve el mismo evento (mismo etag) y el recordatorio se editó local después → el título local se mantiene y se manda
[Fact] public async Task Traer_BorradoEnGoogle_Archiva()
[Fact] public async Task Traer_SyncTokenVencido_LeeTodoDeNuevo()          // ErrorCambios = 410 → se llama CambiosAsync con token null; sin duplicar recordatorios
[Fact] public async Task CalendarioBorradoEnGoogle_LoRecreaYReenvia()     // ErrorCambios = 404 → CalendariosCreados 2; el recordatorio se vuelve a crear
// GoogleCalendarServiceTests
[Fact] public async Task Calendarios_NoMuestraElDeAcordate()
[Fact] public async Task GuardarUnCambio_SincronizaALos3Segundos()         // SolicitarSincronizacion dos veces; Advance(3 s) → una sola sync más
[Fact] public async Task Sincronizar_ErrorAlMandar_QuedaEnErrorYConPendientes()   // Estado Error; Pendientes == 1
// RecordatoriosServiceTests
[Fact] public async Task BorrarDefinitivo_ConEventoEnGoogle_LoAnotaParaBorrar()
```

- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "CalendarioAcordateSync|GoogleCalendarService|RecordatoriosService"` — Expected: no compila.
- [ ] **Step 3: Implement** `CalendarioAcordateSync`, los cambios de `Configuracion`, `RecordatoriosService` y `GoogleCalendarService` (llamar a `propio.SincronizarAsync(calendarios)` después de guardar la lectura, dentro del mismo `try`, de la misma generación y del mismo manejo de `ErrorGoogle`), y `Program.cs`.
- [ ] **Step 4: Run** `.superpowers/sdd/t.sh` — Expected: la suite entera pasa (322 + 19 = 341).
- [ ] **Step 5: Commit** `feat: sincronización en ambos sentidos con el calendario Acordate`

---

### Task 5: Enviar a Google desde la interfaz

**Files:**
- Modify: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (el switch deshabilitado de las líneas 113-116)
- Modify: `src/Acordate/Components/Recordatorios/CardRecordatorio.razor`
- Modify: `src/Acordate/Components/Configuracion/SeccionIntegraciones.razor`
- Test: `tests/Acordate.Tests/Components/DialogoRecordatorioTests.cs`, `TableroTests.cs` (o donde se rendericen cards), `IntegracionesTests.cs`

**Interfaces:**
- Consumes: `GoogleCalendarService.Estado`, `Pendientes` (Tarea 4).
- Produces (copy exacto):
  - Diálogo: `MudSwitch` «Enviar a Google Calendar» (`data-test=google`) ligado a `_r.EnviarAGoogle`.
    - Con `Estado == SinConfigurar`: deshabilitado, ayuda «Disponible cuando conectes Google en Configuración → Integraciones.»
    - En otro caso: habilitado, ayuda «Se agrega al calendario «Acordate» de tu Google. Solo se mandan los que tienen fecha.»
  - Card: ícono `Icons.Custom.Brands.Google`, `Title="En Google Calendar"`, `data-test=en-google`, cuando `GoogleEventId != null`.
  - Integraciones:
    - `Desconectado`: «Conectá tu cuenta para ver tus eventos de Google en el Inicio y el Calendario, y mandar tus recordatorios a un calendario «Acordate».»
    - `Conectado`/`Error`: suma «Tus recordatorios marcados «Enviar a Google» van al calendario «Acordate».» y, con `Pendientes > 0`, `data-test=pendientes-google`: «{n} cambio(s) sin mandar todavía.» (singular «1 cambio sin mandar todavía.»).
    - El calendario «Acordate» no aparece entre los checkboxes (ya lo garantiza la Tarea 4).

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Dialogo_SinClientId_SwitchGoogleDeshabilitado()
[Fact] public void Dialogo_Conectado_ImportanteNuevo_SwitchGoogleActivado()   // TipoInicial Importante → input checked, no disabled
[Fact] public void Dialogo_DestildarGoogle_GuardaEnviarAGoogleFalse()
[Fact] public void Card_ConEventoEnGoogle_MuestraIcono()                       // GoogleEventId "x" → [data-test=en-google]
[Fact] public void Integraciones_ConPendientes_LoDice()                       // ErrorEscritura en la sync → "1 cambio sin mandar todavía."
```

- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "Dialogo_|Card_ConEvento|Integraciones_ConPendientes"` — Expected: fallan (switch deshabilitado siempre, sin ícono, sin texto).
- [ ] **Step 3: Implement** el switch, el ícono y los textos. El diálogo inyecta `GoogleCalendarService`; los tests que ya renderizan el diálogo registran uno sin configurar (como hicieron `InicioTests` en la 6a).
- [ ] **Step 4: Run** `.superpowers/sdd/t.sh` — Expected: la suite entera pasa (341 + 5 = 346).
- [ ] **Step 5: Verify in the browser** (reiniciar el preview después de `dotnet test`): sin Client ID, el diálogo muestra el switch deshabilitado con su ayuda, la app carga sin errores en consola y los datos de antes siguen. Con Client ID (si Matías ya lo cargó): Reconectar acepta el permiso nuevo, aparece el calendario «Acordate» en Google, un Importante nuevo aparece ahí sin avisos, finalizarlo le pone `✓ `, y mover el evento de hora en Google lo cambia en Acordate en la próxima sincronización.
- [ ] **Step 6: Commit** `feat: enviar recordatorios a Google desde el diálogo`
