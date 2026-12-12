# Tags (etiquetas) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Tags con color para recordatorios y notas: se ponen en los diálogos o con `#tag`, se ven como chips, filtran Recordatorios y Notas, y tienen su propia pestaña y su sección en Configuración.

**Architecture:** La lista de tags vive en `Configuracion.Etiquetas`; recordatorios y notas guardan ids. `EtiquetasService` crea, busca, renombra, colorea y borra. Dos componentes de UI (`ChipEtiqueta`, `SelectorEtiquetas`) se reusan en diálogos, cards, filtros y la pestaña.

**Tech Stack:** Blazor WASM, MudBlazor 9, xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-11-acordate-tags-design.md`

## Global Constraints

- Nombres sin distinguir mayúsculas ni tildes (usar `Texto.Contiene`/la misma normalización de `Services/Texto.cs`); se guarda el nombre como se escribió la primera vez, recortado. Nombre vacío o de más de 30 caracteres: no se acepta.
- Paleta de 8 claves: `rojo, naranja, amarillo, verde, turquesa, azul, violeta, gris`, con variables CSS `--ac-tag-<clave>` legibles en claro y oscuro. El color nuevo es el primero de la paleta que menos se usa.
- Ids de tags que no existen se ignoran al mostrar y al filtrar.
- Textos en español rioplatense. Sin dependencias nuevas.

## Review Focus

1. «#Facultad» cuando ya existe «facultad» → usa el mismo tag, no crea otro → test `ObtenerOCrear_SinDistinguirMayusculasNiTildes` (Tarea 1).
2. Borrar un tag lo saca de recordatorios y notas, y la UI no rompe con ids viejos → tests `Borrar_LoSacaDeTodo`, `Card_IgnoraIdsQueNoExisten` (Tareas 1 y 4).
3. «precio #2» o «C#» no son tags; «#facultad» al final o al principio sí → test `Etiquetas_SoloPalabrasConNumeral` (Tarea 2).
4. Tocar un chip en una card no abre la card → test `Chip_EnCard_NoAbreLaCard` (Tarea 4).
5. Renombrar a un nombre que ya existe no se acepta y no cambia nada → test `Renombrar_NombreRepetido_NoCambia` (Tarea 1).

---

### Task 1: Modelo y servicio

**Files:**
- Create: `src/Acordate/Models/Etiqueta.cs`, `src/Acordate/Services/EtiquetasService.cs`
- Modify: `src/Acordate/Models/Configuracion.cs`, `src/Acordate/Models/Recordatorio.cs`, `src/Acordate/Models/Nota.cs`, `src/Acordate/Program.cs` (registrar el servicio), `src/Acordate/Services/BackupService.cs` (normalizar listas null)
- Test: `tests/Acordate.Tests/Services/EtiquetasServiceTests.cs`

**Interfaces — Produces:**
- `record Etiqueta(Guid Id, string Nombre, string Color)`; `Configuracion.Etiquetas : IReadOnlyList<Etiqueta>` (default `[]`).
- `Recordatorio.Etiquetas : List<Guid>` y `Nota.Etiquetas : List<Guid>` (default `[]`).
- `EtiquetasService(ConfiguracionService cfg, IRepositorio<Recordatorio> recordatorios, IRepositorio<Nota> notas, RecordatoriosService svcRecordatorios, NotasService svcNotas)`:
  - `IReadOnlyList<Etiqueta> Todas` (alfabéticas), `Etiqueta? Obtener(Guid id)`, `Etiqueta? Buscar(string nombre)`, `IReadOnlyList<Etiqueta> Sugerir(string texto, IEnumerable<Guid> excluir)` (las que contienen el texto, hasta 8).
  - `Task<Etiqueta?> ObtenerOCrearAsync(string nombre)` (null si el nombre no es válido).
  - `Task<bool> RenombrarAsync(Guid id, string nombre)`, `Task CambiarColorAsync(Guid id, string color)`, `Task BorrarAsync(Guid id)` (lo saca de todos los recordatorios y notas, y avisa `Cambio` de esos servicios).
  - `Task<int> ContarUsosAsync(Guid id)`.
  - `static IReadOnlyList<string> Paleta`.
  - `event Action? Cambio` (= cambio de la configuración).

- [ ] **Step 1: Failing tests** — `ObtenerOCrear_CreaConColorDeLaPaleta`, `ObtenerOCrear_SinDistinguirMayusculasNiTildes`, `ObtenerOCrear_NombreInvalido_Null` (vacío, 31 caracteres), `ColorNuevo_ElMenosUsado`, `Renombrar_Cambia`, `Renombrar_NombreRepetido_NoCambia`, `Borrar_LoSacaDeTodo`, `Sugerir_ContieneYExcluye`, `ContarUsos`.
- [ ] **Step 2: Run** — `dotnet test Acordate.slnx --filter "FullyQualifiedName~EtiquetasService"` → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Commit** — `feat: modelo y servicio de etiquetas`

### Task 2: `#tag` en la carga rápida

**Files:**
- Modify: `src/Acordate/Services/CargaRapida.cs`, `src/Acordate/Services/RecordatoriosService.cs`, `src/Acordate/Components/Recordatorios/CargaRapidaDialogo.razor`, `src/Acordate/Components/Recordatorios/Tablero.razor`, `src/Acordate/Components/Recordatorios/AbrirRecordatorio.cs`, `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (parámetro `EtiquetasIniciales : IReadOnlyList<Guid>?`)
- Test: `tests/Acordate.Tests/Services/InterpreteRapidoTests.cs`, `tests/Acordate.Tests/Components/CargaRapidaTests.cs`, `tests/Acordate.Tests/Components/TableroTests.cs`

**Interfaces:**
- `CargaRapida.Etiquetas : IReadOnlyList<string>` (init, default `[]`): palabras con `#` adelante, precedidas por inicio o espacio, de letras/dígitos/`_`/`-` (con tildes), con al menos una letra. Se quitan del título.
- `RecordatoriosService.CrearDesdeCargaAsync(CargaRapida carga, EstadoTablero columna = Pendiente, IReadOnlyList<Guid>? etiquetas = null)`.
- La carga rápida y «+ Agregar» resuelven los nombres con `EtiquetasService.ObtenerOCrearAsync` antes de crear. La vista previa muestra los tags como chips. «Más opciones → Nuevo recordatorio/evento» los pasa como `EtiquetasIniciales`.

- [ ] **Step 1: Failing tests** — `Etiquetas_SoloPalabrasConNumeral` («#facultad examen» → [facultad], título «Examen»; «examen #Facu #2do-año» → [Facu, 2do-año]; «precio #2», «C#», «a#b» → []), `CargaRapida_ConTag_CreaYLoAsigna`, `CargaRapida_MasOpciones_PasaLosTags`, `Agregar_ConTag_LoAsigna`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Commit** — `feat: #etiquetas en la carga rápida`

### Task 3: Selector y chips en los diálogos

**Files:**
- Create: `src/Acordate/Components/Etiquetas/ChipEtiqueta.razor` (+ `.css`), `src/Acordate/Components/Etiquetas/SelectorEtiquetas.razor` (+ `.css`)
- Modify: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor`, `src/Acordate/Components/Notas/EditorNota.razor`, `src/Acordate/wwwroot/css/acordate.css` (variables `--ac-tag-*`)
- Test: `tests/Acordate.Tests/Components/SelectorEtiquetasTests.cs`, `DialogoRecordatorioTests.cs`, `NotasTests.cs`

**Interfaces:**
- `ChipEtiqueta`: `[Parameter] Etiqueta Etiqueta`, `[Parameter] bool Quitable`, `EventCallback AlQuitar`, `EventCallback AlTocar`; `data-test="chip-{Nombre}"`; el click hace `stopPropagation`.
- `SelectorEtiquetas`: `[Parameter] IReadOnlyList<Guid> Seleccionadas` + `SeleccionadasChanged`. Botón «+ Etiqueta» (`data-test="agregar-etiqueta"`) que muestra un input (`data-test="nueva-etiqueta"`) con sugerencias (`data-test="sugerencia-etiqueta"`); Enter o click agrega (creando si hace falta); Escape cierra el input sin cerrar el diálogo (`stopPropagation`).
- Diálogo de recordatorio: el selector va debajo de Importancia, fuera de las secciones; guarda en `_r.Etiquetas`. Editor de nota: debajo del título; un cambio llama al guardado diferido.

- [ ] **Step 1: Failing tests** — selector: `Agregar_Existente`, `Agregar_Nueva_LaCrea`, `Quitar`, `Sugiere_SinLasYaPuestas`. Diálogo: `Dialogo_GuardaEtiquetas`, `Dialogo_EtiquetasIniciales`. Nota: `Nota_GuardaEtiquetas`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.** Registrar `EtiquetasService` en los fixtures de tests que abren estos diálogos.
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Commit** — `feat: poner etiquetas en recordatorios y notas`

### Task 4: Chips en cards y filtros

**Files:**
- Modify: `src/Acordate/Components/Recordatorios/CardRecordatorio.razor` (+ `.css`), `src/Acordate/Components/Notas/TarjetaNota.razor` (+ `.css`), `src/Acordate/Pages/Recordatorios.razor`, `src/Acordate/Components/Recordatorios/Tablero.razor`, `src/Acordate/Components/Recordatorios/ListaRutinas.razor`, `src/Acordate/Pages/Notas.razor`
- Test: `tests/Acordate.Tests/Components/` (cards, tablero, notas)

**Interfaces:**
- Cards y tarjetas: hasta 3 chips + «+N» (`data-test="mas-etiquetas"`); tocar un chip navega a `etiquetas?id={id}`.
- Filtro: `<select data-test="filtro-etiqueta">` con «Todas» y los tags; `Tablero` y `ListaRutinas` reciben `[Parameter] Guid? Etiqueta`.

- [ ] **Step 1: Failing tests** — `Card_MuestraHastaTresChips`, `Card_IgnoraIdsQueNoExisten`, `Chip_EnCard_NoAbreLaCard` (navega y `AlClick` no se llama), `Tarjeta_MuestraChips`, `Recordatorios_FiltroEtiqueta_FiltraTableroYRutinas`, `Notas_FiltroEtiqueta`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Commit** — `feat: chips de etiquetas y filtro en recordatorios y notas`

### Task 5: Pestaña Etiquetas

**Files:**
- Create: `src/Acordate/Pages/Etiquetas.razor` (+ `.css`)
- Modify: `src/Acordate/Layout/NavItems.cs` (quinto ítem, tecla «5», ícono `Label`), `src/Acordate/Services/Atajos.cs`, `src/Acordate/wwwroot/js/acordate-atajos.js` (tecla 5)
- Test: `tests/Acordate.Tests/Pages/EtiquetasPageTests.cs`, `SidebarTests.cs`, `AtajosTests.cs`

**Interfaces:**
- `/etiquetas` con `[SupplyParameterFromQuery] Guid? Id`. Chips `data-test="elegir-{Nombre}"` con su cantidad; elegir uno navega a `etiquetas?id=`. Secciones `data-test="seccion-calendario"`, `seccion-recordatorios`, `seccion-notas`. Calendario con `GrillaMes` y el selector 2 semanas / Mes de Inicio (solo recordatorios con el tag, sin eventos de Google). Recordatorios activos (no archivados) con `CardRecordatorio`; notas con `TarjetaNota`.

- [ ] **Step 1: Failing tests** — `SinEtiquetas_Explica`, `Elegir_MuestraSoloLoDelTag` (un recordatorio y una nota con el tag, otros sin), `Archivados_NoAparecen`, `Sidebar_TieneEtiquetas`, `Atajo5_AbreEtiquetas`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Browser check** (reiniciar el servidor): crear «#facultad examen el viernes», ponerle «Facultad» a una nota, tocar el chip, ver la pestaña con calendario, recordatorio y nota; filtros; modo oscuro; sin errores.
- [ ] **Step 6: Commit** — `feat: pestaña Etiquetas`

### Task 6: Configuración → Etiquetas

**Files:**
- Create: `src/Acordate/Components/Configuracion/SeccionEtiquetas.razor` (+ `.css`)
- Modify: `src/Acordate/Pages/Configuracion.razor` (categoría `etiquetas` después de `diseno`), `docs/diseno.md` (§13 y una sección corta de tags), `docs/mejoras.md` (tags hecho)
- Test: `tests/Acordate.Tests/Pages/ConfiguracionPageTests.cs` (agregar)

- [ ] **Step 1: Failing tests** — `MuestraLasSieteCategoriasEnOrden` (actualizar el de seis), `Etiquetas_CambiarColor`, `Etiquetas_Renombrar`, `Etiquetas_RenombrarRepetido_MuestraError`, `Etiquetas_Borrar_PideConfirmacion`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Update docs.**
- [ ] **Step 6: Commit** — `feat: administrar etiquetas en Configuración`
