# Tanda D Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Checklist en recordatorios, rachas en rutinas, fondo personalizado y calendario usable con teclado.

**Architecture:** Cuatro tareas independientes sobre Blazor WASM + MudBlazor. Datos nuevos en `Recordatorio` y `Configuracion` (IndexedDB, entran solos en el backup). Lógica pura en servicios estáticos testeables; UI en componentes existentes.

**Tech Stack:** .NET 10, Blazor WASM, MudBlazor 9.15, xUnit + bUnit 2.15, `FakeTimeProvider`.

**Spec:** `docs/superpowers/specs/2026-12-12-acordate-tanda-d-design.md`

## Global Constraints

- Textos de la UI en castellano rioplatense.
- Tests primero (RED→GREEN); suite completa verde al cerrar cada tarea: `timeout 500 dotnet test Acordate.slnx --blame-hang-timeout 60s`.
- No subir la versión del backup: los campos nuevos son opcionales y un backup viejo se importa igual.
- Nada de la checklist viaja a Google; tildar ítems o rutinas no marca cambios para Google.
- Imagen de fondo: máximo 1920 px de lado, JPEG; si el data URL resultante pasa de 1,5 MB no se guarda («La imagen es muy pesada»).

## Review Focus

1. Tildar un ítem de la checklist de un recordatorio que está en Google no cambia `ActualizadoEn` (no lo marca pendiente) → test `AlternarItem_NoCuentaParaGoogle` (Tarea 1).
2. Rutina diaria con hoy sin tildar y los 3 días anteriores tildados → racha 3, no 0 → test `Racha_HoyPendiente_NoCorta` (Tarea 2).
3. Rutina de lunes y jueves tildada sus últimas 4 ocurrencias → racha 4 aunque los martes no estén tildados → test `Racha_Semanal_SaltaDiasQueNoTocan` (Tarea 2).
4. Una clave de fondo desconocida (backup viejo o editado) cae al fondo default sin romper → test `Fondo_ClaveDesconocida_UsaElDefault` (Tarea 3).
5. Flecha derecha en el último día visible de la grilla no se sale ni tira error: el foco queda en ese día → test `Flechas_EnElBorde_NoSeSale` (Tarea 4).

---

### Task 1: Checklist en un recordatorio

**Files:**
- Create: `src/Acordate/Models/ItemChecklist.cs`
- Modify: `src/Acordate/Models/Recordatorio.cs` (agregar `Checklist`)
- Modify: `src/Acordate/Services/RecordatoriosService.cs` (`AlternarItemAsync`; `SoloCambiaronLasEtiquetas` pasa a ignorar también `Checklist` → renombrar a `SoloCambioLoLocal`)
- Modify: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (sección «Checklist»)
- Modify: `src/Acordate/Components/Recordatorios/VerRecordatorio.razor` (+ .css) (lista tildable)
- Modify: `src/Acordate/Components/Recordatorios/CardRecordatorio.razor` (progreso)
- Modify: `src/Acordate/Services/PresentacionRecordatorio.cs` (`ResumenChecklist`)
- Test: `tests/Acordate.Tests/Services/RecordatoriosServiceTests.cs`, `tests/Acordate.Tests/Components/DialogoRecordatorioTests.cs`, `tests/Acordate.Tests/Components/VerRecordatorioTests.cs`, `tests/Acordate.Tests/Services/PresentacionRecordatorioTests.cs`

**Interfaces:**
- Produces: `public sealed class ItemChecklist { public Guid Id { get; set; } = Guid.NewGuid(); public string Texto { get; set; } = ""; public bool Hecho { get; set; } }`
- Produces: `Recordatorio.Checklist : List<ItemChecklist>` (default `[]`).
- Produces: `RecordatoriosService.AlternarItemAsync(Guid id, Guid itemId) : Task` — invierte `Hecho`, guarda sin tocar `ActualizadoEn`, dispara `Cambio`.
- Produces: `PresentacionRecordatorio.ResumenChecklist(IReadOnlyList<ItemChecklist> items) : string?` — `null` sin ítems; `"1/3"` con ítems.

- [ ] **Step 1: Tests que fallan**
  - Servicio: `AlternarItem_TildaYDestilda` (dos llamadas → `Hecho` true y false); `AlternarItem_NoCuentaParaGoogle` (recordatorio con `GoogleEventId`, `ActualizadoEn` no cambia tras alternar); `Guardar_SoloChecklist_NoCuentaParaGoogle` (editar solo la checklist con `GuardarAsync` conserva `ActualizadoEn`).
  - Presentación: `ResumenChecklist` → `null` para `[]`, `"1/3"` con 1 de 3 hechos.
  - Diálogo: `Checklist_AgregarConEnter` (abrir sección `seccion-checklist`, escribir en `input[data-test=nuevo-item]` y Enter → aparece `[data-test=item-texto]` con ese texto; guardar → 1 ítem guardado); `Checklist_SubirYBorrar` (dos ítems, `item-subir` del segundo invierte el orden; `item-borrar` deja uno); resumen de la sección: `"Sin ítems"` / `"1/3"`.
  - Vista: `Ver_TildarItem` (click en `input[data-test=item-<id>]` → guardado con `Hecho`=true, sin cerrar la vista); `Ver_SinChecklist_NoMuestraLaLista`.
  - Card: muestra `"☑ 1/3"` en `[data-test=progreso-checklist]` y nada sin ítems.
- [ ] **Step 2: Correr y ver que fallan** — `.superpowers/sdd/t.sh "FullyQualifiedName~Checklist|FullyQualifiedName~AlternarItem"` → falla por compilación (tipos que no existen).
- [ ] **Step 3: Implementar** — modelo, servicio, sección plegable «Checklist» (resumen con `ResumenChecklist` o «Sin ítems»), lista en la vista (checkbox + texto tachado si está hecho), progreso en la card. Ítems de texto vacío no se guardan (se descartan al guardar).
- [ ] **Step 4: Suite completa verde.**
- [ ] **Step 5: Commit** `feat: checklist dentro de un recordatorio`

### Task 2: Rachas en las rutinas

**Files:**
- Create: `src/Acordate/Services/Rachas.cs`
- Create: `src/Acordate/Components/Recordatorios/GrillaRacha.razor` (+ .css)
- Modify: `src/Acordate/Components/Inicio/PanelRutinaHoy.razor`, `src/Acordate/Components/Recordatorios/ListaRutinas.razor`, `src/Acordate/Components/Recordatorios/VerRecordatorio.razor`
- Test: `tests/Acordate.Tests/Services/RachasTests.cs`, `tests/Acordate.Tests/Components/VerRecordatorioTests.cs`, `tests/Acordate.Tests/Components/RutinasYArchivoTests.cs`

**Interfaces:**
- Consumes: `Recurrencia.OcurreEn(Recordatorio r, DateOnly dia) : bool`; `Recordatorio.DiasCompletados : HashSet<DateOnly>`.
- Produces: `public readonly record struct Racha(int Actual, int Mejor);` y `public static Racha Rachas.Calcular(Recordatorio r, DateOnly hoy)`.
- Produces: `public enum EstadoDiaRacha { Hecho, NoHecho, NoTocaba, HoyPendiente, Futuro }` y `public static IReadOnlyList<(DateOnly Dia, EstadoDiaRacha Estado)> Rachas.UltimasSemanas(Recordatorio r, DateOnly hoy, int semanas = 4)` — empieza el lunes de hace `semanas-1` semanas y termina el domingo de esta semana (28 días).

- [ ] **Step 1: Tests que fallan** (`RachasTests`, hoy = 2026-12-12, sábado)
  - `Racha_Diaria_Cuenta` (tildados 9, 10, 11 y 12 → Actual 4).
  - `Racha_HoyPendiente_NoCorta` (tildados 9, 10, 11; hoy no → Actual 3).
  - `Racha_Hueco_Corta` (tildados 8, 10, 11, 12 → Actual 3, Mejor 3).
  - `Racha_Semanal_SaltaDiasQueNoTocan` (lunes y jueves; tildados 1, 4, 8 y 11 dic → Actual 4).
  - `Racha_Mejor_GuardaLaMasLarga` (5 seguidos en noviembre, después hueco, después 2 → Actual 2, Mejor 5).
  - `Racha_SinNada_EsCero` y `Racha_AntesDelInicio_NoCuenta` (días tildados antes de `Fecha` se ignoran).
  - `UltimasSemanas_28DiasEmpezandoLunes` (primer día 2026-11-16 lunes, último 2026-12-13 domingo; el 12 sin tildar → `HoyPendiente`; el 13 → `Futuro`).
  - Componentes: `Inicio_RutinaConRacha_MuestraFueguito` (`[data-test=racha-<id>]` dice «🔥 3», `aria-label` «Racha: 3 seguidas»); con racha 1 no aparece; la vista de una rutina muestra `[data-test=racha-resumen]` «Racha actual: 3 · Mejor: 5» y 28 celdas en `[data-test=grilla-racha]`; un recordatorio que no es rutina no muestra nada de racha.
- [ ] **Step 2: Correr y ver que fallan** — `.superpowers/sdd/t.sh "FullyQualifiedName~Racha"` → falla por compilación.
- [ ] **Step 3: Implementar** — `Rachas.Calcular` recorre desde `hoy` hacia atrás hasta el inicio (`Fecha ?? CreadoEn`), saltando los días en que no ocurre; `Mejor` recorre desde el inicio hacia adelante. `GrillaRacha` dibuja 4 filas × 7 columnas con clase por estado y `title` con la fecha y el estado en castellano.
- [ ] **Step 4: Suite completa verde.**
- [ ] **Step 5: Commit** `feat: rachas en las rutinas`

### Task 3: Fondo personalizado

**Files:**
- Create: `src/Acordate/Services/FondosApp.cs`
- Modify: `src/Acordate/Models/Configuracion.cs` (`FondoClaro`, `FondoOscuro`, `FondoImagen`)
- Modify: `src/Acordate/Components/Configuracion/SeccionDiseno.razor` (+ .css)
- Modify: `src/Acordate/Layout/MainLayout.razor`, `src/Acordate/wwwroot/css/acordate.css`
- Test: `tests/Acordate.Tests/Services/FondosAppTests.cs`, `tests/Acordate.Tests/Components/ConfiguracionTests.cs` (o el archivo de tests de Configuración existente), `tests/Acordate.Tests/Layout/` (test del layout)

**Interfaces:**
- Produces: `Configuracion.FondoClaro : string?`, `Configuracion.FondoOscuro : string?` (clave de la paleta; `null` = default), `Configuracion.FondoImagen : string?` (data URL JPEG).
- Produces: `public sealed record FondoApp(string Clave, string Nombre, string Css);` `FondosApp.Claros : IReadOnlyList<FondoApp>`, `FondosApp.Oscuros : IReadOnlyList<FondoApp>`, `FondosApp.CssPara(Configuracion c, bool oscuro) : string` — devuelve `url("<imagen>") center / cover fixed` si hay imagen; si no, el `Css` de la clave elegida; si la clave es `null` o desconocida, el default (`#4c5fd5` en claro, `#1d2125` en oscuro: los valores actuales de `--ac-fondo`).
- Produces: `public const int FondosApp.MaxLado = 1920; public const int FondosApp.MaxBytesDataUrl = 1_572_864;`

- [ ] **Step 1: Tests que fallan**
  - `FondosApp`: `Fondo_SinElegir_UsaElDefault`; `Fondo_ClaveDesconocida_UsaElDefault`; `Fondo_Elegido_DevuelveSuCss` (por modo: la clave de claro no afecta al oscuro); `Fondo_ConImagen_GanaLaImagen` (los dos modos).
  - Layout: el contenedor `.app` lleva `style` con `--ac-fondo-app:` + `CssPara(...)` del modo actual.
  - Sección Diseño: hay `[data-test=fondo-claro-<clave>]` y `[data-test=fondo-oscuro-<clave>]` por cada fondo; click guarda la clave en la configuración y marca `aria-checked=true`; con imagen guardada aparece `[data-test=quitar-imagen]` y al tocarlo `FondoImagen` queda `null`; ya no aparece el texto «Más adelante vas a poder elegir fondos».
- [ ] **Step 2: Correr y ver que fallan** — `.superpowers/sdd/t.sh "FullyQualifiedName~Fondo|FullyQualifiedName~SeccionDiseno"`.
- [ ] **Step 3: Implementar** — paleta de 9 fondos por modo (claves del spec; lisos + degradés `linear-gradient`); `MainLayout` pone `style="--ac-fondo-app: …"` en `.app`; el CSS usa `background: var(--ac-fondo-app, var(--ac-fondo))` en `.app` (que ocupa al menos `100vh`). Imagen: `<InputFile accept="image/*">` → `file.RequestImageFileAsync("image/jpeg", MaxLado, MaxLado)` → leer (máx. 10 MB) → base64 → si el data URL pasa `MaxBytesDataUrl`, mensaje «La imagen es muy pesada» y no se guarda. Muestras: botones redondeados con el fondo como `background`, `role=radio`.
- [ ] **Step 4: Suite completa verde.**
- [ ] **Step 5: Commit** `feat: fondo personalizado con colores, degradés o una imagen propia`

### Task 4: Calendario con teclado (y docs)

**Files:**
- Modify: `src/Acordate/Components/Calendario/GrillaMes.razor` (+ .css), `src/Acordate/Components/Calendario/VistaSemana.razor` (+ .css)
- Modify: `src/Acordate/wwwroot/js/acordate-util.js` (si no hay ya una función para enfocar un selector)
- Modify: `docs/diseno.md` (§8 checklist y rachas, §12 fondo, §13 Diseño, accesibilidad del calendario), `docs/mejoras.md` (tanda D hecha)
- Test: `tests/Acordate.Tests/Components/CalendarioTests.cs`

**Interfaces:**
- Consumes: nada de las tareas anteriores.
- Produces: en `GrillaMes`, cada `.celda` con `tabindex` (`0` solo en el día marcado, `-1` el resto) y `role="gridcell"`; cada chip `.evento` con `tabindex="0"` y `role="button"`.

- [ ] **Step 1: Tests que fallan**
  - `Mes_UnSoloDiaEnfocable` (exactamente una `.celda[tabindex=0]`, y es hoy si hoy está a la vista).
  - `Flechas_MuevenElDia` (KeyDown `ArrowRight` → la siguiente celda queda con `tabindex=0`; `ArrowDown` → +7).
  - `Flechas_EnElBorde_NoSeSale` (en la última celda visible, `ArrowRight` deja la misma celda con `tabindex=0`).
  - `EnterEnDia_Crea` (KeyDown `Enter` en la celda marcada invoca `AlCrear` con ese día).
  - `EnterEnChip_Abre` y `EspacioEnChip_Abre` (mes y semana) — invocan `AlAbrir` con el id y no `AlCrear`.
- [ ] **Step 2: Correr y ver que fallan** — `.superpowers/sdd/t.sh "FullyQualifiedName~CalendarioTests"`.
- [ ] **Step 3: Implementar** — estado `_marcado : DateOnly` en `GrillaMes`; `@onkeydown` en la celda maneja flechas (con `:preventDefault` para no scrollear), Enter y Espacio; después de mover, enfocar la celda nueva por JS (`[data-dia=yyyy-MM-dd]`). Chips: `@onkeydown` Enter/Espacio → abrir, con `stopPropagation`. `:focus-visible` con `outline: 2px solid var(--ac-hoy-texto); outline-offset: 2px`. Actualizar `docs/diseno.md` y marcar la tanda D como hecha en `docs/mejoras.md`.
- [ ] **Step 4: Suite completa verde.**
- [ ] **Step 5: Commit** `feat: calendario usable con teclado`
