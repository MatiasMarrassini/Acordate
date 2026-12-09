# Acordate — Fase 2: Recordatorios — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que la pestaña Recordatorios funcione de punta a punta:
- **Tablero** Pendiente → En curso → Finalizado, con drag & drop, alta rápida y diálogo de detalle con historial de avances.
- **Rutinas** con tildado por día.
- **Archivo** automático a los N días, con búsqueda, restaurar y borrar.
- **Notificaciones** del navegador con avisos atrasados.
- **Configuración → Notificaciones** completa.

**Architecture:**
- Toda la lógica de dominio es C# puro y testeable, sin JS:
  - `Recurrencia`: cuándo ocurre un recordatorio.
  - `PresentacionRecordatorio`: textos y colores.
  - `RecordatoriosService`: casos de uso sobre `IRepositorio<Recordatorio>`.
  - `CalculadorAvisos`: qué avisar y cuándo.
  - `NotificacionesService`: entrega y estado de los avisos.
- El navegador se toca solo a través de interfaces pequeñas (`INotificadorNavegador`, `IAlmacenEstadoAvisos`), igual que en la fase 1.
- Un único reloj (`TareasPeriodicas`) corre cada 60 s: archiva lo vencido y chequea avisos.
- La UI son componentes propios con el look de la maqueta. MudBlazor se usa solo para el diálogo, los inputs y los snackbars.

**Tech Stack:** .NET 10, Blazor WebAssembly, MudBlazor 9, xUnit + bUnit, `Microsoft.Extensions.TimeProvider.Testing`, IndexedDB, API `Notification` del navegador.

**Spec:** [`docs/diseno.md`](../../diseno.md) (§7, §8, §13 y §14 fase 2) · referencia visual: [`docs/maqueta-inicio.html`](../../maqueta-inicio.html) · plan anterior: [`2026-12-09-acordate-fase1-base.md`](2026-12-09-acordate-fase1-base.md)

**Fuera de este plan:** los paneles "Lo importante" y "Rutina de hoy" del Inicio y el calendario del Inicio (fase 3), la pestaña Calendario (fase 4), las Notas (fase 5) y Google Calendar (fase 6). El modelo ya tiene `EnviarAGoogle`, pero en esta fase no se sincroniza nada.

## Global Constraints

- Sin backend. Todo corre en el navegador. UI en español rioplatense. La pestaña está abierta todo el día en Edge.
- Se mantiene la estructura de la fase 1:
  - `Models`, `Services`, `Storage`, `Components`, `Pages`, `Layout`.
  - Tests en `tests/Acordate.Tests`.
  - Tests de componentes con `MudBunitContext`.
  - Reloj siempre vía `TimeProvider`; en tests, `FakeTimeProvider`.
- **Tipos:** Rutina / General / Importante. El tipo solo completa valores por defecto (`RecordatorioFactory`).
- **Importancia → color** (variables CSS de la fase 1):
  - Baja `--ac-imp-baja`
  - Media `--ac-imp-media`
  - Alta `--ac-imp-alta`
  - Urgente `--ac-imp-urgente`
- **Columnas fijas:** Pendiente → En curso → Finalizado. En el tablero van **Generales e Importantes**; las **Rutinas no**.
- **Finalizado → Archivo:** se archiva solo a los `Configuracion.DiasHastaArchivar` días (7 por defecto). Se **archiva**, nunca se borra solo. Borrar definitivamente es manual y pide confirmación.
- **Recordatorios sin hora** (todo el día) avisan a `Configuracion.HoraAvisoTodoElDia` (09:00 por defecto).
- **Aviso anticipado:**

  | Opción | Anticipación |
  |---|---|
  | EnElMomento | 0 |
  | Minutos5 | 5 min |
  | Minutos15 | 15 min |
  | Hora1 | 1 h |
  | Dia1 | 1 día |

- **Chequeo de avisos** cada **60 s**.
- **Aviso atrasado:** su momento quedó más de **2 minutos** atrás.
- **Avisos atrasados:** se mandan en **una sola** notificación resumen y se listan en un panel dentro de la app.
- Ningún aviso se repite: cada ocurrencia avisada se registra con la clave `"{id}:{yyyy-MM-dd}"`.
- **No hay cambio de versión de IndexedDB en esta fase.** El estado de los avisos se guarda en el store `config` con la clave `"avisos"`.

## Review Focus

1. **App cerrada o pestaña dormida varias horas:** los avisos que vencieron mientras tanto llegan **una vez**, en un resumen, y no vuelven a sonar al recargar. → tests en Task 6.
2. **Repetición mensual el día 29, 30 o 31** en un mes más corto: ocurre el último día de ese mes, sin saltearse el mes. → test en Task 2.
3. **Arrastrar una card a la misma posición, a una columna vacía o al final:** el orden queda consistente, sin duplicados ni huecos, y nada desaparece. → tests en Task 4.
4. **Permiso de notificaciones denegado o no soportado:** la app sigue funcionando y los avisos aparecen igual en el panel de la app. → test en Task 6.
5. **Rutina ya tildada hoy, o recordatorio finalizado o archivado:** no avisa. **Todo el día con aviso de 1 día antes:** avisa el día anterior a las 09:00. → tests en Task 5.

---

### Task 1: Persistencia robusta antes de sumar datos reales

Cierra dos de los puntos que quedaron pendientes en la revisión de la fase 1: el formato de los enums y el cambio de versión de la base.

**Files:**
- Modify: `src/Acordate/Models/Enums.cs`, `src/Acordate/Models/Configuracion.cs` (enums `Tema`, `VistaInicio`)
- Modify: `src/Acordate/wwwroot/js/acordate-db.js`
- Test: `tests/Acordate.Tests/Models/SerializacionTests.cs`

**Interfaces:**
- Produces: todos los enums del dominio llevan `[JsonConverter(typeof(JsonStringEnumConverter<T>))]`:
  - `TipoRecordatorio`, `Importancia`, `EstadoTablero`, `FrecuenciaRepeticion`, `AvisoAnticipado`, `Tema`, `VistaInicio`.

  Se guardan como texto, tanto en IndexedDB como en los backups. Los números viejos se siguen leyendo.
- Produces (JS):
  - En `abrir()`: `req.onblocked` rechaza con un `Error("La base está abierta en otra pestaña con una versión vieja. Cerrala y recargá.")`.
  - En `onsuccess`: `db.onversionchange = () => { db.close(); dbPromise = null; }`.

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

[Fact] public void Recordatorio_SeSerializaConIdEnCamelCaseYEnumsComoTexto()
{ /* RecordatorioFactory.Crear(Importante,…) → JSON contiene "\"id\":" , "\"tipo\":\"Importante\"", "\"importancia\":\"Alta\"" */ }

[Fact] public void Recordatorio_IdaYVuelta_ConservaDateOnlyTimeOnlyHashSetYRepeticion()
{ /* Fecha 2026-12-09, Hora 10:30, DiasCompletados {2026-12-08}, Repeticion(Semanal,[Monday,Friday]) → deserializado igual */ }

[Fact] public void EnumsGuardadosComoNumero_SeSiguenLeyendo()
{ /* "{\"id\":\"…\",\"tipo\":2,\"importancia\":3}" → Tipo == Importante, Importancia == Urgente */ }

[Fact] public void Configuracion_TemaSeSerializaComoTexto()
{ /* new Configuracion { Tema = Tema.Oscuro } → contiene "\"tema\":\"Oscuro\"" */ }
```

- [ ] **Step 2: Correr y verificar que fallan**

Run: `dotnet test Acordate.slnx --filter SerializacionTests`
Expected: 3 FAIL (los enums salen como número). `Recordatorio_IdaYVuelta…` puede pasar ya: es un test de caracterización que deja fijado el comportamiento actual.

- [ ] **Step 3: Agregar los atributos y los handlers de JS**

- [ ] **Step 4: Correr la suite completa**

Run: `dotnet test Acordate.slnx`
Expected: todo pasa (49).

- [ ] **Step 5: Verificación en el navegador**

Con datos ya guardados por la fase 1 (configuración con números), la app arranca y la configuración se lee bien. Después de cambiar el tema, en DevTools → IndexedDB → `config/app` se ve `"tema":"Claro"`.

- [ ] **Step 6: Commit** — `feat: enums como texto y manejo de cambio de versión de IndexedDB`

---

### Task 2: Recurrencia

**Files:**
- Create: `src/Acordate/Services/Recurrencia.cs`
- Test: `tests/Acordate.Tests/Services/RecurrenciaTests.cs`

**Interfaces:**
- Consumes: `Recordatorio`, `Repeticion`, `FrecuenciaRepeticion` (fase 1).
- Produces: `static class Recurrencia` (namespace `Acordate.Services`), con:
  - `static bool OcurreEn(Recordatorio r, DateOnly dia)`
  - `static DateOnly? ProximaOcurrencia(Recordatorio r, DateOnly desde)`: inclusiva, o sea que devuelve `desde` si ese día ocurre. Busca como máximo 366 días; si no encuentra, devuelve `null`.

Reglas:

| Caso | Ocurre en |
|---|---|
| Sin `Repeticion` | Solo en `Fecha` (sin `Fecha` no ocurre nunca) |
| Con `Repeticion` | Nunca antes de la fecha de inicio: `Fecha` o, si no hay, `DateOnly.FromDateTime(CreadoEn)` |
| `Diaria` | Todos los días |
| `Semanal` | Los días de `Dias`. Si `Dias` es null o vacío, el mismo día de la semana que la fecha de inicio |
| `Mensual` | El mismo día del mes que la fecha de inicio. Si ese mes no tiene ese día, **el último día del mes** |

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
[Fact] public void SinRepeticion_SoloOcurreEnSuFecha()            // 9/12 sí, 10/12 no
[Fact] public void SinRepeticionNiFecha_NuncaOcurre()
[Fact] public void Diaria_OcurreTodosLosDiasDesdeElInicio()       // inicio 9/12: 8/12 no, 9/12 y 15/12 sí
[Fact] public void Semanal_SoloLosDiasElegidos()                  // [Monday, Friday]: lun 14/12 sí, mar 15/12 no, vie 11/12 sí
[Fact] public void Semanal_SinDias_UsaElDiaDeLaFechaDeInicio()    // inicio mié 9/12 → mié 16/12 sí, jue 17/12 no
[Fact] public void Mensual_Dia31_EnMesesCortosCaeElUltimoDia()    // Review Focus 2
{ /* inicio 31/1/2027: OcurreEn(28/2/2027) true, (30/4/2027) true, (31/3/2027) true, (27/2/2027) false */ }
[Fact] public void ProximaOcurrencia_EsInclusivaYSaltaAlSiguiente()
{ /* diaria inicio 9/12 → Proxima(9/12)=9/12; semanal [Friday] → Proxima(12/12/2026)=18/12/2026 */ }
[Fact] public void ProximaOcurrencia_SinOcurrencias_DevuelveNull() // sin repetición, Fecha 1/12, desde 9/12 → null
```

- [ ] **Step 2: Correr y verificar que fallan** — `dotnet test Acordate.slnx --filter RecurrenciaTests` → error de compilación.
- [ ] **Step 3: Implementar `Recurrencia`**
- [ ] **Step 4: Correr y verificar que pasan** — 8 passed.
- [ ] **Step 5: Commit** — `feat: reglas de recurrencia diaria, semanal y mensual`

---

### Task 3: Presentación de recordatorios (fechas y colores)

**Files:**
- Create: `src/Acordate/Services/PresentacionRecordatorio.cs`
- Test: `tests/Acordate.Tests/Services/PresentacionRecordatorioTests.cs`

**Interfaces:**
- Produces:
  - `enum EstadoFecha { SinFecha, Futura, HoyOVencida }`
  - `static class PresentacionRecordatorio`, con:
    - `static EstadoFecha EstadoDe(DateOnly? fecha, DateOnly hoy)`
    - `static string TextoFecha(DateOnly? fecha, TimeOnly? hora, DateOnly hoy)`:
      - Devuelve `""` si no hay fecha, y si no, "Hoy" / "Mañana" / "Ayer" o `"{d} {mes}"`.
      - Meses cortos: `ene feb mar abr may jun jul ago sep oct nov dic`.
      - Si es de otro año, agrega el año: `"3 ene 2028"`.
      - Con hora, agrega `" · HH:mm"`.
    - `static string VariableColor(Importancia i)`: devuelve `"var(--ac-imp-baja)"` … `"var(--ac-imp-urgente)"`.
    - `static string TextoImportancia(Importancia i)`: "Baja" / "Media" / "Alta" / "Urgente".

- [ ] **Step 1: Escribir los tests que fallan**

```csharp
[Theory]
[InlineData(null, EstadoFecha.SinFecha)]
[InlineData("2026-12-10", EstadoFecha.Futura)]
[InlineData("2026-12-09", EstadoFecha.HoyOVencida)]
[InlineData("2026-11-30", EstadoFecha.HoyOVencida)]
public void EstadoDe(string? fecha, EstadoFecha esperado) { /* hoy = 2026-12-09 */ }

[Theory]
[InlineData("2026-12-09", null, "Hoy")]
[InlineData("2026-12-10", "10:30", "Mañana · 10:30")]
[InlineData("2026-12-08", null, "Ayer")]
[InlineData("2026-12-12", null, "12 dic")]
[InlineData("2027-01-03", null, "3 ene 2027")]
public void TextoFecha(string fecha, string? hora, string esperado) { /* hoy = 2026-12-09 */ }

[Fact] public void TextoFecha_SinFecha_Vacio()
[Fact] public void VariableColor_Urgente() => Assert.Equal("var(--ac-imp-urgente)", PresentacionRecordatorio.VariableColor(Importancia.Urgente));
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter PresentacionRecordatorioTests` → error de compilación.
- [ ] **Step 3: Implementar**
- [ ] **Step 4: Correr y verificar que pasan** — 11 passed.
- [ ] **Step 5: Commit** — `feat: textos de fecha y colores de importancia`

---

### Task 4: RecordatoriosService (casos de uso)

**Files:**
- Create: `src/Acordate/Services/RecordatoriosService.cs`
- Modify: `src/Acordate/Program.cs` (singleton)
- Test: `tests/Acordate.Tests/Services/RecordatoriosServiceTests.cs`

**Interfaces:**
- Consumes: `IRepositorio<Recordatorio>`, `ConfiguracionService`, `TimeProvider`, `RecordatorioFactory`, `Recurrencia.ProximaOcurrencia`.
- Produces: `sealed class RecordatoriosService(IRepositorio<Recordatorio> repo, ConfiguracionService cfg, TimeProvider tiempo)`. Todas las escrituras actualizan `ActualizadoEn` con la hora local y disparan `event Action? Cambio`.

  **Consultas:**
  - `Task<IReadOnlyList<Recordatorio>> ObtenerTableroAsync()`: `Tipo != Rutina && !Archivado`, ordenado por `Estado` y después por `Orden`.
  - `Task<IReadOnlyList<Recordatorio>> ObtenerRutinasAsync()`: `Tipo == Rutina && !Archivado`, ordenado por `Hora` (las sin hora al final) y después por `Titulo`.
  - `Task<IReadOnlyList<Recordatorio>> ObtenerArchivadosAsync(string? busqueda)`:
    - Solo `Archivado`.
    - Filtra con `busqueda`: sin distinguir mayúsculas, en `Titulo`, `Descripcion` y los textos del `Historial`.
    - Ordena por `FinalizadoEn` descendente.
  - `Task<Recordatorio?> ObtenerAsync(Guid id)`.

  **Altas y edición:**
  - `Task<Recordatorio> CrearRapidoAsync(EstadoTablero columna, string titulo)`:
    - Crea un `General` con el título recortado, en esa columna, al final (`Orden = max + 1`).
    - Si el título queda vacío → `ArgumentException`.
  - `Task CrearAsync(Recordatorio nuevo)`: lo pone al final de su columna. En las rutinas, el `Orden` no importa.
  - `Task GuardarAsync(Recordatorio editado)`.
  - `Task AgregarAvanceAsync(Guid id, string texto)`:
    - Agrega un `Avance(ahora, texto.Trim())`.
    - Si el texto está vacío, no hace nada.

  **Tablero:**
  - `Task MoverAsync(Guid id, EstadoTablero destino, int indice)`:
    1. Saca la card de su columna.
    2. La inserta en `destino` en la posición `indice` (limitada a `0..count`).
    3. Renumera `Orden` como `0..n-1` en la columna de origen y en la de destino.

    Al entrar en `Finalizado`:
    - Pone `FinalizadoEn = ahora`. Al salir de `Finalizado`, lo vuelve a `null`.
    - Si la card tiene `Repeticion` y `Fecha`, no queda en Finalizado:
      - `Fecha` pasa a `Recurrencia.ProximaOcurrencia(r, Fecha + 1 día)`.
      - `Estado` vuelve a `Pendiente` y la card va al final de esa columna.
      - Se agrega el avance `"Completado el dd/MM"`, con la fecha de la ocurrencia completada.
      - `FinalizadoEn` queda en `null`.

  **Archivo:**
  - `Task<int> ArchivarVencidosAsync()`: archiva las `Finalizado` que cumplen `FinalizadoEn + DiasHastaArchivar días <= ahora`. Devuelve cuántas archivó.
  - `Task RestaurarAsync(Guid id)`:
    - Pone `Archivado = false`, `Estado = Pendiente` y `FinalizadoEn = null`, y la deja al final de Pendiente.
    - Vuelve a Pendiente y no a Finalizado porque, si no, se archivaría de nuevo en el próximo tick.
  - `Task BorrarDefinitivoAsync(Guid id)`.

  **Rutinas:**
  - `Task MarcarRutinaAsync(Guid id, DateOnly dia, bool hecha)`: agrega o quita `dia` en `DiasCompletados`.

- [ ] **Step 1: Escribir los tests que fallan** (con `RepositorioEnMemoria`, `AlmacenConfiguracionEnMemoria` y `FakeTimeProvider` en 2026-12-09 10:00, hora local)

```csharp
[Fact] public async Task CrearRapido_CreaGeneralAlFinalDeLaColumna()       // 2 en Pendiente → nueva Orden 2, Tipo General
[Fact] public async Task CrearRapido_TituloVacio_Lanza()                    // "   " → ArgumentException
[Fact] public async Task Tablero_NoIncluyeRutinasNiArchivados()
[Fact] public async Task Mover_EntreColumnas_RenumeraOrigenYDestinoSinHuecos()  // Review Focus 3
{ /* Pendiente [a,b,c], EnCurso [d] → Mover(b, EnCurso, 0) → Pendiente a(0),c(1); EnCurso b(0),d(1) */ }
[Fact] public async Task Mover_ALaMismaPosicion_NoCambiaNada()             // Review Focus 3
[Fact] public async Task Mover_AColumnaVaciaConIndiceGrande_QuedaPrimera() // indice 99 → Orden 0
[Fact] public async Task Mover_AFinalizado_GuardaFinalizadoEn_YAlSalirSeLimpia()
[Fact] public async Task Finalizar_ConRepeticion_VuelveAPendienteConProximaFecha()
{ /* Importante semanal [Wednesday], Fecha 9/12 → Mover(Finalizado) → Estado Pendiente, Fecha 16/12, Historial último "Completado el 09/12", FinalizadoEn null */ }
[Fact] public async Task AgregarAvance_RecortaEIgnoraVacios()
[Fact] public async Task ArchivarVencidos_SoloLosFinalizadosHaceNDias()
{ /* DiasHastaArchivar 7: finalizado 2/12 10:00 → archiva; 3/12 10:01 → no; EnCurso viejo → no; devuelve 1 */ }
[Fact] public async Task Restaurar_VuelveAPendienteYNoSeReArchiva()
{ /* restaurar → Archivado false, Estado Pendiente; ArchivarVencidosAsync() → 0 */ }
[Fact] public async Task Archivados_BuscaEnTituloDescripcionEHistorial()  // "perro" encuentra por historial, "PERRO" también
[Fact] public async Task MarcarRutina_AgregaYQuitaElDia()
[Fact] public async Task Escrituras_DisparanCambio()
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter RecordatoriosServiceTests` → error de compilación.
- [ ] **Step 3: Implementar `RecordatoriosService` y registrarlo en `Program.cs`**
- [ ] **Step 4: Correr y verificar que pasan** — 14 passed.
- [ ] **Step 5: Commit** — `feat: casos de uso de recordatorios (tablero, archivo, rutinas)`

---

### Task 5: CalculadorAvisos

**Files:**
- Create: `src/Acordate/Models/Aviso.cs`, `src/Acordate/Services/CalculadorAvisos.cs`
- Test: `tests/Acordate.Tests/Services/CalculadorAvisosTests.cs`

**Interfaces:**
- Consumes: `Recurrencia.OcurreEn`, `Configuracion.HoraAvisoTodoElDia`, `PresentacionRecordatorio.TextoFecha`.
- Produces:
  - `sealed record Aviso(Guid RecordatorioId, DateOnly Ocurrencia, DateTime Momento, string Titulo, string Detalle, Importancia Importancia)`, con `string Clave => $"{RecordatorioId}:{Ocurrencia:yyyy-MM-dd}"`.
    - `Detalle` = `TextoFecha(Ocurrencia, Hora, hoy)`, o `"Hoy · todo el día"` si no tiene hora y la ocurrencia es hoy. Acá `hoy` es `DateOnly.FromDateTime(hastaInclusivo)`.
  - `static class CalculadorAvisos { static IReadOnlyList<Aviso> Calcular(IEnumerable<Recordatorio> todos, DateTime desdeExclusivo, DateTime hastaInclusivo, Configuracion cfg, IReadOnlySet<string> yaAvisados) }`:
    - Devuelve los avisos cuyo `Momento` cae en `(desde, hasta]` y cuya clave no está en `yaAvisados`, ordenados por `Momento`.
    - `Momento = Ocurrencia + (Hora ?? cfg.HoraAvisoTodoElDia) − anticipación`.
    - Las ocurrencias a revisar van desde `desde.Date` hasta `hasta.Date + 1 día`, porque un aviso de 1 día antes cae el día anterior a su ocurrencia.
    - Se excluye un recordatorio si:
      - tiene `Notificar == false`;
      - tiene `Archivado`;
      - no es rutina y está en `Estado == Finalizado`;
      - es rutina y la ocurrencia ya está en `DiasCompletados`.

- [ ] **Step 1: Escribir los tests que fallan** (`cfg` por defecto: 09:00)

```csharp
[Fact] public void ImportanteConHora_AvisaEnSuMomento()            // 9/12 10:30, ventana (10:29, 10:30] → 1 aviso, Momento 10:30
[Fact] public void FueraDeLaVentana_NoAvisa()                      // ventana (10:30, 10:31] → 0
[Fact] public void TodoElDia_AvisaALaHoraConfigurada()            // sin hora → Momento 09:00
[Fact] public void TodoElDia_ConUnDiaDeAnticipacion_AvisaElDiaAnterior() // Review Focus 5: ocurrencia 10/12, Dia1 → Momento 9/12 09:00
[Fact] public void Anticipacion15Minutos()                         // 10:30 → Momento 10:15
[Fact] public void RutinaYaTildadaHoy_NoAvisa()                    // Review Focus 5
[Fact] public void FinalizadoOArchivadoOSinNotificar_NoAvisan()    // Review Focus 5
[Fact] public void YaAvisado_NoSeRepite()                          // clave en yaAvisados → 0
[Fact] public void RutinaDiaria_VentanaDeTresDias_DaTresAvisosOrdenados()
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter CalculadorAvisosTests` → error de compilación.
- [ ] **Step 3: Implementar**
- [ ] **Step 4: Correr y verificar que pasan** — 9 passed.
- [ ] **Step 5: Commit** — `feat: cálculo de avisos con anticipación y todo el día`

---

### Task 6: NotificacionesService, notificador del navegador y reloj periódico

**Files:**
- Create: `src/Acordate/Services/NotificacionesService.cs`, `src/Acordate/Services/TareasPeriodicas.cs`, `src/Acordate/Services/NotificadorJs.cs`, `src/Acordate/Storage/IAlmacenEstadoAvisos.cs`, `src/Acordate/Storage/AlmacenEstadoAvisosIndexedDb.cs`, `src/Acordate/Storage/AlmacenEstadoAvisosEnMemoria.cs`, `src/Acordate/Models/EstadoAvisos.cs`, `src/Acordate/wwwroot/js/acordate-notif.js`
- Modify: `src/Acordate/wwwroot/js/acordate-db.js` (`getEstado(clave)` y `putEstado(clave, obj)` sobre el store `config`), `src/Acordate/Program.cs`
- Test: `tests/Acordate.Tests/Services/NotificacionesServiceTests.cs`, `tests/Acordate.Tests/Services/TareasPeriodicasTests.cs`

**Interfaces:**
- Consumes: `CalculadorAvisos.Calcular`, `RecordatoriosService.ObtenerAsync`, `RecordatoriosService.ArchivarVencidosAsync`, `IRepositorio<Recordatorio>`, `ConfiguracionService`, `TimeProvider`.
- Produces:
  - `sealed class EstadoAvisos { DateTime? UltimoChequeo; HashSet<string> Avisados = []; }`
  - `interface IAlmacenEstadoAvisos { Task<EstadoAvisos> CargarAsync(); Task GuardarAsync(EstadoAvisos e); }`. La versión de IndexedDB usa la clave `"avisos"` del store `config`.
  - `enum PermisoNotificaciones { NoSoportado, Pendiente, Concedido, Denegado }`
  - `interface INotificadorNavegador`, con:
    - `Task<PermisoNotificaciones> PermisoAsync()`
    - `Task<PermisoNotificaciones> PedirPermisoAsync()`
    - `Task MostrarAsync(string titulo, string cuerpo, string tag, Guid? abrirId)`
  - JS `acordate-notif.js`: `permiso()`, `pedirPermiso()`, `mostrar(titulo, cuerpo, tag, abrirId)`. Al hacer clic en la notificación: `window.focus()`, `Blazor.navigateTo('recordatorios' + (abrirId ? '?abrir=' + abrirId : ''))` y cierra la notificación. El ícono es `icon-192.png`.
  - El diseño (§8.4) pide un ícono según la importancia. Se resuelve sin imágenes nuevas: el título lleva un círculo de color adelante. Lo arma `static string PresentacionRecordatorio.Marca(Importancia i)` (se suma en esta task, con su test):

    | Importancia | Marca |
    |---|---|
    | Baja | 🟢 |
    | Media | 🟡 |
    | Alta | 🟠 |
    | Urgente | 🔴 |

    Ejemplo: `"🟠 Acordate: Comida perro"`. El resumen de atrasados no lleva marca.
  - `sealed class NotificacionesService(IRepositorio<Recordatorio> repo, ConfiguracionService cfg, IAlmacenEstadoAvisos almacen, INotificadorNavegador notificador, TimeProvider tiempo)`:
    - `IReadOnlyList<Aviso> EnPantalla { get; }`: avisos que el usuario todavía no descartó en la app.
    - `event Action? Cambio`.
    - `Task ChequearAsync()`.
    - `void Descartar(string clave)`, `void DescartarTodos()`.
    - `Task ProbarAsync()`: manda "Acordate: notificación de prueba" / "Si ves esto, los avisos funcionan."
  - `sealed class TareasPeriodicas(RecordatoriosService recordatorios, NotificacionesService notificaciones, TimeProvider tiempo)`:
    - `Task TickAsync()`: archiva y después chequea.
    - `void Iniciar()`: corre un tick enseguida y después uno cada **60 s** con `tiempo.CreateTimer`. Las excepciones de cada tick se capturan (`Console.Error`) para que el reloj no se corte.

**Algoritmo de `ChequearAsync`** (fija el comportamiento de los Review Focus 1 y 4):

1. `ahora` = hora local. Cargar el estado.
2. Primera vez (`UltimoChequeo == null`): solo se guarda `UltimoChequeo = ahora`. No se avisa nada histórico.
3. `desde = max(UltimoChequeo, ahora − 7 días)`.
4. `avisos = CalculadorAvisos.Calcular(recordatorios, desde, ahora, cfg, Avisados)`.
5. Separar los avisos:
   - **Atrasados:** `Momento < ahora − 2 min`.
   - **Al día:** el resto.
6. Si el permiso es `Concedido`:
   - Cada aviso al día → `MostrarAsync("Acordate: " + Titulo, Detalle, Clave, RecordatorioId)`.
   - Si hay atrasados → **una** notificación `"Acordate: te perdiste {n} aviso(s)"`. El cuerpo son los primeros 3 títulos separados por `", "` y, si hay más, `" y {k} más"`. El tag es `"resumen"` y `abrirId` es `null`.
7. **Siempre**, con cualquier permiso, todos los avisos se agregan a `EnPantalla`, sin duplicar claves.
8. Agregar las claves a `Avisados` y quitar las de ocurrencias de más de 8 días. Guardar `UltimoChequeo = ahora` y disparar `Cambio`.

- [ ] **Step 1: Escribir los tests que fallan** (con `NotificadorFalso`, que registra las llamadas y tiene el permiso configurable, `AlmacenEstadoAvisosEnMemoria` y `FakeTimeProvider`)

```csharp
[Fact] public async Task PrimerChequeo_NoAvisaNadaHistorico()
[Fact] public async Task AvisoAlDia_MandaUnaNotificacionConTituloYTag()
{ /* chequeo 10:29, recordatorio 10:30, avanzar a 10:30:30, chequeo → 1 Mostrar("Acordate: Comida perro", "Hoy · 10:30", "{id}:2026-12-09", id) */ }
[Fact] public async Task AppCerradaHoras_MandaUnSoloResumenConLosAtrasados()   // Review Focus 1
{ /* chequeo 08:00; 3 avisos 09:00/10:00/11:00; avanzar a 15:00; chequeo → 1 sola llamada, tag "resumen", titulo "Acordate: te perdiste 3 avisos"; EnPantalla.Count == 3 */ }
[Fact] public async Task TrasRecargar_NoRepiteLosYaAvisados()                  // Review Focus 1
{ /* tras el resumen, nueva instancia del servicio con el mismo almacén, chequeo → 0 llamadas nuevas */ }
[Fact] public async Task PermisoDenegado_NoLlamaAlNavegadorPeroMuestraEnPantalla()   // Review Focus 4
[Fact] public async Task Resumen_ConMasDeTres_DiceYKMas()                      // 5 atrasados → cuerpo "a, b, c y 2 más"
[Fact] public async Task Descartar_SacaDeEnPantalla()
[Fact] public void Marca_PorImportancia()   // Baja "🟢", Urgente "🔴"; y la notificación al día lleva "🟠 Acordate: …" para Alta

// TareasPeriodicasTests
[Fact] public async Task Tick_ArchivaVencidosYChequeaAvisos()
[Fact] public async Task Iniciar_CorreCadaSesentaSegundos()   // FakeTimeProvider.Advance(60s) dos veces → 3 ticks contados (inicial + 2)
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter "NotificacionesServiceTests|TareasPeriodicasTests"` → error de compilación.
- [ ] **Step 3: Implementar los servicios, los almacenes, `NotificadorJs`, el JS y el registro en `Program.cs`**

`Program.cs`, después de `TemaService.InicializarAsync()`: `host.Services.GetRequiredService<TareasPeriodicas>().Iniciar();`

- [ ] **Step 4: Correr y verificar que pasan** — 10 passed.
- [ ] **Step 5: Commit** — `feat: notificaciones del navegador, avisos atrasados y reloj periódico`

---

### Task 7: Tablero (columnas, cards, drag & drop, alta rápida)

**Files:**
- Create: `src/Acordate/Components/Recordatorios/Tablero.razor` (+ `.razor.css`), `Components/Recordatorios/CardRecordatorio.razor` (+ `.razor.css`)
- Modify: `src/Acordate/Pages/Recordatorios.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Components/TableroTests.cs`

**Interfaces:**
- Consumes: `RecordatoriosService` (consultas, `CrearRapidoAsync`, `MoverAsync`, `Cambio`), `PresentacionRecordatorio`, `TimeProvider`.
- Produces:
  - **`Pages/Recordatorios.razor`** (`/recordatorios`):
    - Encabezado "Recordatorios", con un botón "Nuevo recordatorio" (`data-test="nuevo"`, conectado en la Task 8).
    - Selector de vista: **Tablero | Rutinas | Archivo** (`data-test="vista-tablero|vista-rutinas|vista-archivo"`), que arranca en Tablero.
    - `[SupplyParameterFromQuery] Guid? Abrir` (se usa en la Task 8).
  - **`Tablero.razor`:**
    - `[Parameter] EventCallback<Guid> AlAbrir`.
    - Tres columnas (`data-columna="Pendiente|EnCurso|Finalizado"`), con títulos "Pendiente", "En curso" y "Finalizado" y el contador de cards.
    - Al pie de cada columna, "+ Agregar":
      1. Abre un input (`data-test="alta-{Estado}"`).
      2. Enter guarda con `CrearRapidoAsync`; Escape o un título vacío cancela.
      3. El input queda abierto para cargar la siguiente card.
  - **`CardRecordatorio.razor`:**
    - `[Parameter] Recordatorio Recordatorio`, `[Parameter] DateOnly Hoy`, `[Parameter] EventCallback AlClick`.
    - Muestra la barrita de 44×6 px con `VariableColor`, el título y la fila de metadatos.
    - Chip de fecha con `TextoFecha`, con la clase `vencida` si es `HoyOVencida`: fondo `#c9372c` y texto blanco.
    - Íconos: campana si `Notificar`, notas si `Historial.Count > 0`, repetir si tiene `Repeticion`.
    - `draggable="true"` y `data-id`.
  - **Drag & drop** con eventos HTML5 de Blazor (sin librería):
    1. `@ondragstart` guarda el id que se arrastra.
    2. `@ondragover:preventDefault` en las columnas y en las cards.
    3. Soltar sobre una card → se inserta **antes** de esa card.
    4. Soltar sobre el espacio libre de la columna → al final.
    5. Llama a `MoverAsync(id, columna, indice)`. El índice se calcula sobre la lista de la columna destino **sin** la card que se mueve.

- [ ] **Step 1: Escribir los tests que fallan (bUnit)**

```csharp
[Fact] public void MuestraTresColumnasConSusCards()          // 2 Pendiente, 1 EnCurso, 0 Finalizado → contadores "2", "1", "0"
[Fact] public void NoMuestraRutinas()
[Fact] public async Task AltaRapida_EnterCreaLaCardEnEsaColumna()
{ /* click "+ Agregar" de EnCurso, input.KeyDown Enter con valor "Llamar al banco" → repo tiene General "Llamar al banco" en EnCurso y se ve la card */ }
[Fact] public async Task SoltarSobreOtraCard_InsertaAntes()
{ /* Pendiente [a,b], arrastrar c (EnCurso) y soltar sobre b → Pendiente a,c,b */ }
[Fact] public async Task SoltarEnColumnaVacia_LaMueveAlFinal()
{ /* arrastrar a y soltar en el espacio de Finalizado → Estado Finalizado */ }
[Fact] public void CardVencida_TieneChipRojo()                // Fecha ayer → .chip-fecha.vencida
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter TableroTests`.
- [ ] **Step 3: Implementar la página, `Tablero` y `CardRecordatorio`**

Estilos según la maqueta:
- Columnas: `.ac-panel` de ~280 px, en una fila con scroll horizontal si no entran.
- Cards: `.ac-card`, con `cursor: grab`.
- Mientras se arrastra, la card de origen queda con `opacity: .5`.
- La columna bajo el puntero se marca con un borde `--ac-hoy-texto`.

- [ ] **Step 4: Correr y verificar que pasan** — 6 passed.
- [ ] **Step 5: Verificación en el navegador:**
  1. Crear 3 cards con "+ Agregar".
  2. Arrastrarlas entre columnas y reordenarlas.
  3. Recargar (F5) y comprobar que el orden se mantiene.
  4. Revisar en claro y en oscuro.
- [ ] **Step 6: Commit** — `feat: tablero de recordatorios con drag & drop y alta rápida`

---

### Task 8: Diálogo de detalle (crear y editar)

**Files:**
- Create: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (+ `.razor.css`), `Components/Recordatorios/AbrirRecordatorio.cs`
- Modify: `src/Acordate/Pages/Recordatorios.razor`, `Components/Recordatorios/Tablero.razor`
- Test: `tests/Acordate.Tests/Components/DialogoRecordatorioTests.cs`

**Interfaces:**
- Consumes: `RecordatoriosService` (`ObtenerAsync`, `CrearAsync`, `GuardarAsync`, `AgregarAvanceAsync`), `RecordatorioFactory.Crear`, `IDialogService`, `ConfiguracionService.Actual.AvisoPorDefecto`.
- Produces:
  - `static class AbrirRecordatorio`:
    - `static Task<bool> NuevoAsync(IDialogService d, TipoRecordatorio tipo, DateOnly? fecha = null)`
    - `static Task<bool> EditarAsync(IDialogService d, Guid id)`

    Devuelven `true` si se guardó. La fase 4 (Calendario) usa `NuevoAsync` con una fecha.
  - **`DialogoRecordatorio`** (`MudDialog`). Parámetros: `Guid? Id`, `TipoRecordatorio TipoInicial`, `DateOnly? FechaInicial`.

    Los campos tienen `data-test` igual a su nombre:

    | Campo | Control |
    |---|---|
    | `titulo` | obligatorio, con el mensaje "Poné un título" |
    | `descripcion` | texto |
    | `tipo` | botones segmentados Rutina / General / Importante |
    | `importancia` | 4 botones con su color |
    | `fecha` | `MudDatePicker`, con botón para quitarla |
    | `hora` | `MudTimePicker` 24 h, con "Todo el día" para quitarla |
    | `repeticion` | Sin repetir / Diaria / Semanal (con chips de los días, lunes a domingo) / Mensual |
    | `notificar` | switch |
    | `aviso` | select de `AvisoAnticipado`: "En el momento", "5 min antes", "15 min antes", "1 hora antes", "1 día antes" |
    | `google` | switch "Enviar a Google Calendar", deshabilitado, con el texto "Disponible cuando conectes Google (próximamente)" |

    - **Al crear:**
      - Arranca con `RecordatorioFactory.Crear(TipoInicial, "", ahora)`, con `AvisoAnticipado = cfg.AvisoPorDefecto`.
      - Si hay `FechaInicial`, la usa.
      - **Cambiar el tipo vuelve a aplicar los valores por defecto** del tipo nuevo, conservando título, descripción y fecha. Recién al **editar**, cambiar el tipo no toca el resto de los campos.
    - **Al editar:** se ve el **historial** (fecha `dd/MM HH:mm` y texto, del más nuevo al más viejo) y un input "Agregar avance" (`data-test="avance"`) que se agrega con Enter o con el botón.
    - **Validación:**
      - Si es una rutina sin hora, aparece el aviso "Las rutinas necesitan una hora" y no se guarda.
      - Si es semanal sin días, aparece "Elegí al menos un día".
      - Las rutinas siempre se repiten (§8.2): con tipo Rutina, la opción "Sin repetir" queda deshabilitada.
    - **Botones:** "Guardar" (primario) y "Cancelar".
  - **Conexiones:**
    - Click en una card → `EditarAsync`.
    - "Nuevo recordatorio" → `NuevoAsync(Importante)`.
    - Si la página tiene `?abrir={id}` → `EditarAsync(id)` al cargar.

- [ ] **Step 1: Escribir los tests que fallan (bUnit, renderizando `MudDialogProvider` y abriendo con `AbrirRecordatorio`)**

```csharp
[Fact] public async Task Nuevo_GuardarSinTitulo_MuestraErrorYNoGuarda()
[Fact] public async Task Nuevo_Importante_GuardaConValoresPorDefecto()     // título "Comida perro" → repo: Importante, Alta, Notificar, Fecha hoy
[Fact] public async Task Nuevo_CambiarTipoARutina_AplicaDefaultsDeRutina() // → Baja, Repeticion Diaria
[Fact] public async Task Rutina_SinHora_NoSeGuarda()                         // mensaje "Las rutinas necesitan una hora"
[Fact] public async Task Editar_AgregarAvance_ApareceEnElHistorial()        // "Se realizó la compra" + Enter → Historial y lista
[Fact] public async Task Editar_CambiarTipo_NoPisaLaImportancia()          // Importante Urgente → tipo General → sigue Urgente
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter DialogoRecordatorioTests`.
- [ ] **Step 3: Implementar `DialogoRecordatorio` y `AbrirRecordatorio`, y conectarlos**
- [ ] **Step 4: Correr y verificar que pasan** — 6 passed.
- [ ] **Step 5: Verificación en el navegador:**
  1. Crear "Comida perro" Importante para hoy a las 10:30.
  2. Editarla y agregar el avance "Se realizó la compra, llega el martes".
  3. Moverla a En curso y cambiarle la fecha al martes.
  4. Abrir `/recordatorios?abrir={id}` y comprobar que abre el diálogo.
- [ ] **Step 6: Commit** — `feat: diálogo de detalle de recordatorios con historial de avances`

---

### Task 9: Vistas de Rutinas y Archivo

**Files:**
- Create: `src/Acordate/Components/Recordatorios/ListaRutinas.razor` (+ `.razor.css`), `Components/Recordatorios/VistaArchivo.razor` (+ `.razor.css`)
- Modify: `src/Acordate/Pages/Recordatorios.razor`
- Test: `tests/Acordate.Tests/Components/RutinasYArchivoTests.cs`

**Interfaces:**
- Consumes: `RecordatoriosService` (`ObtenerRutinasAsync`, `MarcarRutinaAsync`, `ObtenerArchivadosAsync`, `RestaurarAsync`, `BorrarDefinitivoAsync`), `AbrirRecordatorio`, `IDialogService`, `TimeProvider`.
- Produces:
  - **`ListaRutinas`:**
    - Una fila por rutina (`data-rutina="{id}"`) con:
      - un checkbox "hecha hoy";
      - la hora `HH:mm`;
      - el título, tachado si está hecha hoy;
      - el resumen de la repetición: "Todos los días" / "Lun, Mié, Vie" / "Todos los meses, día 5";
      - una barrita de importancia.
    - Click en la fila (fuera del checkbox) → `EditarAsync`.
    - Botón "Nueva rutina" (`data-test="nueva-rutina"`) → `NuevoAsync(Rutina)`.
    - Si no hay rutinas: "Todavía no tenés rutinas. Creá la primera, por ejemplo «Sacar la basura» a las 8."
  - **`VistaArchivo`:**
    - Buscador (`data-test="buscar-archivo"`, filtra al escribir).
    - Una fila por recordatorio archivado: título, fecha en que se finalizó y los botones "Restaurar" y "Borrar".
    - "Borrar" pide confirmación con el mensaje "Se va a borrar «{titulo}» para siempre. No se puede deshacer."
    - Si no hay archivados: "No hay nada archivado. Lo finalizado llega acá solo a los {N} días."
  - **Entrada directa al Archivo:**
    - `Pages/Recordatorios.razor` suma `[SupplyParameterFromQuery] string? Vista`, que acepta `tablero`, `rutinas` o `archivo`.
    - En Configuración → Datos, el texto de la fase 1 ("El Archivo va a estar disponible…") se reemplaza por el link "Ir al Archivo" (`data-test="ir-archivo"`), que lleva a `recordatorios?vista=archivo` (§13).

- [ ] **Step 1: Escribir los tests que fallan (bUnit)**

```csharp
[Fact] public async Task Rutinas_TildarHoy_GuardaElDiaYTacha()
[Fact] public void Rutinas_ResumenDeRepeticion()            // semanal [Monday,Wednesday,Friday] → "Lun, Mié, Vie"
[Fact] public void Rutinas_Vacio_MuestraInvitacion()
[Fact] public async Task Archivo_BuscarFiltra()             // "perro" → 1 fila de 2
[Fact] public async Task Archivo_Restaurar_LaSacaDeLaLista()
[Fact] public async Task Archivo_BorrarConfirmado_LaEliminaDelRepo()
[Fact] public void Pagina_ConVistaArchivo_ArrancaEnElArchivo()   // /recordatorios?vista=archivo → se ve el buscador
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter RutinasYArchivoTests`.
- [ ] **Step 3: Implementar y conectar con el selector de vista**
- [ ] **Step 4: Correr y verificar que pasan** — 7 passed.
- [ ] **Step 5: Verificación en el navegador:**
  1. Crear la rutina "Sacar la basura" a las 08:00, diaria.
  2. Tildarla y recargar: sigue tildada.
  3. Finalizar una card y archivarla con `DiasHastaArchivar = 1` + el reloj, o forzando en DevTools un `FinalizadoEn` viejo.
  4. Buscarla, restaurarla y borrarla.
- [ ] **Step 6: Commit** — `feat: vistas de rutinas y archivo`

---

### Task 10: Notificaciones en la UI (Configuración y panel de avisos)

**Files:**
- Create: `src/Acordate/Components/Configuracion/SeccionNotificaciones.razor`, `src/Acordate/Components/PanelAvisos.razor` (+ `.razor.css`)
- Modify: `src/Acordate/Pages/Configuracion.razor` (la categoría `notificaciones` deja de ser "Próximamente"), `src/Acordate/Layout/MainLayout.razor` (incluye `PanelAvisos` arriba del `@Body`)
- Test: `tests/Acordate.Tests/Components/NotificacionesUiTests.cs`

**Interfaces:**
- Consumes: `NotificacionesService` (`EnPantalla`, `Cambio`, `Descartar`, `DescartarTodos`, `ProbarAsync`), `INotificadorNavegador`, `ConfiguracionService`, `AbrirRecordatorio.EditarAsync`.
- Produces:
  - **`SeccionNotificaciones`:**
    - Estado del permiso (`data-test="permiso"`):

      | Permiso | Texto |
      |---|---|
      | Concedido | "Activadas" |
      | Pendiente | "Todavía no diste permiso" + botón "Activar notificaciones" (`data-test="pedir-permiso"`) |
      | Denegado | "Bloqueadas en el navegador: habilitalas desde el candado de la barra de direcciones" |
      | NoSoportado | "Este navegador no soporta notificaciones" |

    - Botón "Probar notificación" (`data-test="probar"`).
    - Select "Aviso anticipado por defecto", que guarda `AvisoPorDefecto`.
    - Recuadro de ayuda con el texto exacto: "Para que Acordate te avise siempre, Edge no tiene que dormir esta pestaña: Configuración → Sistema y rendimiento → «Nunca suspender estos sitios» → Agregar → la dirección de Acordate."
  - **`PanelAvisos`:**
    - Si `EnPantalla` no está vacío, muestra un panel arriba del contenido con:
      - el título "Te perdiste esto mientras no estabas" si alguno es atrasado, o "Avisos" si no;
      - una fila por aviso con la barrita de importancia, el título y el detalle;
      - click en la fila → `EditarAsync`, y después `Descartar`;
      - una "x" por fila;
      - el botón "Descartar todos".
    - Si `EnPantalla` está vacío, no se renderiza nada.
    - El atrasado se calcula en la vista: `Momento < ahora − 2 min`.

- [ ] **Step 1: Escribir los tests que fallan (bUnit, con `NotificadorFalso` y `NotificacionesService` real sobre almacenes en memoria)**

```csharp
[Fact] public void Seccion_PermisoPendiente_MuestraBotonActivar()
[Fact] public async Task Seccion_ActivarPideElPermiso()
[Fact] public void Seccion_PermisoDenegado_ExplicaComoDesbloquear()
[Fact] public async Task Seccion_Probar_MandaLaNotificacionDePrueba()
[Fact] public void Panel_SinAvisos_NoRenderiza()
[Fact] public async Task Panel_ConAtrasados_MuestraTituloYDescartarTodosLoVacia()
```

- [ ] **Step 2: Correr y verificar que fallan** — `--filter NotificacionesUiTests`.
- [ ] **Step 3: Implementar**
- [ ] **Step 4: Correr la suite completa** — `dotnet test Acordate.slnx` → todo pasa (126).
- [ ] **Step 5: Verificación en el navegador (Edge real, en `http://localhost:5278`):**
  1. Activar notificaciones desde Configuración.
  2. "Probar notificación" muestra el aviso de Windows.
  3. Crear un Importante para dentro de 2 minutos y esperar: llega el aviso, y al hacer clic abre su detalle.
  4. Cerrar la pestaña, volver a abrirla después de que venza otro aviso: llega un solo resumen y aparece el panel "Te perdiste esto…".
- [ ] **Step 6: Commit** — `feat: configuración de notificaciones y panel de avisos`
