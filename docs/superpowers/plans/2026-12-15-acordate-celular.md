# Acordate en el celular — plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** que la app se use cómoda desde el celular (debajo de 700 px) sin cambiar nada en la compu.

**Architecture:** un servicio `IPantalla` le avisa a C# si la pantalla es de celular (vía `matchMedia` en JS) para lo que
necesita otro markup (barra inferior, Configuración en dos pasos, 3 días, grilla compacta). Todo lo demás es CSS con
`@media (max-width: 700px)`.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9, bUnit + xUnit.

**Spec:** `docs/superpowers/specs/2026-12-15-acordate-celular-design.md`

## Global Constraints

- Corte: **700 px**. Una sola constante: `Pantalla.AnchoCelular = 700` en C#, y `700px` en las media queries.
- Por encima de 700 px el markup y el CSS quedan como hoy: los tests actuales (1162) no cambian salvo para registrar el fake.
- Barra inferior: **Inicio · Recordatorios · ＋ · Notas · Más**; botones de 44 px de alto como mínimo; `env(safe-area-inset-bottom)`.
- «Más»: Calendario, Hoy, Etiquetas (las que no estén ocultas en Configuración → Pestañas), Buscar y Configuración siempre.
- Campos de texto: `font-size: 16px` como mínimo en celular.
- Pantalla de carga: «Cargando Acordate…», con los colores de la app, en compu y celular.
- Textos en castellano rioplatense; `data-test` en todo lo que se prueba.
- Comando de tests: `timeout 560 .superpowers/sdd/t.sh [filtro]`; resultado en `.superpowers/sdd/ultimo-test.log`.

## Review Focus

1. Girar el teléfono o achicar la ventana de la compu cruzando 700 px: la app tiene que cambiar de forma sin recargar
   (barra, Configuración, 3/7 días). Test: `Pantalla_AlCambiar_ElLayoutCambiaDeBarra` (Task 2).
2. Estar en Configuración → una sección en celular y agrandar la ventana: tiene que verse la lista y la sección juntas,
   sin el «‹ Configuración». Test: `Configuracion_AlPasarACompu_MuestraListaYSeccion` (Task 3).
3. Una pestaña oculta en Configuración → Pestañas no aparece ni en la barra inferior ni en «Más» (Inicio,
   Recordatorios y Notas siempre van en la barra). Test: `Mas_NoMuestraPestanasOcultas` (Task 2).
4. Diálogo a pantalla completa con el teclado del iPhone abierto: los botones Guardar/Cancelar quedan visibles
   (el contenido scrollea, la botonera no). Se revisa a mano en Task 4.
5. En la grilla compacta, un día con muchos recordatorios no desborda la celda (máximo 3 puntos + «+»).
   Test: `Compacta_ConMuchos_MuestraTresPuntosYMas` (Task 6).

---

### Task 1: Servicio de pantalla

**Files:**
- Create: `src/Acordate/Services/Pantalla.cs` (`IPantalla`, `PantallaJs`)
- Modify: `src/Acordate/wwwroot/js/acordate-util.js` (función `observarAncho`), `src/Acordate/Program.cs`
- Create: `tests/Acordate.Tests/Fakes/PantallaFija.cs`
- Modify: `tests/Acordate.Tests/MudBunitContext.cs` (registra `PantallaFija` de compu si el test no registró otra)
- Test: `tests/Acordate.Tests/Services/PantallaTests.cs`

**Interfaces:**
- Produces:
  - `public interface IPantalla { bool EsCelular { get; } event Action? Cambio; Task InicializarAsync(); }`
  - `public static class Pantalla { public const int AnchoCelular = 700; }`
  - `PantallaJs(IJSRuntime js) : IPantalla, IAsyncDisposable` con `[JSInvokable] public void AlCambiarAncho(bool esCelular)`.
  - JS: `window.acordateUtil.observarAncho(dotnet, px)` → llama `AlCambiarAncho` al arrancar y en cada cambio de
    `matchMedia('(max-width: ' + px + 'px)')`.
  - Fake: `PantallaFija(bool esCelular = false)` con `void Cambiar(bool esCelular)` que dispara `Cambio`.

- [ ] Test RED: `PantallaJs_AlCambiarAncho_ActualizaYAvisa` — `AlCambiarAncho(true)` deja `EsCelular == true` y dispara `Cambio` una vez; repetir el mismo valor no vuelve a avisar.
- [ ] Implementar; registrar `IPantalla` en `Program.cs` como singleton e inicializarlo junto a los otros servicios antes de `RunAsync`.
- [ ] Suite completa verde. Commit `feat(celular): la app sabe si la pantalla es de celular`.

### Task 2: Barra inferior y layout

**Files:**
- Create: `src/Acordate/Layout/BarraInferior.razor` + `.razor.css`
- Modify: `src/Acordate/Layout/MainLayout.razor` + `.razor.css`, `src/Acordate/Layout/NavItems.cs`, `src/Acordate/wwwroot/index.html` (`viewport-fit=cover`)
- Test: `tests/Acordate.Tests/Layout/BarraInferiorTests.cs`, `tests/Acordate.Tests/Layout/MainLayoutTests.cs` (o el archivo de layout existente)

**Interfaces:**
- Consumes: `IPantalla` (Task 1).
- Produces: `NavItems.EnBarraInferior` = claves `inicio`, `recordatorios`, `notas`; `NavItems.EnMas(Configuracion c)` → las visibles que no están en la barra, en el orden elegido.
- Markup: `nav.barra-inferior[aria-label="Navegación"]` con `a[data-test=barra-inicio|barra-recordatorios|barra-notas]`, `button[data-test=barra-nuevo]`, `button[data-test=barra-mas][aria-expanded]`; hoja `div[data-test=hoja-mas]` con `a[data-test=mas-{clave}]`, `button[data-test=mas-buscar]`, `a[data-test=mas-configuracion]`.
- En celular MainLayout no dibuja `<Sidebar />` sino `<BarraInferior />`, y `main.contenido` lleva la clase `celular` (sin margen izquierdo, padding 12px, padding-bottom para la barra + safe area).

- [ ] Tests RED:
  - `Barra_MuestraInicioRecordatoriosNuevoNotasMas` (orden exacto de los 5).
  - `Nuevo_AbreLaCargaRapida` (aparece el diálogo «Carga rápida»).
  - `Mas_ListaCalendarioHoyEtiquetasBuscarYConfiguracion`.
  - `Mas_NoMuestraPestanasOcultas` (ocultar `hoy` → no está `mas-hoy`).
  - `Mas_MarcadoCuandoLaPaginaEstaAdentro` (navegar a `calendario` → `barra-mas` con clase `activa`).
  - `Mas_ElegirAlgo_CierraLaHoja`.
  - `Pantalla_AlCambiar_ElLayoutCambiaDeBarra` (MainLayout con `PantallaFija`: compu → `nav.sidebar`; `Cambiar(true)` → `nav.barra-inferior` y no `nav.sidebar`).
- [ ] Implementar. La hoja se cierra tocando afuera, con Escape o al elegir algo.
- [ ] Suite verde. Commit `feat(celular): barra de abajo con Inicio, Recordatorios, ＋, Notas y Más`.

### Task 3: Configuración en dos pasos

**Files:** Modify `src/Acordate/Pages/Configuracion.razor` + `.razor.css`; Test `tests/Acordate.Tests/Pages/ConfiguracionTests.cs` (existente).

**Interfaces:** Consumes `IPantalla`. En celular: estado `_enSeccion` (falso al entrar). Lista sola mientras `!_enSeccion`; al tocar una categoría, solo la sección con `button[data-test=volver-config]` «‹ Configuración» arriba. En compu, todo como hoy.

- [ ] Tests RED: `Celular_MuestraSoloLaLista`, `Celular_TocarCategoria_MuestraLaSeccionYVolver`, `Celular_Volver_MuestraLaLista`, `Configuracion_AlPasarACompu_MuestraListaYSeccion`.
- [ ] Implementar; en celular la lista va a lo ancho (CSS).
- [ ] Suite verde. Commit `feat(celular): Configuración se recorre lista → sección`.

### Task 4: Diálogos, campos y pantalla de carga (CSS/HTML)

**Files:** Modify `src/Acordate/wwwroot/css/acordate.css`, `src/Acordate/wwwroot/index.html`.

- [ ] En `@media (max-width: 700px)`: `.mud-dialog` a pantalla completa (`100vw` × `100dvh`, sin bordes redondeados), contenido con scroll y botonera fija abajo; `input, textarea, select, .ql-editor { font-size: 16px }`.
- [ ] Pantalla de carga: reemplazar el círculo «Loading» por el logo + «Cargando Acordate…» con el fondo y los colores de la app (claro/oscuro según `prefers-color-scheme`); mantener el porcentaje de Blazor (`--blazor-load-percentage`) como barrita.
- [ ] Sin test automático (solo CSS/HTML): se verifica en el navegador en Task 7. Commit `feat(celular): diálogos a pantalla completa y pantalla de carga en castellano`.

### Task 5: Semana de 3 días en celular

**Files:** Modify `src/Acordate/Pages/Inicio.razor`, `src/Acordate/Pages/Calendario.razor`; Test `tests/Acordate.Tests/Pages/InicioTests.cs`, `CalendarioTests.cs`.

**Interfaces:** Consumes `IPantalla`, `VistaSemana.Dias`. En celular: `Dias = 3`, desde hoy; botones `dias-anteriores` / `dias-siguientes` mueven de a 3 días. En Calendario, la vista Semana en celular también muestra 3 días desde el día ancla, y ‹ › mueven de a 3.

- [ ] Tests RED: `Inicio_Celular_MuestraTresDiasDesdeHoy` (3 `.cabecera-dia`, la primera es hoy), `Inicio_Celular_Siguientes_AvanzaTresDias`, `Calendario_Celular_SemanaDeTresDias`, y que en compu siguen 7.
- [ ] Implementar. Suite verde. Commit `feat(celular): la semana se ve de a tres días`.

### Task 6: Grilla del mes compacta y pantallas a una columna

**Files:** Modify `src/Acordate/Components/Calendario/GrillaMes.razor` + `.razor.css`, `Pages/Inicio.razor`, `Pages/Calendario.razor` + `.razor.css`, `Components/Recordatorios/Tablero.razor.css`, `Pages/Notas.razor.css`; Test `tests/Acordate.Tests/Components/GrillaMesTests.cs` (o el existente).

**Interfaces:** `GrillaMes [Parameter] bool Compacta`. Compacta: cada celda muestra el número y hasta 3 `span.punto` (color por importancia; eventos externos en gris) y `span.mas-puntos` «+» si hay más; tocar la celda llama `AlVerMas(dia)` (no `AlCrear`); sin arrastre. Inicio y Calendario pasan `Compacta="Pantalla.EsCelular"`.

- [ ] Tests RED: `Compacta_MuestraPuntosEnVezDeTitulos`, `Compacta_ConMuchos_MuestraTresPuntosYMas`, `Compacta_TocarDia_VeElDia` (dispara `AlVerMas`, no `AlCrear`).
- [ ] Implementar. CSS en celular: controles del Calendario en dos renglones; columnas del tablero una debajo de otra; Notas a una columna.
- [ ] Suite verde. Commit `feat(celular): mes compacto con puntos y pantallas a una columna`.

### Task 7: Revisión en el navegador y revisión de código

- [ ] Navegador a 375×812 (modo móvil) y a 1280: Inicio, Recordatorios, Calendario, Notas, Etiquetas, Hoy, Configuración (lista → sección → volver), un diálogo con el teclado; cruzar los 700 px con la página abierta.
- [ ] Revisión de toda la rama por un revisor aparte (opus); arreglar Críticos/Importantes con test.
- [ ] Informar en castellano y preguntar «Merge a main».
