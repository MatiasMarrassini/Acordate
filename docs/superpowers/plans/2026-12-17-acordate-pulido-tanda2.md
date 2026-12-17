# Tanda 2 — Pulido visual: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Checks redondos en toda la app, diálogo del recordatorio sin pie, versión bajo las categorías, ordenar pestañas arrastrando y animaciones cortas.

**Architecture:** Se reutiliza `CheckHecho` (tanda 1). El diálogo de ver recordatorio mueve sus acciones al título (`TitleContent`). El arrastre usa SortableJS dentro de la app, cargado a demanda por un módulo `acordate-ordenar.js` que deshace el movimiento del DOM y le avisa a Blazor, que vuelve a dibujar en el orden nuevo. Las animaciones son CSS global en `acordate.css`, más una clave por ruta en `MainLayout` para que la página nueva entre con fundido.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9.15, bUnit, SortableJS 1.15.7.

**Spec:** `docs/superpowers/specs/2026-12-17-acordate-hoy-y-pulido-design.md` (sección «Tanda 2 — Pulido»).

## Global Constraints

- Animaciones de 150–250 ms; todas apagadas con `prefers-reduced-motion: reduce`.
- SortableJS va en `src/Acordate/wwwroot/lib/sortable/Sortable.min.js` (no CDN), con su licencia MIT al lado (`LICENSE`), y se baja solo al abrir Configuración → Pestañas.
- Checks de «hecho» → `CheckHecho`; checkbox de «elegir» siguen cuadrados con `accent-color` del tema.
- Se conservan los `data-test` existentes donde el elemento sigue existiendo (los tests cambian `.Change(true)` por `.Click()`).
- Tests: `timeout 560 .superpowers/sdd/t.sh [filtro]`. Commits con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Tildar una rutina desde su fila no abre el recordatorio (el clic del check no se propaga) — test en Task 1.
2. Arrastrar y soltar en el mismo lugar → no guarda nada — test en Task 4.
3. Inicio no se puede mover ni recibir otra pestaña antes que él — test en Task 4.
4. Navegar con el teclado: flechas sobre el asa mueven; en el borde no hacen nada — test en Task 4.
5. Borrar desde el «⋮» sigue ofreciendo «Deshacer» como antes — test en Task 2.

---

### Task 1: Checks redondos en toda la app

**Files:**
- Modify: `src/Acordate/Components/Inicio/PanelRutinaHoy.razor` (`tildar-@id`), `src/Acordate/Components/Recordatorios/ListaRutinas.razor` (`hecha-@id`), `src/Acordate/Components/Recordatorios/VerRecordatorio.razor` (`item-@id`), `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (checklist al editar; nuevo `data-test="item-hecho"`), `src/Acordate/wwwroot/css/acordate.css` (`input[type=checkbox] { accent-color: var(--mud-palette-primary); }`) y los `.razor.css` de esas filas si el tachado necesita `transition`.
- Test: `tests/Acordate.Tests/Components/InicioTests.cs`, `RutinasYArchivoTests.cs`, `VerRecordatorioTests.cs`, `DialogoRecordatorioTests.cs`.

**Interfaces:** Consumes `CheckHecho` (`Hecho`, `HechoChanged`, `Etiqueta`, `DataTest`). Quedan como checkbox nativos (elegir): calendarios en `SeccionCuenta`, `FiltroEtiquetas`, «mostrar» de `SeccionPestanas`, pasos sugeridos de `DialogoRecordatorio`.

- [ ] **Step 1:** Cambiar en los tests existentes `Find("input[data-test=X]").Change(true)` por `Find("[data-test=X]").Click()` (InicioTests:132, RutinasYArchivoTests:63, VerRecordatorioTests:214) y agregar:

```csharp
// InicioTests
TildarRutina_NoAbreElRecordatorio()   // click en [data-test=tildar-{id}] → no hay diálogo abierto (FindAll(".mud-dialog") vacío)
// RutinasYArchivoTests
CheckDeRutina_EsRedondo()             // [data-test=hecha-{id}] tiene role=checkbox y clase check-hecho
// DialogoRecordatorioTests
ChecklistAlEditar_TildaConCheckRedondo() // click [data-test=item-hecho] → al guardar, Checklist[0].Hecho == true
```

- [ ] **Step 2:** `t.sh "Inicio|Rutinas|VerRecordatorio|DialogoRecordatorio"` → fallan los que esperan el check redondo.
- [ ] **Step 3:** Reemplazar los cuatro checks por `<CheckHecho …/>`; el tachado del texto con `transition: opacity .18s, color .18s`.
- [ ] **Step 4:** `t.sh` (suite completa) → pasa.
- [ ] **Step 5: Commit** `feat: checks redondos en rutinas y checklists`.

### Task 2: Diálogo del recordatorio con ✏️ ⋮ ✕ arriba

**Files:**
- Modify: `src/Acordate/Components/Recordatorios/VerRecordatorio.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Components/VerRecordatorioTests.cs`

**Interfaces:** Sin cambios hacia afuera: `AbrirRecordatorio` sigue recibiendo `PedidoEditar` y `"borrado"`.

Markup: `<TitleContent>` con fila: texto «Recordatorio» y a la derecha `MudIconButton` lápiz (`data-test="editar"`, `aria-label="Editar"`, `title="Editar"`) y `MudMenu` con ícono ⋮ (`Icons.Material.Filled.MoreVert`, `data-test="mas-acciones"`, `AriaLabel="Más acciones"`) con `MudMenuItem` «Guardar como plantilla» (`data-test="guardar-plantilla"`, ícono ContentCopy) y «Borrar» (`data-test="borrar"`, ícono `DeleteOutline`, color de error). La ✕ sigue siendo la del diálogo; la fila deja lugar a la derecha para no pisarla. Se borra `<DialogActions>` entero.

- [ ] **Step 1: Tests** (ajustar los existentes que clickean `borrar`/`guardar-plantilla`: primero abren `[data-test=mas-acciones]`):

```csharp
SinPie_NoHayCerrar()          // FindAll("[data-test=cerrar]") vacío y FindAll(".mud-dialog-actions") vacío
Editar_EstaEnElTitulo()       // Find(".mud-dialog-title [data-test=editar]") existe
Borrar_DesdeElMenu_OfreceDeshacer()  // click mas-acciones, click borrar → repo sin el recordatorio y snackbar con «Deshacer»
```

- [ ] **Step 2:** `t.sh VerRecordatorio` → fallan.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `t.sh VerRecordatorio` y `t.sh AbrirRecordatorio` → pasan.
- [ ] **Step 5: Commit** `feat: acciones del recordatorio arriba (editar y menú), sin pie`.

### Task 3: Versión debajo de las categorías

**Files:**
- Modify: `src/Acordate/Pages/Configuracion.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Pages/ConfiguracionPageTests.cs`

Markup: el `<nav class="categorias">` y la versión van juntos en `<div class="columna-categorias">`; la versión `<p class="version-app" data-test="version-app">` queda debajo del nav, alineada a la izquierda, con el mismo estilo chico. Si en el celular la sección está abierta (sin lista), la versión no se ve.

- [ ] **Step 1: Test:** `LaVersionVaDebajoDeLasCategorias()` → `Find(".columna-categorias > nav + [data-test=version-app]")` existe (cambia `MuestraLaVersionAbajo`).
- [ ] **Step 2:** `t.sh ConfiguracionPage` → falla.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `t.sh ConfiguracionPage` → pasa.
- [ ] **Step 5: Commit** `feat: la versión va debajo de las categorías`.

### Task 4: Ordenar pestañas arrastrando

**Files:**
- Create: `src/Acordate/wwwroot/lib/sortable/Sortable.min.js` y `LICENSE` (SortableJS 1.15.7, MIT), `src/Acordate/wwwroot/js/acordate-ordenar.js`, `src/Acordate/Services/Reordenar.cs`
- Modify: `src/Acordate/Components/Configuracion/SeccionPestanas.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Services/ReordenarTests.cs`, `tests/Acordate.Tests/Components/SeccionPestanasTests.cs` (o donde estén los de subir/bajar)

**Interfaces:**
- `static class Reordenar { static List<T> Mover<T>(IReadOnlyList<T> lista, int desde, int hasta) }` — devuelve una lista nueva con el elemento de `desde` en `hasta`; índices fuera de rango o iguales → copia sin cambios.
- `acordate-ordenar.js`:
  - `export async function activar(lista, dotnet)`: si no hay `window.Sortable`, agrega `<script src="lib/sortable/Sortable.min.js">` y espera a que cargue (una sola vez).
  - Crea `Sortable.create(lista, { handle: ".asa", draggable: ".movible", animation: 150, ghostClass: "fantasma" })`.
  - En `onEnd`, si `oldIndex !== newIndex`, deshace el movimiento en el DOM (vuelve a poner `item` en `oldIndex`) y llama `dotnet.invokeMethodAsync("MovidoAsync", oldIndex, newIndex)`. Los índices son entre los `.movible`, sin Inicio: usar `oldDraggableIndex`/`newDraggableIndex`.
  - `export function desactivar(lista)`: destruye la instancia.
- `SeccionPestanas`:
  - `[JSInvokable] public Task MovidoAsync(int desde, int hasta)`: índices entre las pestañas movibles. Guarda `OrdenPestanas` = Inicio + `Reordenar.Mover(movibles, desde, hasta)`.
  - En `OnAfterRenderAsync(primera)` importa el módulo y llama `activar` con la `ElementReference` del `<ul>`; en `DisposeAsync` llama `desactivar`.

Markup por fila (no Inicio): `<li class="movible">` con `<button type="button" class="asa" data-test="asa-@clave" aria-label="Mover @titulo (flechas arriba y abajo)">≡</button>` a la izquierda; `@onkeydown` ArrowUp/ArrowDown → `MoverAsync(clave, ∓1)` con `preventDefault`. Se quitan los botones ↑↓ (`subir-`/`bajar-`). La fila de Inicio no tiene asa ni clase `movible`. Mientras se arrastra, `.fantasma` con opacidad .4.

- [ ] **Step 1: Tests:**

```csharp
// ReordenarTests
Mover_HaciaAbajo()            // [a,b,c,d], 0→2 → [b,c,a,d]
Mover_HaciaArriba()           // [a,b,c,d], 3→1 → [a,d,b,c]
Mover_MismoLugar_SinCambios() // 1→1 → igual
Mover_FueraDeRango_SinCambios()
// SeccionPestanasTests (JSInterop.SetupModule("./js/acordate-ordenar.js") con activar/desactivar SetVoidResult)
Activa_ElArrastre()                     // al dibujar se invocó "activar"
Movido_GuardaElOrden()                  // InvokeAsync(() => cut.Instance.MovidoAsync(0, 2)) → Cfg.Actual.OrdenPestanas: Inicio primero y la primera movible en la tercera posición movible
Movido_MismoLugar_NoGuarda()            // MovidoAsync(1,1) → OrdenPestanas sin cambios
Inicio_NoTieneAsa()                     // FindAll("[data-test=asa-inicio]") vacío
Teclado_FlechaAbajo_Mueve()             // KeyDown ArrowDown sobre asa de la primera movible → baja una
Teclado_EnElBorde_NoHaceNada()          // ArrowUp sobre la primera movible → sin cambios
```
(Los tests existentes de `subir-`/`bajar-` se reescriben con el teclado sobre el asa.)

- [ ] **Step 2:** `t.sh "Reordenar|SeccionPestanas"` → fallan.
- [ ] **Step 3:** Bajar `Sortable.min.js` 1.15.7 y su `LICENSE` (con permiso de Matías), escribir el módulo e implementar.
- [ ] **Step 4:** `t.sh` (suite completa) → pasa.
- [ ] **Step 5: Commit** `feat: ordenar pestañas arrastrando (SortableJS, a demanda)`.

### Task 5: Animaciones

**Files:**
- Modify: `src/Acordate/wwwroot/css/acordate.css`, `src/Acordate/Layout/MainLayout.razor`, `src/Acordate/Components/PanelAvisos.razor.css`
- Create: `src/Acordate/Services/RutaPagina.cs`
- Test: `tests/Acordate.Tests/Services/RutaPaginaTests.cs`

**Interfaces:**
- `static class RutaPagina { static string Clave(string rutaRelativa) }` — saca `?…` y `#…` y la barra final: `"hoy?v=3"` → `"hoy"`, `"notas#x"` → `"notas"`, `""` → `""`.
- `MainLayout`: `@Body` va dentro de `<div class="pagina" @key="_ruta">`; `_ruta = RutaPagina.Clave(Nav.ToBaseRelativePath(Nav.Uri))`, actualizada en `LocationChanged` (desuscribir en `Dispose`).

CSS en `acordate.css`:
- `.pagina { animation: ac-entrar-pagina .18s ease-out; }` (opacidad 0 → 1 y 4 px hacia arriba).
- `.mud-dialog { animation: ac-entrar-dialogo .2s ease-out; }` (opacidad 0 → 1 y escala .96 → 1).
- `@media (hover: hover) { .ac-card { transition: transform .15s ease, box-shadow .15s ease; } .ac-card:hover { transform: translateY(-1px); box-shadow: 0 4px 12px rgba(0,0,0,.18); } }` (solo las que son clickeables: `.ac-card[role=button], .ac-card[data-rutina], .ac-card[data-rutina-hoy], a.ac-card` y las cards de recordatorio que tengan `@onclick`; el constructor elige la lista exacta).
- Avisos (`PanelAvisos`): cada aviso entra con `ac-entrar` .15s.
- Global: `@media (prefers-reduced-motion: reduce) { *, *::before, *::after { animation-duration: .01ms !important; animation-iteration-count: 1 !important; transition-duration: .01ms !important; } }`.

Ruling previo: el spec pide que una fila que «desaparece de la lista» al completarse se vaya con fundido. Ninguna lista de la app saca una fila al tildarla (las rutinas y los ítems quedan tachados en su lugar), así que no hay animación de salida que agregar. El tachado con transición cubre la sensación de «hecho».

- [ ] **Step 1: Tests** `RutaPaginaTests`: `SinConsulta()`, `SinAncla()`, `SinBarraFinal()`, `Vacia()`.
- [ ] **Step 2:** `t.sh RutaPagina` → falla.
- [ ] **Step 3:** Implementar `RutaPagina`, el `@key` en `MainLayout` y el CSS.
- [ ] **Step 4:** `t.sh` (suite completa) → pasa.
- [ ] **Step 5: Commit** `feat: animaciones cortas (páginas, diálogos, tarjetas, avisos)`.

### Task 6: Probar en el navegador

- [ ] Preview «acordate» en http://127.0.0.1:5278 a 1400 px y 375 px:
  - checks redondos en Hoy/Inicio, Recordatorios → Rutinas y la checklist al ver y editar;
  - abrir un recordatorio: ✏️ ⋮ ✕ arriba y sin pie; Editar, Guardar como plantilla, Borrar → Deshacer;
  - Configuración: versión debajo de las categorías;
  - Pestañas: arrastrar con el mouse y con el «≡»; la barra lateral cambia de orden; Inicio fijo; flechas del teclado;
  - animaciones: cambiar de pestaña, abrir un diálogo, hover en tarjetas.
- [ ] Capturas para Matías. Commit de ajustes de CSS si hacen falta (`fix: …`).
