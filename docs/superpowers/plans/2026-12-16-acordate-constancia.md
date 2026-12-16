# Constancia de rutinas Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A "Constancia" tab with a year of dots and statistics per routine, a "Rachas" card on Inicio, a rule history so that changing a routine's repetition doesn't rewrite the past, and the Drive file size in Configuración → Cuenta.

**Architecture:**
- A routine keeps its old repetition rules as dated segments (`ReglasAnteriores`). `Recurrencia.OcurreEn` evaluates each past day with the rule in force that day.
- A pure `Constancia` service computes days and statistics from `DiasCompletados` plus that history. Nothing derived is stored.
- The UI is three components: an SVG year grid, a card, and a detail dialog. A page and an Inicio panel use them.

**Tech Stack:** Blazor WebAssembly .NET 10, MudBlazor 9.15, xUnit + bUnit (`MudBunitContext`), IndexedDB.

**Spec:** `docs/superpowers/specs/2026-12-16-acordate-constancia-design.md`

## Global Constraints

- UI copy is in Spanish (rioplatense). Code identifiers are in Spanish, like the rest of the codebase.
- Mobile breakpoint: `Pantalla.AnchoCelular = 700`, `IPantalla.EsCelular`, CSS `@media (max-width: 700px)`.
- Nothing derived is stored. The only new persisted fields are `Recordatorio.ReglasAnteriores` and `Recordatorio.RachaEnInicio`.
- `ArchivoSync.VersionActual` goes from 1 to 2. `Backup.VersionActual` stays 1.
- New fields are local only: excluded in `RecordatoriosService.SoloCambioLoLocal`, and never sent to Google.
- Colors come from `--ac-*` variables and must work in light and dark themes.
- Test command: `timeout 560 .superpowers/sdd/t.sh [filter]`. The full suite must stay green; it is 1188 tests at the start.

## Review Focus

1. **Routine created today, or with no due day yet in the period:** percentages show «—», never `0 %` or `NaN`, and the weekly average doesn't divide by zero. Test: `Estadisticas_SinDiasQueTocaban_PorcentajeNull` (Task 2).
2. **Two repetition changes on the same day:** only one segment is added, and the past keeps the first rule. Test: `Guardar_DosCambiosElMismoDia_UnSoloTramo` (Task 1).
3. **Weekly routine with no fixed days, whose start date changes:** past days keep the old weekday. Test: `OcurreEn_SemanalSinDias_TramoUsaSuAncla` (Task 1).
4. **First day of the week set to Sunday:** the grid rows start on Sunday. Test: `Grilla_PrimerDiaDomingo_FilasEmpiezanEnDomingo` (Task 3).
5. **Drive file at version 1 written by the old app:** it is still read and merged. Test: `Sincronizar_ArchivoVersion1_SeLeeYJunta` (Task 6).

---

### Task 1: Fixed rule history

**Files:**
- Create: `src/Acordate/Models/TramoRepeticion.cs`
- Modify: `src/Acordate/Models/Recordatorio.cs`, `src/Acordate/Services/Recurrencia.cs`, `src/Acordate/Services/Rachas.cs`, `src/Acordate/Services/RecordatoriosService.cs` (`GuardarAsync`, `SoloCambioLoLocal`), `src/Acordate/Models/ArchivoSync.cs`
- Test: `tests/Acordate.Tests/Services/RecurrenciaTests.cs`, `RachasTests.cs`, `RecordatoriosServiceTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record TramoRepeticion(Repeticion? Repeticion, DateOnly? Fecha, DateOnly Hasta);`
  - `Recordatorio.ReglasAnteriores : List<TramoRepeticion>`, `[]` by default. Kept sorted by `Hasta` ascending.
  - `Recurrencia.InicioHistorico(Recordatorio r) : DateOnly`: the oldest anchor among the segments and the current one. A missing `Fecha` falls back to `DateOnly.FromDateTime(r.CreadoEn)`.
  - `Recurrencia.OcurreEn(r, dia)` uses the first segment with `dia <= Hasta`, evaluated with that segment's `Repeticion` and `Fecha`. Without a matching segment it behaves exactly as today.

- [ ] **Step 1: Write the failing tests**

In `RecurrenciaTests`:
- `OcurreEn_ConTramo_ElPasadoUsaLaReglaVieja`: the rule was Mon–Fri `Hasta` 2026-12-14 and is daily now. 2026-12-13 (a Sunday) → false; 2026-12-20 (a Sunday) → true.
- `OcurreEn_SemanalSinDias_TramoUsaSuAncla`: weekly with no days, old `Fecha` 2026-12-01 (Tuesday) `Hasta` 2026-12-14, current `Fecha` 2026-12-17 (Thursday). 2026-12-08 → true; 2026-12-10 → false; 2026-12-24 → true.
- `InicioHistorico_EsLaAnclaMasVieja`: segment `Fecha` 2026-11-01, current 2026-12-17 → 2026-11-01.

In `RachasTests`:
- `Racha_InicioCorridoParaAdelante_NoCortaLaHistoria`: daily, done 2026-12-09 to 2026-12-12 under a segment with `Fecha` 2026-11-01 `Hasta` 2026-12-11. The current `Fecha` is 2026-12-12. `Calcular(...).Actual == 4`.

In `RecordatoriosServiceTests`:
- `Guardar_CambioDeRepeticion_AgregaTramoHastaAyer`: today is 2026-12-16. A routine changes from Mon–Fri to daily → one segment `(Mon–Fri, oldFecha, 2026-12-15)`.
- `Guardar_DosCambiosElMismoDia_UnSoloTramo`: a second change the same day leaves the count at 1, with the first rule kept.
- `Guardar_SinRepeticionAntes_NoAgregaTramo`
- `Guardar_NoRutina_NoAgregaTramo`
- `Guardar_SoloCambiaReglasAnteriores_NoTocaActualizadoEn`

- [ ] **Step 2: Run, expect a FAIL** (`ReglasAnteriores` / `InicioHistorico` not defined)

Run: `timeout 560 .superpowers/sdd/t.sh "FullyQualifiedName~RecurrenciaTests|FullyQualifiedName~RachasTests|FullyQualifiedName~RecordatoriosServiceTests"`

- [ ] **Step 3: Implement**
  - Add the model and the field.
  - `OcurreEn`: the segment lookup sits before the current-rule branch. A segment whose `Repeticion` is null behaves like a one-off on its `Fecha`.
  - `Rachas`: `Inicio(r)` becomes `Recurrencia.InicioHistorico(r)` (all three methods).
  - `GuardarAsync`, for `Tipo == Rutina` with `anterior?.Tipo == Rutina`:
    - when `Repeticion` (compare by serialized JSON; it's a record holding a list) or `Fecha` differs;
    - and `anterior.Repeticion is not null`;
    - and no segment has `Hasta >= ayer`;
    - append `new(anterior.Repeticion, anterior.Fecha, ayer)`, where `ayer` comes from `tiempo` in local time, like `MarcarRutinaAsync`.
  - `SoloCambioLoLocal`: also copy `ReglasAnteriores` from `anterior`.
  - `ArchivoSync.VersionActual = 2`.

- [ ] **Step 4: Run the filter and then the full suite, expect PASS**

- [ ] **Step 5: Commit** `feat(constancia): la historia de las reglas queda fija`

### Task 2: Constancia statistics

**Files:**
- Create: `src/Acordate/Services/Constancia.cs`
- Modify: `src/Acordate/Services/Rachas.cs` (add `AntesDeEmpezar` to `EstadoDiaRacha`; `UltimasSemanas` keeps its mapping)
- Test: `tests/Acordate.Tests/Services/ConstanciaTests.cs`

**Interfaces:**
- Consumes: `Recurrencia.OcurreEn`, `Recurrencia.InicioHistorico`, `Rachas.Calcular` (Task 1).
- Produces:
  - `public sealed record PeriodoConstancia(DateOnly Desde, DateOnly Hasta, string Nombre);`
  - `Constancia.UltimosDoceMeses(DateOnly hoy)` → `(hoy.AddYears(-1).AddDays(1), hoy, "Últimos 12 meses")`.
  - `Constancia.Anio(int anio)` → Jan 1 to Dec 31, `Nombre = anio.ToString()`.
  - `Constancia.Periodos(Recordatorio r, DateOnly hoy) : IReadOnlyList<PeriodoConstancia>`: the last 12 months first, then each calendar year from `hoy.Year - 1` down to `InicioHistorico(r).Year`.
  - `Constancia.Dias(Recordatorio r, PeriodoConstancia p, DateOnly hoy) : IReadOnlyList<(DateOnly Dia, EstadoDiaRacha Estado)>`, one per day of the period. Before `InicioHistorico` → `AntesDeEmpezar`. After `hoy` → `Futuro`. The rest maps like `UltimasSemanas`.
  - `public sealed record MesDestacado(int Anio, int Mes, int Porcentaje);`
  - `public sealed record EstadisticasConstancia(int Hechas, int Tocaban, int? Porcentaje, int HechasTotal, MesDestacado? MejorMes, double? PromedioSemanal, IReadOnlyList<(DayOfWeek Dia, int? Porcentaje)> PorDiaSemana, DateOnly Desde);`
  - `Constancia.Estadisticas(Recordatorio r, PeriodoConstancia p, DateOnly hoy, DayOfWeek primerDia)`
- Rules:
  - Today not yet done counts in neither `Hechas` nor `Tocaban`, like `Rachas.Resumen`.
  - `MejorMes`: within the period, the months with `Tocaban >= 4`. Highest percentage wins; a tie goes to the most recent month. Null if none qualifies.
  - `PromedioSemanal = Hechas * 7.0 / días`, where días counts from `max(Desde, InicioHistorico)` to `min(Hasta, hoy)`. Null when días is 0.
  - `PorDiaSemana`: seven entries, starting at `primerDia`.
  - `HechasTotal` counts every day in `DiasCompletados`.
  - `Desde = InicioHistorico`.

- [ ] **Step 1: Write the failing tests** (today is 2026-12-16)
  - `Periodos_EmpiezaPorUltimos12MesesYSigueConAniosConDatos`: start 2025-03-01 → names `["Últimos 12 meses", "2025"]`.
  - `Dias_AntesDeEmpezarYFuturo`: period 2026, start 2026-12-10. 2026-12-09 → `AntesDeEmpezar`; 2026-12-17 → `Futuro`; the count is 365.
  - `Estadisticas_PorcentajeYHechas`: daily from 2026-12-01, done 1–10. `Hechas` 10, `Tocaban` 15 (today pending excluded), `Porcentaje` 67.
  - `Estadisticas_SinDiasQueTocaban_PorcentajeNull`: created today with nothing done → `Porcentaje` null, `PromedioSemanal` 7.0 × 0 / 1 = 0, `MejorMes` null.
  - `Estadisticas_MejorMes_MinimoCuatroDias_YDesempateReciente`: Nov 100 % over 4 days and Dec 100 % over 4 days → Dec. A month with 2 due days at 100 % is ignored.
  - `Estadisticas_PorDiaSemana_EmpiezaEnPrimerDia`: `primerDia` Sunday → the first entry is `DayOfWeek.Sunday`.

- [ ] **Step 2: Run, expect a FAIL.** Filter `FullyQualifiedName~ConstanciaTests`.
- [ ] **Step 3: Implement** in `Constancia.cs` (a static class, like `Rachas`).
- [ ] **Step 4: Run the filter and then the full suite, expect PASS**
- [ ] **Step 5: Commit** `feat(constancia): estadísticas de constancia`

### Task 3: Year grid and the Constancia tab

**Files:**
- Create: `src/Acordate/Components/Constancia/GrillaAnio.razor` (+ `.razor.css`), `TarjetaConstancia.razor` (+ css), `src/Acordate/Pages/Constancia.razor` (+ css)
- Modify: `src/Acordate/Layout/NavItems.cs` (new item `new("Constancia", Icons.Material.Outlined.Insights, "constancia", "constancia")` after «Hoy»)
- Test: `tests/Acordate.Tests/Components/ConstanciaTests.cs`

**Interfaces:**
- Consumes: `Constancia.*` (Task 2), `Rachas.Calcular`, `IPantalla`, `ConfiguracionService` (`PrimerDiaSemana`), `RecordatoriosService.ObtenerRutinasAsync` and its `Cambio` event.
- Produces:
  - `GrillaAnio(Recordatorio Rutina, PeriodoConstancia Periodo, DateOnly Hoy, DayOfWeek PrimerDia, bool Compacta)`: one `<svg role="img">` whose `aria-label` reads «{Título}: hecha {Hechas} de {Tocaban} veces en {período en minúscula}». It holds one `<rect data-dia="yyyy-MM-dd" class="{estado}">` with a `<title>` («lunes 14 de diciembre · hecha») per day.
    - `Compacta=false`: one column per week and rows from `PrimerDia`, with month labels on top.
    - `Compacta=true`: 12 mini-months (7 columns each) laid out in a 3-column grid.
  - `TarjetaConstancia(Recordatorio Rutina, PeriodoConstancia Periodo, DateOnly Hoy, DayOfWeek PrimerDia, bool Compacta, EventCallback<Guid> AlAbrir)`: the title, «🔥 {actual}», «Mejor: {mejor}», «{porcentaje} %» or «—», and the grid. It is a `role="button"` with `tabindex="0"` that opens on Enter or Space.
  - The page `/constancia`:
    - the heading «Constancia»;
    - a group of period buttons (`data-test="periodo-{i}"`, `aria-pressed`), built from the union of every routine's `Periodos`;
    - one card per active routine (`ObtenerRutinasAsync`, not archived);
    - empty state «Todavía no tenés rutinas.» with a «Crear una rutina» link to `recordatorios`;
    - `AlAbrir` opens the detail dialog from Task 4. Until Task 4 exists it is a no-op.

- [ ] **Step 1: Write the failing tests** (bUnit, today is 2026-12-16)
  - `Constancia_MuestraUnaTarjetaPorRutinaActiva`: two routines plus one archived → 2 cards.
  - `Grilla_MarcaHechoYNoHecho`: done on 2026-12-15 → `rect[data-dia='2026-12-15']` has class `hecho`; 2026-12-14 not done → `no-hecho`.
  - `Grilla_PrimerDiaDomingo_FilasEmpiezanEnDomingo`: with `PrimerDia` Sunday, the rect for a Sunday has the smallest `y` in its column.
  - `Constancia_ElegirAnio_CambiaElPeriodo`: start in 2025 → clicking `periodo-1` makes the card's aria-label mention «2025».
  - `Constancia_Celular_GrillaCompacta`: `PantallaFija.Cambiar(true)` → the grid has class `compacta`.
  - `Constancia_SinRutinas_InvitaACrear`
  - `NavItems_IncluyeConstanciaDespuesDeHoy`

- [ ] **Step 2: Run, expect a FAIL.** Filter `FullyQualifiedName~ConstanciaTests|FullyQualifiedName~NavItems`.
- [ ] **Step 3: Implement.**
  - Cell 10 px with a 2 px gap, rounded corners.
  - Classes: `hecho` (`var(--ac-verde, #2da44e)`), `no-hecho` (`var(--ac-texto2)` at about 35 % opacity), `no-tocaba` (about 8 %), `hoy-pendiente` (outlined), `antes`/`futuro` (transparent).
  - The page subscribes to `Svc.Cambio` and `Pantalla.Cambio`, and unsubscribes in `Dispose`.
- [ ] **Step 4: Run the filter and then the full suite, expect PASS**
- [ ] **Step 5: Commit** `feat(constancia): pestaña Constancia con el año en puntitos`

### Task 4: Detail of a routine

**Files:**
- Create: `src/Acordate/Components/Constancia/DetalleConstancia.razor` (+ css), `AbrirConstancia.cs`
- Modify: `src/Acordate/Pages/Constancia.razor` (`AlAbrir`)
- Test: `tests/Acordate.Tests/Components/ConstanciaTests.cs`

**Interfaces:**
- Consumes: `Constancia.Estadisticas`, `GrillaAnio`, `Rachas.Calcular`.
- Produces:
  - `AbrirConstancia.DetalleAsync(IDialogService dialogos, Guid rutinaId, PeriodoConstancia periodo) : Task`, following the pattern of `AbrirRecordatorio`.
  - The dialog title is the routine's title. It contains:
    - the large grid (`Compacta` = `EsCelular`);
    - `data-test="det-racha"` «Racha actual {a} · Mejor {m}»;
    - `det-porcentaje` «{p} % cumplido» or «—»;
    - `det-hechas` «{Hechas} veces en el período · {HechasTotal} en total»;
    - `det-mejor-mes` «Mejor mes: diciembre 2026 (90 %)», or hidden when null;
    - `det-promedio` «{x:0.0} por semana»;
    - `det-dias-semana`: seven bars labeled with the short day names, each «{p} %» or «—»;
    - `det-desde` «Desde el {d de MMMM de yyyy}».

- [ ] **Step 1: Write the failing tests**
  - `Detalle_TocarTarjeta_AbreConEstadisticas`
  - `Detalle_SinMejorMes_NoMuestraEseRenglon`
  - `Detalle_EnterEnTarjeta_Abre`

- [ ] **Step 2: Run, expect a FAIL**
- [ ] **Step 3: Implement**
- [ ] **Step 4: Run the filter and then the full suite, expect PASS**
- [ ] **Step 5: Commit** `feat(constancia): detalle de cada rutina`

### Task 5: «Rachas» card on Inicio

**Files:**
- Modify:
  - `src/Acordate/Models/Recordatorio.cs` (`public bool RachaEnInicio { get; set; }`);
  - `RecordatoriosService.SoloCambioLoLocal` (copy `RachaEnInicio` too);
  - `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (a `MudSwitch` labeled «Mostrar racha en el Inicio», `data-test="racha-inicio"`, only when `Tipo == Rutina`, next to «Avisarme»);
  - `src/Acordate/Pages/Inicio.razor` (place `<PanelRachas>` right after `PanelRutinaHoy`).
- Create: `src/Acordate/Components/Inicio/PanelRachas.razor` (+ css)
- Test: `tests/Acordate.Tests/Components/InicioTests.cs`, `DialogoRecordatorioTests.cs`

**Interfaces:**
- Consumes: `Rachas.Calcular`, `Constancia.Dias` over the last 7 days (a period `hoy-6 .. hoy`), `AbrirConstancia.DetalleAsync` (Task 4).
- Produces: `PanelRachas(IReadOnlyList<Recordatorio> Recordatorios, DateOnly Hoy)`.
  - It renders nothing when no active routine has `RachaEnInicio`.
  - Otherwise it shows an `<h2>` that links to `constancia` with the text «Rachas».
  - Then one row per such routine (`data-racha-inicio="{id}"`): «🔥 {actual}», the title, and 7 dots. Clicking a row opens the detail.

- [ ] **Step 1: Write the failing tests**
  - `Inicio_SinRachasMarcadas_NoMuestraElCuadro`
  - `Inicio_RachaMarcada_MuestraFilaConSieteDias`
  - `Inicio_TocarFilaRacha_AbreDetalle`
  - `Dialogo_Rutina_TieneInterruptorRachaEnInicio`, and `Dialogo_NoRutina_NoLoTiene`
  - `Guardar_SoloCambiaRachaEnInicio_NoTocaActualizadoEn` (in `RecordatoriosServiceTests`)

- [ ] **Step 2: Run, expect a FAIL**
- [ ] **Step 3: Implement**
- [ ] **Step 4: Run the filter and then the full suite, expect PASS**
- [ ] **Step 5: Commit** `feat(constancia): cuadro de rachas en el Inicio`

### Task 6: Drive file size

**Files:**
- Modify:
  - `src/Acordate/Services/Sync/SincronizacionDrive.cs` (`public long? BytesArchivo { get; private set; }`: the `Encoding.UTF8.GetByteCount` of the JSON uploaded on a successful sync, set next to `UltimaSync = Ahora`);
  - `src/Acordate/Components/Configuracion/SeccionCuenta.razor` (`<p class="ayuda" data-test="peso-drive">Tu archivo en Drive pesa {texto}.</p>` right after `ultima-sync-drive`, only when `BytesArchivo` has a value).
- Create: a `static string TamanoLegible(long bytes)` in `src/Acordate/Services/Texto.cs`:
  - under 1024 → «{n} bytes»;
  - under 1 MiB → KB with one decimal, without a trailing «,0», e.g. «48 KB», «1,5 KB»;
  - otherwise MB, same style. Use the es-AR decimal comma.
- Test: `tests/Acordate.Tests/Services/SincronizacionDriveTests.cs`, `SeccionCuentaTests.cs`, and the existing tests for `Texto` (create `TextoTests.cs` if there are none).

- [ ] **Step 1: Write the failing tests**
  - `Sincronizar_GuardaElPesoDelArchivo`: after a sync, `BytesArchivo == Encoding.UTF8.GetByteCount(lo subido)`, read from the fake client.
  - `Sincronizar_ArchivoVersion1_SeLeeYJunta`: the fake Drive holds a `Version = 1` file with one reminder → after the sync it is local and the state is `Sincronizada`.
  - `Cuenta_MuestraPesoDespuesDeSincronizar`, and `Cuenta_SinSincronizar_NoMuestraPeso`
  - `TamanoLegible`: `500` → «500 bytes», `49152` → «48 KB», `1536` → «1,5 KB», `3_145_728` → «3 MB».

- [ ] **Step 2: Run, expect a FAIL**
- [ ] **Step 3: Implement**
- [ ] **Step 4: Run the filter and then the full suite, expect PASS**
- [ ] **Step 5: Commit** `feat(constancia): el peso del archivo de Drive en Cuenta`

### Task 7: Browser check

- [ ] **Step 1:** Restart the preview server («acordate», port 5278). On tab «seed», as guest «Lucía», create two routines:
  - one daily;
  - one Mon/Wed/Fri.
  Mark a few past days with `MarcarRutinaAsync` through the routine's 4-week grid or the list.
- [ ] **Step 2:** At 1280 px:
  - Constancia shows both cards with the grid, and switching periods works.
  - The detail opens and shows the numbers.
  - Tick «Mostrar racha en el Inicio» → the card appears on Inicio, and clicking it opens the detail.
  - Change one routine's repetition and check that past days don't turn into misses.
- [ ] **Step 3:** At 390 px: the grid shows 12 mini-months, Constancia appears in «Más», and the detail is full screen.
- [ ] **Step 4:** Light and dark themes: the colors are readable.
- [ ] **Step 5:** Final opus review of the branch (`git diff main...constancia`) with this Review Focus. Fix Critical/Important findings with tests, then ask Matías «Merge a main».
