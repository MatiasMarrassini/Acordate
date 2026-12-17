# Tanda 1 — Hoy a todo el ancho y «To do de hoy»: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Hoy usa todo el ancho con una segunda columna (To do de hoy, Lo importante, Rachas), y el To do anota cosas del día sin perderlas.

**Architecture:** Lógica pura del To do en `TodoHoy` (static, testeable sin JS); estado guardado localmente vía `IAlmacenTodo` (store `config`, clave `todo-hoy`); `TodoHoyService` orquesta guardado, aviso entre pestañas (`ICanalTodo`, BroadcastChannel) y envío a Notas. UI: `CheckHecho` (check redondo reutilizable) y `PanelTodoHoy`; Hoy pasa a dos columnas con CSS.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9.15, bUnit, IndexedDB.

**Spec:** `docs/superpowers/specs/2026-12-17-acordate-hoy-y-pulido-design.md` (sección «Tanda 1 — Hoy» y las decisiones de la revisión).

## Global Constraints

- Textos de la UI en español rioplatense, como el resto de la app.
- El To do NO va al backup ni a Drive: clave `todo-hoy` del store `config`, como `ia`.
- Título de la nota: `To do dd/MM/yyyy` (fecha del día del To do).
- Animaciones ≤ 250 ms y apagadas con `prefers-reduced-motion: reduce`.
- Nada de librerías nuevas en esta tanda.
- Tests: `timeout 560 .superpowers/sdd/t.sh [filtro]`; log en `.superpowers/sdd/ultimo-test.log`.
- Commits con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. La app queda abierta y pasa la medianoche → el To do de ayer pasa a pendientes sin recargar (test en Task 3).
2. Renglón vacío o solo espacios → no se agrega; editar un renglón y dejarlo vacío → se borra (tests en Task 3).
3. Día pendiente con solo cosas tachadas → se descarta solo, sin aviso (test en Task 2).
4. «Descartar» y después «Deshacer» → vuelve exactamente lo que había (test en Task 3).
5. Otra pestaña cambia el To do → esta recarga y no pisa (test en Task 3 con el canal falso).

---

### Task 1: Check redondo `CheckHecho`

**Files:**
- Create: `src/Acordate/Components/CheckHecho.razor`, `src/Acordate/Components/CheckHecho.razor.css`
- Test: `tests/Acordate.Tests/Components/CheckHechoTests.cs`

**Interfaces:**
- Produces: `<CheckHecho Hecho="bool" HechoChanged="EventCallback<bool>" Etiqueta="string" DataTest="string?" />` — renderiza `<button type="button" role="checkbox" aria-checked="true|false" aria-label="@Etiqueta" data-test="@DataTest" class="check-hecho [hecho]">` con una tilde SVG adentro; el clic no propaga (`@onclick:stopPropagation`) e invoca `HechoChanged(!Hecho)`.

- [ ] **Step 1: Tests que fallan**

```csharp
[Fact] public void SinHacer_NoEstaMarcado()  // Render con Hecho=false → aria-checked="false", sin clase "hecho"
[Fact] public void Hecho_EstaMarcado()       // Hecho=true → aria-checked="true", clase "hecho"
[Fact] public void Click_PideElContrario()   // Hecho=false, HechoChanged captura valor; Click() → recibido == true
```

- [ ] **Step 2:** `timeout 560 .superpowers/sdd/t.sh CheckHecho` → falla: no existe `CheckHecho`.
- [ ] **Step 3: Implementar.** CSS: círculo 18 px, borde 2 px `var(--ac-texto2)`; `.hecho` relleno y borde `var(--mud-palette-primary)`, tilde blanca que aparece con `transform: scale(.6)→1` y opacidad en 180 ms; `@media (prefers-reduced-motion: reduce)` sin transición; foco visible con `outline`.
- [ ] **Step 4:** `t.sh CheckHecho` → pasa.
- [ ] **Step 5: Commit** `feat: check redondo CheckHecho`.

### Task 2: Modelo y lógica pura del To do

**Files:**
- Create: `src/Acordate/Models/TodoDia.cs`, `src/Acordate/Services/TodoHoy.cs`
- Test: `tests/Acordate.Tests/Services/TodoHoyTests.cs`

**Interfaces:**
- Produces (Models):
  - `RenglonTodo { Guid Id = Guid.NewGuid(); string Texto = ""; bool EsTarea; bool Hecho; }`
  - `DiaTodo { DateOnly Fecha; List<RenglonTodo> Renglones = []; }`
  - `EstadoTodo { DiaTodo? Actual; List<DiaTodo> Pendientes = []; bool UltimoEsTarea = true; }`
- Produces (`static class TodoHoy`):
  - `bool AlAbrir(EstadoTodo e, DateOnly hoy)` — si `Actual` es de un día anterior lo pasa a `Pendientes` (orden por fecha) salvo que no le quede nada sin tachar; descarta pendientes sin nada sin tachar; deja `Actual` del día `hoy` (vacío si cambió). Devuelve si cambió algo.
  - `static bool Queda(RenglonTodo r) => !(r.EsTarea && r.Hecho)`.
  - `int CosasPendientes(EstadoTodo e)` — renglones que `Queda` en todos los pendientes.
  - `void PasarAHoy(EstadoTodo e)` — agrega al final de `Actual` (con Id nuevos) los renglones que `Queda`, en orden de fecha; vacía `Pendientes`.
  - `string TituloNota(DateOnly fecha)` → `"To do 17/12/2026"`.
  - `string Documento(DiaTodo d)` — Delta de Quill: cada renglón es `{"insert":texto}` + `{"insert":"\n"}`; si es tarea el salto lleva `"attributes":{"list":"checked"|"unchecked"}`.
  - `string AvisoPendientes(EstadoTodo e, DateOnly hoy)` — un día y es ayer: `"Ayer te quedaron N cosas"`; un día otro: `"El dd/MM te quedaron N cosas"`; varios días: `"Te quedaron N cosas de días anteriores"`; con N=1, `"1 cosa"`.

- [ ] **Step 1: Tests que fallan** (fecha base 17/12/2026):

```csharp
AlAbrir_MismoDia_NoCambiaNada()                   // Actual 17/12 → false, Pendientes vacío
AlAbrir_DiaNuevo_PasaLoViejoAPendientes()          // Actual 16/12 con "Llamar" → Pendientes[0].Fecha==16/12, Actual.Fecha==17/12 y vacío
AlAbrir_SoloTachadas_SeDescartaSolo()              // Actual 16/12 con tarea Hecho=true → Pendientes vacío
AlAbrir_SinEstado_CreaElDeHoy()                    // Actual null → Actual.Fecha==17/12
PasarAHoy_LlevaLoQueQuedaEnOrden()                 // pendientes 14/12 ["A"(tarea), "B"(tarea,hecho)] y 15/12 ["tel"(texto)] → Actual = ["A","tel"], Pendientes vacío
CosasPendientes_NoCuentaTachadas()                 // == 2 en el caso anterior
TituloNota_UsaLaFecha()                            // "To do 17/12/2026"
Documento_TareasComoChecklistYTextoComoParrafo()   // parsea JSON: ops == [{insert:"A"},{insert:"\n",attributes:{list:"checked"}},{insert:"tel"},{insert:"\n"}]
AvisoPendientes_Ayer() / _OtroDia() / _VariosDias() / _UnaCosa()
```

- [ ] **Step 2:** `t.sh TodoHoyTests` → falla: no existen los tipos.
- [ ] **Step 3:** Implementar en los archivos indicados; JSON con `System.Text.Json.Nodes` como `DocumentoNota.DesdeTextoPlano`.
- [ ] **Step 4:** `t.sh TodoHoyTests` → pasa.
- [ ] **Step 5: Commit** `feat: lógica del To do de hoy`.

### Task 3: Guardado, pestañas y servicio

**Files:**
- Create: `src/Acordate/Storage/IAlmacenTodo.cs`, `src/Acordate/Storage/AlmacenTodoIndexedDb.cs`, `src/Acordate/Storage/AlmacenTodoEnMemoria.cs`, `src/Acordate/Services/TodoHoyService.cs`, `src/Acordate/Services/CanalTodoJs.cs`, `src/Acordate/wwwroot/js/acordate-todo.js`
- Modify: `src/Acordate/Program.cs` (registrar `IAlmacenTodo`, `ICanalTodo`, `TodoHoyService` como singletons), `src/Acordate/Components/Configuracion/SeccionDatos.razor` (en `BorrarTodoAsync`, `if (Servicios.GetService<TodoHoyService>() is { } todo) await todo.BorrarTodoAsync();` junto a los demás)
- Test: `tests/Acordate.Tests/Services/TodoHoyServiceTests.cs`, `tests/Acordate.Tests/Fakes/CanalTodoFalso.cs`

**Interfaces:**
- Consumes: Task 2 completo; `NotasService.Nueva()`, `NotasService.GuardarAsync(Nota)`.
- Produces:
  - `interface IAlmacenTodo { Task<EstadoTodo?> CargarAsync(); Task GuardarAsync(EstadoTodo e); Task BorrarAsync(); }` — IndexedDb con `getEstado/putEstado/deleteEstado("todo-hoy")` como `AlmacenIaIndexedDb`; EnMemoria guarda una copia (serializar/deserializar JSON, para que dos servicios no compartan la instancia).
  - `interface ICanalTodo { Task EscucharAsync(Func<Task> alCambiarAfuera); Task AvisarAsync(); }` — JS: `BroadcastChannel("acordate-todo")`; `escuchar(dotnet)` llama `dotnet.invokeMethodAsync("CambioAfuera")` al recibir mensaje y también en `visibilitychange` a visible; `avisar()` hace `postMessage(1)`. Si no hay BroadcastChannel, solo visibilidad.
  - `sealed class TodoHoyService(IAlmacenTodo almacen, ICanalTodo canal, NotasService notas, TimeProvider tiempo)`:
    - `EstadoTodo Estado { get; }`, `event Action? Cambio`
    - `Task IniciarAsync()` — carga, `AlAbrir(hoy)`, guarda si cambió, empieza a escuchar el canal (una vez). Al cambio de afuera: recarga del almacén, `AlAbrir`, `Cambio`.
    - `Task RevisarDiaAsync()` — `AlAbrir(hoy)`; si cambió guarda y avisa.
    - `Task AgregarAsync(string texto, bool esTarea)` — ignora vacío/espacios (Trim); recuerda `UltimoEsTarea`.
    - `Task AlternarAsync(Guid id)`, `Task CambiarTipoAsync(Guid id)` (al pasar a texto, `Hecho=false`), `Task EditarAsync(Guid id, string texto)` (vacío → borra), `Task BorrarAsync(Guid id)`.
    - `Task<Guid?> MandarANotasAsync()` — si `Actual` vacío devuelve null; si no, crea nota (`Titulo=TituloNota`, `Formato=Documento`, `Cuerpo=DocumentoNota.TextoPlano(Formato)`), vacía `Actual`, devuelve el Id.
    - `Task MandarPendientesANotasAsync()` — una nota por día pendiente con todos sus renglones (tachados incluidos, como «Mandar a Notas»); vacía `Pendientes`.
    - `Task PasarPendientesAHoyAsync()`.
    - `Task<IReadOnlyList<DiaTodo>> DescartarPendientesAsync()` y `Task RestaurarPendientesAsync(IReadOnlyList<DiaTodo> dias)`.
    - `Task BorrarTodoAsync()` — almacén vacío y estado nuevo.
    - Todo cambio: guarda, `canal.AvisarAsync()`, `Cambio`.

- [ ] **Step 1: Tests que fallan** (FakeTimeProvider 17/12/2026 10:00, `AlmacenTodoEnMemoria`, `CanalTodoFalso` que cuenta avisos y deja disparar `alCambiarAfuera`, `NotasService` con `RepositorioEnMemoria<Nota>`):

```csharp
Agregar_SeGuardaYOtroServicioLoVe()          // otro TodoHoyService sobre el mismo almacén, IniciarAsync → 1 renglón
Agregar_SoloEspacios_NoAgrega()
Editar_Vacio_BorraElRenglon()
Agregar_AvisaALasOtrasPestanas()             // canal.Avisos == 1
CambioAfuera_Recarga()                       // servicio B agrega en el almacén; canal de A dispara → A.Estado tiene el renglón y Cambio se invocó
PasaMedianoche_RevisarDia_PasaAPendientes()   // agregar, tiempo.Advance(15h), RevisarDiaAsync → Pendientes.Count==1, Actual vacío
MandarANotas_CreaNotaYVacia()                // nota.Titulo=="To do 17/12/2026", Formato con "checked", Actual vacío, devuelve Id
MandarANotas_Vacio_NoCreaNada()               // null y 0 notas
MandarPendientes_UnaNotaPorDia()             // 2 días → 2 notas con sus fechas
Descartar_YRestaurar_VuelveIgual()
BorrarTodo_DejaVacio()
```

- [ ] **Step 2:** `t.sh TodoHoyService` → falla: no existen.
- [ ] **Step 3:** Implementar; registrar en Program.cs; agregar el borrado en SeccionDatos.
- [ ] **Step 4:** `t.sh` (suite completa) → todo pasa (SeccionDatos usa `GetService`, así que sus tests no necesitan el servicio).
- [ ] **Step 5: Commit** `feat: guardado del To do de hoy, aviso entre pestañas y envío a Notas`.

### Task 4: Panel «To do de hoy»

**Files:**
- Create: `src/Acordate/Components/Hoy/PanelTodoHoy.razor`, `src/Acordate/Components/Hoy/PanelTodoHoy.razor.css`
- Test: `tests/Acordate.Tests/Components/PanelTodoHoyTests.cs`

**Interfaces:**
- Consumes: `TodoHoyService` (inyectado), `CheckHecho`, `AbrirNota.EditarAsync(IDialogService, Guid)`, `ISnackbar`.
- Produces: `<PanelTodoHoy />` (sin parámetros; usa `TimeProvider` para el aviso). Se suscribe a `Cambio` y se desuscribe en `Dispose`.

Markup (`data-test`):
- Panel `div.ac-panel` `panel-todo`; título `h2` «To do de hoy»; botón «Mandar a Notas» `todo-a-notas` (deshabilitado si `Actual` vacío).
- Aviso `todo-pendientes` si `Pendientes.Count>0`: texto `TodoHoy.AvisoPendientes`, botones «Pasarlas a hoy» `todo-pasar`, «Mandar a Notas» `todo-pendientes-notas`, «Descartar» `todo-descartar` (Snackbar «Descartado» con acción «Deshacer» → `RestaurarPendientesAsync`).
- Renglón `div.renglon[data-todo=@id]`: tarea → `CheckHecho` (`DataTest="todo-check-@id"`, tachado `.hecho` en el texto); texto → `span.punto` «•». Texto `span.texto` clickeable → `input` inline (`todo-editar`): Enter o blur guarda, Escape cancela. Menú `MudMenu` «⋯» (`todo-menu-@id`) con «Convertir en texto»/«Convertir en tarea» y «Borrar».
- Campo `input` `todo-nuevo` placeholder «Escribí algo…»; Enter agrega con el tipo actual y limpia. Botón de tipo `todo-tipo` con `aria-pressed` = es tarea, texto «☐ Tarea»; arranca en `Estado.UltimoEsTarea`.
- Tras «Mandar a Notas»: Snackbar «Mandado a Notas» con acción «Ver nota» → `AbrirNota.EditarAsync`.
- Renglones nuevos entran con fundido de 150 ms (apagado con reduced-motion).

- [ ] **Step 1: Tests que fallan** (registrar servicio real con almacén en memoria y canal falso; `Render<MudPopoverProvider>()`, `MudSnackbarProvider`):

```csharp
EscribirYEnter_AgregaTarea()             // Input "Llamar", KeyDown Enter → [data-todo] con [role=checkbox]
TipoTexto_AgregaConPunto()               // Click todo-tipo (aria-pressed pasa a false), agregar → .punto, sin checkbox
TildarTarea_LaTacha()                    // click en el check → texto con clase "hecho"
MandarANotas_Deshabilitado_SiVacio()
MandarANotas_CreaLaNota()                // agregar, click todo-a-notas → NotasService tiene 1 nota; sin renglones
ConPendientes_MuestraElAviso()           // estado con pendiente de ayer → texto "Ayer te quedaron 1 cosa"
Pasar_LasTraeAHoy()                      // click todo-pasar → aviso desaparece, renglón presente
```

- [ ] **Step 2:** `t.sh PanelTodoHoy` → falla.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `t.sh PanelTodoHoy` → pasa.
- [ ] **Step 5: Commit** `feat: panel To do de hoy`.

### Task 5: Hoy en dos columnas

**Files:**
- Modify: `src/Acordate/Pages/Hoy.razor`, `src/Acordate/Pages/Hoy.razor.css`, `src/Acordate/Services/AgendaInicio.cs`, `src/Acordate/Components/Inicio/PanelImportante.razor`
- Test: `tests/Acordate.Tests/Pages/HoyPageTests.cs`, `tests/Acordate.Tests/Services/AgendaInicioTests.cs` (o donde estén los tests de `LoImportante`)

**Interfaces:**
- Consumes: `PanelTodoHoy`, `PanelImportante`, `PanelRachas`, `TodoHoyService`.
- Produces:
  - `AgendaInicio.LoImportanteMasAdelante(IEnumerable<Recordatorio> todos, DateOnly hoy)` = `LoImportante(todos)` sin los que tienen `Fecha <= hoy`.
  - `PanelImportante`: `[Parameter] public bool SoloMasAdelante { get; set; }` (usa el método nuevo y el vacío «Nada más adelante. 🎉») y `data-test="panel-importante"` en el panel.

Layout de Hoy:
```
<div class="hoy">
  <h1 …/>
  <div class="columnas">
    <div class="izquierda"> vacío · Atrasado · día (hoy-dia) · Rutina de hoy </div>
    <div class="derecha"> PanelTodoHoy · PanelImportante SoloMasAdelante · PanelRachas </div>
  </div>
</div>
```
CSS: se quita `max-width: 560px`. `@media (min-width: 1100px)`: `.columnas { display:grid; grid-template-columns: minmax(0,1fr) minmax(320px,400px); gap:16px; align-items:start }`. Debajo de eso: `.columnas { display:flex; flex-direction:column }`, `.izquierda,.derecha { display:contents }` y `order` con `::deep`: To do 1, Atrasado 2, día 3, Rutina 4, Importante 5, Rachas 6. El reloj de Hoy (cada minuto) también llama `TodoHoy.RevisarDiaAsync()`; `OnInitializedAsync` llama `IniciarAsync()`.

- [ ] **Step 1: Tests que fallan:**

```csharp
// AgendaInicio
LoImportanteMasAdelante_SacaHoyYAtrasados()   // Fecha 16/12, 17/12, 20/12 y sin fecha Alta (hoy 17/12) → solo 20/12 y sin fecha
// HoyPageTests (registrar TodoHoyService, NotasService, almacén en memoria y canal falso en el constructor)
MuestraLaColumnaDerecha()                     // [data-test=panel-todo] y [data-test=panel-importante] presentes
ImportanteNoRepiteLoDeHoy()                   // "Dentista" (hoy 18 h) no aparece dentro de panel-importante; uno del 12/12 sí
```

- [ ] **Step 2:** `t.sh "LoImportanteMasAdelante|HoyPage"` → falla.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `t.sh` (suite completa) → todo pasa.
- [ ] **Step 5: Commit** `feat: Hoy a todo el ancho con To do, Lo importante y Rachas`.

### Task 6: Probar en el navegador

- [ ] Preview «acordate» (http://127.0.0.1:5278/hoy, entrar como invitado «Prueba» si hace falta). Verificar a 1280 px: dos columnas; agregar tarea y texto, tachar, cambiar tipo, editar, Mandar a Notas → nota en Notas con checklist. Recargar: el To do sigue. A 375 px: una columna con el To do primero.
- [ ] Simular día anterior: con JS de depuración, `putEstado("todo-hoy", …)` con `Actual.Fecha` de ayer vía el módulo de db, recargar → aviso «Ayer te quedaron…»; probar Pasar, Mandar y Descartar/Deshacer.
- [ ] Captura de pantalla para Matías. Commit si hubo ajustes de CSS (`fix: …`).
