# Acordate fase 3 (Inicio) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el Inicio muestre el saludo, un calendario de 2 semanas o del mes con los recordatorios, el panel "Lo importante" y la "Rutina de hoy", todo clickeable hacia el detalle.

**Architecture:** La lógica de qué se muestra vive en una clase estática pura (`AgendaInicio`), igual que `Recurrencia` y `CalculadorAvisos`. Tres componentes chicos (`CalendarioInicio`, `PanelImportante`, `PanelRutinaHoy`) solo dibujan lo que reciben. `Inicio.razor` carga los recordatorios activos, se recarga con `RecordatoriosService.Cambio`, que ya se dispara al pasar la medianoche, y abre el diálogo con `AbrirRecordatorio.EditarAsync`.

**Tech Stack:** .NET 10, Blazor WASM, MudBlazor 9.15, xUnit + bUnit 2.15 (`MudBunitContext`), `FakeTimeProvider`.

**Spec:** `docs/diseno.md` (§7 Inicio, §12 estilo, §13 Configuración). Referencia visual: `docs/maqueta-inicio.html`.

## Global Constraints

- La interfaz va en español rioplatense ("Tildá", "Creá").
- La fecha y la hora salen siempre de `TimeProvider`. Nunca se usa `DateTime.Now` en el código ni en los tests.
- Los colores de importancia salen de `PresentacionRecordatorio.VariableColor`. El chip de fecha rojo usa `PresentacionRecordatorio.EstadoDe`, y la card se reutiliza (`CardRecordatorio`).
- **2 semanas:** del primer día de la semana actual (`Configuracion.PrimerDiaSemana`, por defecto lunes) al último día de la semana siguiente, o sea 14 días.
- **Mes:** el mes actual completo. Hoy queda resaltado.
- **Lo importante:** recordatorios Importantes y Generales pendientes o en curso que tengan fecha, más cualquiera de importancia Alta o Urgente. Se ordenan de Urgente a Baja y después por fecha más cercana. Se muestran hasta 6 y un enlace "Ver todos" lleva al tablero.
- **Rutina de hoy:** las rutinas que tocan hoy, ordenadas por hora, como lista para tildar. Tildar marca "hecho" solo por hoy.
- La vista por defecto del selector "2 semanas / Mes" sale de `Configuracion.VistaInicio`. Cambiarla en el Inicio no modifica la configuración.
- Los eventos de Google Calendar quedan para la fase 6: en esta fase no hay chips de Google.

## Review Focus

1. **Mes que empieza en domingo (con lunes como primer día) o en lunes, y el mismo mes con domingo como primer día.** Las celdas vacías del principio tienen que poner cada número bajo el día de la semana correcto, sin perder ni repetir días. → tests en la Tarea 1.
2. **Recordatorio repetido.** Aparece en cada ocurrencia dentro del rango, pero nunca antes de su `Fecha`. Un mensual del 31 aparece el 28 en febrero. Uno finalizado o archivado no aparece. → tests en la Tarea 1.
3. **Pestaña abierta al pasar la medianoche.** El resaltado de hoy, la "Rutina de hoy" y los chips rojos pasan al día nuevo sin recargar la página. → test en la Tarea 5.
4. **"Lo importante" con casos borde.** Una card Urgente finalizada o archivada no aparece. Una rutina Alta no aparece, porque ya está en "Rutina de hoy". Las cards sin fecha van después de las que tienen fecha dentro de la misma importancia. Con más de 6 se muestran 6 y "Ver todos". → tests en las Tareas 2 y 4.
5. **Tildar en el Inicio.** Lo tildado queda guardado y se ve igual en la vista Rutinas. Una rutina semanal que no toca hoy no aparece. → tests en las Tareas 2 y 4.

---

### Task 1: `AgendaInicio`: rango del calendario y eventos por día

**Files:**
- Create: `src/Acordate/Services/AgendaInicio.cs`
- Test: `tests/Acordate.Tests/Services/AgendaInicioTests.cs`

**Interfaces:**
- Consumes: `Recurrencia.OcurreEn(Recordatorio, DateOnly)`, `Models.VistaInicio`.
- Produces:
  - `public sealed record RangoCalendario(DateOnly Desde, DateOnly Hasta, int CeldasVaciasAlInicio)`.
  - `public static RangoCalendario AgendaInicio.Rango(VistaInicio vista, DateOnly hoy, DayOfWeek primerDia)`. `CeldasVaciasAlInicio` es 0 en 2 semanas. En Mes es la cantidad de celdas vacías antes del día 1 para que caiga bajo su día de la semana.
  - `public static IReadOnlyList<DayOfWeek> AgendaInicio.DiasDeLaSemana(DayOfWeek primerDia)`: 7 valores empezando por `primerDia`.
  - `public static IReadOnlyDictionary<DateOnly, IReadOnlyList<Recordatorio>> AgendaInicio.EventosPorDia(IEnumerable<Recordatorio> todos, DateOnly desde, DateOnly hasta)`. Solo incluye días con eventos.

Qué cuenta como evento: no archivado, `Tipo != Rutina`, `Estado != Finalizado` y con `Fecha`.
- **Sin repetición:** el día `Fecha`.
- **Con repetición:** cada día `d` del rango con `d >= Fecha` y `Recurrencia.OcurreEn(r, d)`.

Orden dentro del día: primero los de todo el día (`Hora` null), después por hora y, ante empate, de Urgente a Baja.

- [ ] **Step 1: Escribir los tests que fallan.** Usar `RecordatorioFactory.Crear(tipo, titulo, creadoEn)` y fijar `Fecha`, `Hora` y `Repeticion`.

```csharp
[Fact] public void DosSemanas_DesdeElLunesDeEstaSemana_14Dias()
{   // miércoles 9/12/2026
    var r = AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 9), DayOfWeek.Monday);
    Assert.Equal(new RangoCalendario(new(2026, 12, 7), new(2026, 12, 20), 0), r);
}
[Fact] public void DosSemanas_ConDomingoComoPrimerDia() =>
    Assert.Equal(new RangoCalendario(new(2026, 12, 6), new(2026, 12, 19), 0),
                 AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 9), DayOfWeek.Sunday));
[Fact] public void DosSemanas_HoyEsElPrimerDia_EmpiezaHoy() =>
    Assert.Equal(new DateOnly(2026, 12, 7), AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 7), DayOfWeek.Monday).Desde);
[Fact] public void DosSemanas_CruzaElAnio() =>
    Assert.Equal(new DateOnly(2027, 1, 10), AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 30), DayOfWeek.Monday).Hasta);
[Fact] public void Mes_DiciembreArrancaMartes_UnaCeldaVaciaConLunes() =>
    Assert.Equal(new RangoCalendario(new(2026, 12, 1), new(2026, 12, 31), 1),
                 AgendaInicio.Rango(VistaInicio.Mes, new(2026, 12, 9), DayOfWeek.Monday));
[Fact] public void Mes_NoviembreArrancaDomingo_SeisVaciasConLunes_CeroConDomingo()
{
    Assert.Equal(6, AgendaInicio.Rango(VistaInicio.Mes, new(2026, 11, 15), DayOfWeek.Monday).CeldasVaciasAlInicio);
    Assert.Equal(0, AgendaInicio.Rango(VistaInicio.Mes, new(2026, 11, 15), DayOfWeek.Sunday).CeldasVaciasAlInicio);
}
[Fact] public void Mes_FebreroNoBisiesto_Termina28() =>
    Assert.Equal(new DateOnly(2027, 2, 28), AgendaInicio.Rango(VistaInicio.Mes, new(2027, 2, 10), DayOfWeek.Monday).Hasta);
[Fact] public void DiasDeLaSemana_EmpiezaEnElPrimerDia() =>
    Assert.Equal([DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday],
                 AgendaInicio.DiasDeLaSemana(DayOfWeek.Sunday));

[Fact] public void Eventos_SinRepeticion_SoloEnSuFecha_YFueraDeRangoNo()  // 12/12 sí, 25/12 no (rango 7–20)
[Fact] public void Eventos_ExcluyeRutinasFinalizadosArchivadosYSinFecha()
[Fact] public void Eventos_Repetido_CadaOcurrenciaDesdeSuFecha()          // diaria con Fecha 18/12, rango 7–20 → 18,19,20
[Fact] public void Eventos_MensualDia31_EnFebreroCaeEl28()                 // DiaDelMes 31, rango feb 2027 → solo 28/2
[Fact] public void Eventos_OrdenDelDia_TodoElDiaPrimeroLuegoHoraLuegoImportancia()
```

Con `Assert.Equal` sobre las claves (`[new(2026,12,18), new(2026,12,19), new(2026,12,20)]`) y sobre los títulos de cada día.

- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh AgendaInicioTests` → falla porque `AgendaInicio` no existe.
- [ ] **Step 3: Implementar `AgendaInicio.Rango`, `DiasDeLaSemana` y `EventosPorDia`.** Inicio de semana: `hoy.AddDays(-(((int)hoy.DayOfWeek - (int)primerDia + 7) % 7))`. Celdas vacías del mes: `((int)primero.DayOfWeek - (int)primerDia + 7) % 7`.
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh AgendaInicioTests` → 13 correctas.
- [ ] **Step 5: Commit.** `feat: rango del calendario del Inicio y eventos por día`.

### Task 2: `AgendaInicio`: "Lo importante" y "Rutina de hoy"

**Files:**
- Modify: `src/Acordate/Services/AgendaInicio.cs`
- Test: `tests/Acordate.Tests/Services/AgendaInicioTests.cs`

**Interfaces:**
- Produces:
  - `public static IReadOnlyList<Recordatorio> AgendaInicio.LoImportante(IEnumerable<Recordatorio> todos)`: la lista completa ordenada, que la UI corta en 6.
  - `public static IReadOnlyList<Recordatorio> AgendaInicio.RutinasDeHoy(IEnumerable<Recordatorio> todos, DateOnly hoy)`.

**LoImportante:**
- Filtro: no archivado, `Tipo != Rutina`, `Estado` Pendiente o EnCurso, y además (`Fecha != null` o `Importancia >= Alta`). Según el diseño, los Generales e Importantes con fecha entran, y una General sin fecha entra solo si es Alta o Urgente.
- Orden: `Importancia` descendente → los que tienen `Fecha` primero → `Fecha` ascendente → `Hora` ascendente (null primero) → `Orden`.

**RutinasDeHoy:**
- Filtro: `Tipo == Rutina`, no archivada y `Recurrencia.OcurreEn(r, hoy)`.
- Orden: `Hora` ascendente (null al final), después `Titulo`.

- [ ] **Step 1: Escribir los tests que fallan.**

```csharp
[Fact] public void LoImportante_IncluyeConFechaYAltasSinFecha_ExcluyeBajaSinFecha()
[Fact] public void LoImportante_ExcluyeFinalizadosArchivadosYRutinas()      // incluye una rutina Urgente y una card Urgente finalizada
[Fact] public void LoImportante_OrdenImportanciaLuegoFechaCercana_SinFechaAlFinalDeSuImportancia()
    // Esperado: ["Urgente 15/12", "Urgente sin fecha", "Alta 10/12", "Media 9/12", "Baja 20/12"]
[Fact] public void RutinasDeHoy_SoloLasQueTocanHoy_OrdenadasPorHora()
    // diaria 22:00, diaria 08:00, semanal solo jueves (hoy miércoles 9/12) → ["08:00", "22:00"]
[Fact] public void RutinasDeHoy_ExcluyeArchivadas()
```

- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh AgendaInicioTests` → falla porque los métodos no existen.
- [ ] **Step 3: Implementar `LoImportante` y `RutinasDeHoy`** con el filtro y el orden de arriba.
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh AgendaInicioTests` → 18 correctas.
- [ ] **Step 5: Commit.** `feat: lo importante y rutina de hoy`.

### Task 3: `CalendarioInicio` y consulta de activos

**Files:**
- Modify: `src/Acordate/Services/RecordatoriosService.cs`
- Create: `src/Acordate/Components/Inicio/CalendarioInicio.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Services/RecordatoriosServiceTests.cs`, `tests/Acordate.Tests/Components/InicioTests.cs`

**Interfaces:**
- Consumes: `AgendaInicio.Rango`, `DiasDeLaSemana`, `EventosPorDia`, `PresentacionRecordatorio.VariableColor`.
- Produces:
  - `public Task<IReadOnlyList<Recordatorio>> RecordatoriosService.ObtenerActivosAsync()`: todos los no archivados, de cualquier tipo.
  - El componente `CalendarioInicio` con estos parámetros:
    - `[Parameter] VistaInicio Vista`
    - `[Parameter] DateOnly Hoy`
    - `[Parameter] DayOfWeek PrimerDia`
    - `[Parameter] IReadOnlyList<Recordatorio> Recordatorios`
    - `[Parameter] EventCallback<Guid> AlAbrir`

Marcado (los tests lo usan):
- Encabezado: 7 `div.dia-semana` con "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb" y "Dom", rotados según `PrimerDia`.
- Celdas vacías: `div.celda-vacia`.
- Celda con día: `div.celda[data-dia="yyyy-MM-dd"]` con la clase `hoy` cuando corresponde, y el número en `.numero`.
- Chips: `div.evento[data-evento=id]` con `border-left: 3px solid {color}` y `background: color-mix(in srgb, {color} 20%, transparent)`. El texto es el título.
- Se muestran hasta 3 chips por celda. Si hay más, aparece un `.mas` con "+N más".
- Click en un chip → `AlAbrir(id)`.

Estilo como la maqueta:
- `.grid7` de 7 columnas, gap 6px.
- Celdas `var(--ac-card)` con radio 6px y `min-height: 70px`.
- Hoy con fondo `var(--ac-hoy)` y borde `var(--ac-hoy-texto)`.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `ObtenerActivos_IncluyeTodosLosTiposMenosArchivados` (en `RecordatoriosServiceTests`).
  - En `InicioTests`:
    - `Calendario_DosSemanas_14CeldasYHoyResaltado`: `FindAll(".celda").Count == 14`, y `.celda.hoy` tiene `data-dia="2026-12-09"`.
    - `Calendario_MesConLunes_CeldasVaciasAntesDelUno`: diciembre 2026 → 1 `.celda-vacia` y 31 `.celda`. El primer `.dia-semana` es "Lun".
    - `Calendario_MasDeTresEventos_MuestraMas`: 5 eventos el 9/12 → 3 `.evento` y el texto "+2 más".
    - `Calendario_ClickEnEvento_AvisaElId`: el `EventCallback` recibe el id.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "InicioTests|ObtenerActivos"` → falla porque el componente y el método no existen.
- [ ] **Step 3: Implementar `ObtenerActivosAsync` y `CalendarioInicio`.**
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh "InicioTests|ObtenerActivos"` → 5 correctas.
- [ ] **Step 5: Commit.** `feat: calendario de 2 semanas y mes en el Inicio`.

### Task 4: Paneles "Lo importante" y "Rutina de hoy"

**Files:**
- Create: `src/Acordate/Components/Inicio/PanelImportante.razor` (+ `.razor.css`)
- Create: `src/Acordate/Components/Inicio/PanelRutinaHoy.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Components/InicioTests.cs`

**Interfaces:**
- Consumes: `AgendaInicio.LoImportante`, `AgendaInicio.RutinasDeHoy`, `CardRecordatorio` (`Recordatorio`, `Hoy`, `AlClick`) y `RecordatoriosService.MarcarRutinaAsync(Guid, DateOnly, bool)`.
- Produces:
  - `PanelImportante`: parámetros `IReadOnlyList<Recordatorio> Recordatorios`, `DateOnly Hoy`, `EventCallback<Guid> AlAbrir`.
  - `PanelRutinaHoy`: parámetros `IReadOnlyList<Recordatorio> Recordatorios`, `DateOnly Hoy`, `EventCallback<Guid> AlAbrir`. Inyecta `RecordatoriosService` para tildar.

**PanelImportante:**
- Título "Lo importante".
- Hasta 6 `CardRecordatorio`, cada una dentro de un `div[data-importante=id]`.
- Si hay más de 6, un enlace `<a href="recordatorios" data-test="ver-todos">Ver todos</a>`.
- Vacío: "Nada urgente por ahora. 🎉".

**PanelRutinaHoy:**
- Título "Rutina de hoy".
- Cada fila es un `div.ac-card[data-rutina-hoy=id]` con:
  - un checkbox `data-test="tildar-{id}"` (`@onclick:stopPropagation`) que llama a `MarcarRutinaAsync(id, Hoy, e.Value is true)`;
  - la hora `HH:mm`, o "—" si no tiene;
  - el título con la clase `hecha` si `DiasCompletados.Contains(Hoy)`, que se ve tachado y en `--ac-texto2`.
- Click en la fila → `AlAbrir(id)`.
- Vacío: "No tenés rutinas para hoy.".

- [ ] **Step 1: Escribir los tests que fallan** (en `InicioTests`, con `RepositorioEnMemoria` y `RecordatoriosService` registrados).
  - `Importante_MasDeSeis_MuestraSeisYVerTodos`
  - `Importante_Vacio_MuestraMensaje`
  - `RutinaHoy_Tildar_GuardaHechoSoloPorHoy`: después del click, `DiasCompletados == {9/12/2026}` en el repo y el título tiene la clase `hecha`.
  - `RutinaHoy_SemanalQueNoTocaHoy_NoAparece`
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh InicioTests` → falla porque los componentes no existen.
- [ ] **Step 3: Implementar los dos paneles.**
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh InicioTests` → 8 correctas.
- [ ] **Step 5: Commit.** `feat: paneles lo importante y rutina de hoy`.

### Task 5: Armar la página Inicio

**Files:**
- Modify: `src/Acordate/Pages/Inicio.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Components/InicioTests.cs`

**Interfaces:**
- Consumes: todo lo anterior, `RecordatoriosService.ObtenerActivosAsync` y `.Cambio`, `ConfiguracionService.Actual.VistaInicio` y `PrimerDiaSemana`, y `AbrirRecordatorio.EditarAsync(IDialogService, Guid)`.

**Layout, como la maqueta:**
- Encabezado: saludo y fecha (lo que ya existe) a la izquierda. A la derecha, el selector con dos botones `data-test="ver-dos-semanas"` y `data-test="ver-mes"`:
  - estilo `.vb` de la maqueta: blanco translúcido, y el elegido en blanco con texto oscuro;
  - `aria-pressed` en el elegido.
- Debajo, un `ac-panel` con el calendario.
- Debajo, una grilla `1.6fr / 1fr` con "Lo importante" y "Rutina de hoy". Por debajo de 900px va en una columna.
- Se quita el texto provisorio "El calendario y tus recordatorios van a aparecer acá.".

**Comportamiento:**
- `_vista` arranca en `Cfg.Actual.VistaInicio`. Los botones solo cambian `_vista`.
- `OnInitializedAsync` carga `ObtenerActivosAsync()` y se suscribe a `Svc.Cambio`, que recarga y re-renderiza (también al pasar la medianoche). La desuscripción va en `Dispose`, junto al timer que ya existe.
- `Hoy` se calcula en cada render desde `Tiempo`.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `Inicio_ArrancaEnLaVistaDeLaConfiguracion`: con `VistaInicio.Mes` hay 31 `.celda`.
  - `Inicio_SelectorCambiaLaVistaSinTocarLaConfiguracion`: click en `ver-mes` → 31 celdas, y `Cfg.Actual.VistaInicio` sigue en `DosSemanas`.
  - `Inicio_ClickEnEvento_AbreElDetalle`: aparece `input[data-test=titulo]` con el título.
  - `Inicio_AlPasarLaMedianoche_MueveHoyYRutinaDeHoy`:
    - `FakeTimeProvider` a las 23:59 del miércoles 9/12, con una rutina semanal solo jueves;
    - avanzar a las 00:01 del jueves 10/12 y llamar `RecordatoriosService.AvisarCambioDeDia()`;
    - esperado: `.celda.hoy[data-dia=2026-12-10]` y que la rutina aparezca en `[data-rutina-hoy]`.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh InicioTests` → fallan los 4 nuevos.
- [ ] **Step 3: Implementar la página.**
- [ ] **Step 4: Correr la suite completa.** `.superpowers/sdd/t.sh` → todas correctas (165: 134 + 31 nuevas).
- [ ] **Step 5: Verificar en el navegador** (reiniciar el preview después de los tests):
  - el Inicio se parece a la maqueta en claro y en oscuro;
  - 2 semanas y Mes funcionan;
  - click en un chip y en una card abren el detalle, y guardar actualiza el Inicio;
  - tildar una rutina se ve igual en Recordatorios → Rutinas.
- [ ] **Step 6: Commit.** `feat: página de Inicio con calendario, lo importante y rutina de hoy`.
