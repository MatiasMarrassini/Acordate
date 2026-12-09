# Acordate fase 4 (Calendario) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Armar la pestaña Calendario:
- vistas Mes y Semana, con navegación anterior/siguiente/hoy;
- filtro "Mostrar rutinas";
- click en un día o franja vacía para crear;
- click en un evento para abrir el detalle;
- arrastrar un recordatorio a otro día u hora para cambiarle la fecha.

**Architecture:**
- **Lógica pura en `AgendaCalendario`:** rango, navegación, título, franjas y la hora al soltar. Se reutiliza `AgendaInicio.EventosPorDia`, con un parámetro nuevo para incluir rutinas.
- **Grilla mensual compartida:** la grilla del Inicio pasa a ser `GrillaMes` y la usan el Inicio y el Calendario. Las acciones (crear, mover, ver más) se activan solo si el padre pasa el callback.
- **Vista semana:** `VistaSemana` es un componente nuevo con franjas horarias.
- **Página `Calendario.razor`:** coordina todo y lee `?vista=` y `?dia=`, que es lo que usa el "+N más" del Inicio.

**Tech Stack:** .NET 10, Blazor WASM, MudBlazor 9.15, xUnit + bUnit 2.15 (`MudBunitContext`), `FakeTimeProvider`.

**Spec:** `docs/diseno.md` §9 (Calendario), §12 (estilo: "Calendario con grilla liviana, chips en color pastel y el día de hoy resaltado en azul"), §7 (Inicio, cuyo "+N más" ahora lleva acá).

## Global Constraints

- La interfaz va en español rioplatense. Los nombres de meses y días salen de arrays propios, no de la cultura del navegador (igual que `Saludo`).
- La fecha y la hora salen siempre de `TimeProvider`.
- Se muestran los recordatorios con fecha de todos los tipos. Las rutinas solo aparecen con el filtro "Mostrar rutinas", que arranca apagado y no se guarda.
- Click en un día vacío → crear un recordatorio en esa fecha. Click en un evento → detalle (`AbrirRecordatorio`).
- Arrastrar un recordatorio a otro día le cambia la fecha. **Solo se pueden arrastrar los que no se repiten y no son rutinas.** Mover una ocurrencia de algo repetido cambiaría toda la serie, así que eso se hace desde el detalle.
- Los eventos de Google Calendar son de la fase 6: acá no hay chips de Google.
- La vista por defecto es Mes, anclada en hoy. La vista no se guarda en la configuración.

## Review Focus

1. **Navegar por el borde de los meses y de los años.** "Siguiente" desde el 31 de enero va a febrero, no a marzo. "Anterior" desde enero va a diciembre del año anterior. Una semana que cruza de mes o de año muestra un título correcto ("28 dic 2026 – 3 ene 2027"). → tests en la Tarea 1.
2. **Arrastrar y soltar:**
   - soltar en el mismo día no guarda nada;
   - un recordatorio repetido o una rutina no se pueden arrastrar;
   - al mover a una franja horaria se conservan los minutos (10:30 soltado en las 15 → 15:30);
   - soltar en "Todo el día" le saca la hora.
   → tests en las Tareas 1, 2, 3 y 4.
3. **Vista semana en los extremos del día.** Un evento a las 02:00 cae en la fila "00–06" y uno a las 23:45 en la fila de las 23: ninguno queda oculto. Los de todo el día van arriba. → tests en las Tareas 1 y 4.
4. **Crear desde un día o una franja.** La fecha y la hora elegidas se mantienen aunque el usuario cambie el tipo en el diálogo antes de guardar. → test en la Tarea 2.
5. **Filtro de rutinas y parámetros de la dirección:**
   - con el filtro apagado, una rutina diaria no aparece;
   - con el filtro prendido, aparece todos los días;
   - `?dia=` inválido o ausente cae en hoy, y `?vista=` desconocida cae en Mes.
   → tests en las Tareas 1 y 5.

---

### Task 1: `AgendaCalendario`, lógica de la pestaña

**Files:**
- Create: `src/Acordate/Services/AgendaCalendario.cs`
- Modify: `src/Acordate/Services/AgendaInicio.cs` (`EventosPorDia` recibe un parámetro nuevo)
- Test: `tests/Acordate.Tests/Services/AgendaCalendarioTests.cs`

**Interfaces:**
- Consumes: `AgendaInicio.Rango`, `RangoCalendario`, `Recurrencia.OcurreEn`.
- Produces:
  - `public enum VistaCalendario { Mes, Semana }`, en el mismo archivo.
  - `public static RangoCalendario AgendaCalendario.Rango(VistaCalendario vista, DateOnly ancla, DayOfWeek primerDia)`. Mes delega en `AgendaInicio.Rango(VistaInicio.Mes, …)`. Semana va del primer día de la semana del `ancla`, 7 días, con 0 celdas vacías.
  - `public static DateOnly AgendaCalendario.Mover(VistaCalendario vista, DateOnly ancla, int pasos)`:
    - Mes devuelve el **día 1** del mes `ancla.AddMonths(pasos)`;
    - Semana devuelve `ancla.AddDays(7 * pasos)`.
  - `public static string AgendaCalendario.Titulo(VistaCalendario vista, DateOnly ancla, DayOfWeek primerDia)`:
    - Mes → "Diciembre 2026".
    - Semana del mismo mes → "7 – 13 dic 2026".
    - Semana que cruza de mes → "30 nov – 6 dic 2026".
    - Semana que cruza de año → "28 dic 2026 – 3 ene 2027".
    - Los meses cortos son "ene feb mar abr may jun jul ago sep oct nov dic".
  - `public static int? AgendaCalendario.Franja(TimeOnly? hora)`: null → null (todo el día); hora < 7 → 0 (fila "00–06"); el resto → la hora (7…23).
  - `public static TimeOnly? AgendaCalendario.HoraAlSoltar(TimeOnly? original, int? franja)`:
    - franja null → null;
    - franja 0 → conserva `original` si su hora es menor a 7; si no, 06:mm (mm = minutos de `original`, o 0);
    - franja h → `new TimeOnly(h, original?.Minute ?? 0)`.
  - `AgendaInicio.EventosPorDia(todos, desde, hasta, bool incluirRutinas = false)`: con `true`, las rutinas no archivadas entran igual que los repetidos, arrancando en `Fecha ?? CreadoEn`. El Inicio sigue llamando sin el parámetro.

- [ ] **Step 1: Escribir los tests que fallan.**

```csharp
[Fact] public void Semana_DelAncla_7Dias() =>
    Assert.Equal(new RangoCalendario(new(2026,12,7), new(2026,12,13), 0),
                 AgendaCalendario.Rango(VistaCalendario.Semana, new(2026,12,9), DayOfWeek.Monday));
[Fact] public void Mes_IgualQueElInicio() =>
    Assert.Equal(AgendaInicio.Rango(VistaInicio.Mes, new(2026,12,9), DayOfWeek.Monday),
                 AgendaCalendario.Rango(VistaCalendario.Mes, new(2026,12,9), DayOfWeek.Monday));
[Fact] public void MoverMes_Desde31DeEnero_VaAFebrero() =>
    Assert.Equal(new DateOnly(2027,2,1), AgendaCalendario.Mover(VistaCalendario.Mes, new(2027,1,31), 1));
[Fact] public void MoverMes_AtrasDesdeEnero_VaADiciembreAnterior() =>
    Assert.Equal(new DateOnly(2026,12,1), AgendaCalendario.Mover(VistaCalendario.Mes, new(2027,1,15), -1));
[Fact] public void MoverSemana_SieteDias() =>
    Assert.Equal(new DateOnly(2026,12,16), AgendaCalendario.Mover(VistaCalendario.Semana, new(2026,12,9), 1));
[Theory]
[InlineData(VistaCalendario.Mes, "2026-12-09", "Diciembre 2026")]
[InlineData(VistaCalendario.Semana, "2026-12-09", "7 – 13 dic 2026")]
[InlineData(VistaCalendario.Semana, "2026-12-02", "30 nov – 6 dic 2026")]
[InlineData(VistaCalendario.Semana, "2026-12-30", "28 dic 2026 – 3 ene 2027")]
public void Titulo(VistaCalendario v, string ancla, string esperado) =>
    Assert.Equal(esperado, AgendaCalendario.Titulo(v, DateOnly.Parse(ancla), DayOfWeek.Monday));
[Fact] public void Franja_Extremos()
{
    Assert.Null(AgendaCalendario.Franja(null));
    Assert.Equal(0, AgendaCalendario.Franja(new(2, 0)));
    Assert.Equal(7, AgendaCalendario.Franja(new(7, 0)));
    Assert.Equal(23, AgendaCalendario.Franja(new(23, 45)));
}
[Fact] public void HoraAlSoltar_ConservaMinutos() => Assert.Equal(new TimeOnly(15, 30), AgendaCalendario.HoraAlSoltar(new(10, 30), 15));
[Fact] public void HoraAlSoltar_TodoElDia_SacaLaHora() => Assert.Null(AgendaCalendario.HoraAlSoltar(new(10, 30), null));
[Fact] public void HoraAlSoltar_SinHoraEnFranja_EnPunto() => Assert.Equal(new TimeOnly(9, 0), AgendaCalendario.HoraAlSoltar(null, 9));
[Fact] public void HoraAlSoltar_Madrugada_ConservaSiYaEraDeMadrugada()
{
    Assert.Equal(new TimeOnly(2, 15), AgendaCalendario.HoraAlSoltar(new(2, 15), 0));
    Assert.Equal(new TimeOnly(6, 30), AgendaCalendario.HoraAlSoltar(new(10, 30), 0));
}
[Fact] public void Eventos_RutinasSoloConElFiltro()   // rutina diaria creada el 1/11: sin filtro → vacío; con filtro → 7 días de la semana 7–13
```

- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh AgendaCalendarioTests` → falla porque `AgendaCalendario` no existe.
- [ ] **Step 3: Implementar.** En `EventosPorDia`, el filtro de rutinas pasa a ser `r.Tipo == TipoRecordatorio.Rutina && !incluirRutinas`. Una rutina siempre tiene `Repeticion`, así que entra por la rama de expansión que ya existe.
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh AgendaCalendarioTests` → 15 correctas. Además, `.superpowers/sdd/t.sh AgendaInicioTests` sigue en verde.
- [ ] **Step 5: Commit.** `feat: lógica del calendario (rango, navegación, títulos y franjas)`.

### Task 2: Reprogramar y crear con fecha y hora

**Files:**
- Modify: `src/Acordate/Services/RecordatoriosService.cs`
- Modify: `src/Acordate/Components/Recordatorios/AbrirRecordatorio.cs`, `DialogoRecordatorio.razor`
- Test: `tests/Acordate.Tests/Services/RecordatoriosServiceTests.cs`, `tests/Acordate.Tests/Components/DialogoRecordatorioTests.cs`

**Interfaces:**
- Produces:
  - `public async Task<bool> RecordatoriosService.ReprogramarAsync(Guid id, DateOnly fecha, TimeOnly? hora)`.
    - Devuelve `false` y no guarda si el recordatorio no existe, tiene `Repeticion` o es Rutina, o si fecha y hora ya son esas.
    - Si no, actualiza `Fecha`, `Hora` y `ActualizadoEn`, guarda, dispara `Cambio` y devuelve `true`.
  - `AbrirRecordatorio.NuevoAsync(IDialogService d, TipoRecordatorio tipo, DateOnly? fecha = null, TimeOnly? hora = null)`.
  - `DialogoRecordatorio`: nuevo `[Parameter] public TimeOnly? HoraInicial { get; set; }`, que se aplica al crear. En modo crear, `CambiarTipo` conserva `Hora` igual que ya conserva `Fecha` (`nuevo.Hora = _r.Hora ?? nuevo.Hora`). Eso de paso resuelve el menor diferido de la fase 2.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `Reprogramar_CambiaFechaYHora_YAvisa`: dispara `Cambio` una vez y el repo tiene la nueva `Fecha` y `Hora`.
  - `Reprogramar_MismoDiaYHora_NoGuardaNiAvisa`: `false`, cero `Cambio` y `ActualizadoEn` sin tocar.
  - `Reprogramar_RepetidoORutina_NoHaceNada`: `false` para los dos.
  - `Dialogo_NuevoConFechaYHora_LasConservaAlCambiarDeTipo` (en `DialogoRecordatorioTests`):
    - abrir con `FechaInicial = 15/12` y `HoraInicial = 15:00`;
    - click en `tipo-General`, escribir el título y guardar;
    - el guardado tiene `Fecha == 15/12` y `Hora == 15:00`.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "Reprogramar|Dialogo_NuevoConFechaYHora"` → falla por compilación.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh "Reprogramar|Dialogo_NuevoConFechaYHora"` → 4 correctas.
- [ ] **Step 5: Commit.** `feat: reprogramar recordatorios y crear con fecha y hora`.

### Task 3: `GrillaMes` compartida (antes `CalendarioInicio`)

**Files:**
- Move: `src/Acordate/Components/Inicio/CalendarioInicio.razor` (+css) → `src/Acordate/Components/Calendario/GrillaMes.razor` (+css)
- Modify: `src/Acordate/Pages/Inicio.razor`
- Test: `tests/Acordate.Tests/Components/InicioTests.cs` (adaptar el helper `Calendario(...)`), `tests/Acordate.Tests/Components/CalendarioTests.cs` (nuevo)

**Interfaces:**
- Consumes: `RangoCalendario`, `AgendaInicio.DiasDeLaSemana` y `EventosPorDia(…, incluirRutinas)`.
- Produces: el componente `GrillaMes` con estos parámetros:
  - `RangoCalendario Rango`, `DateOnly Hoy`, `DayOfWeek PrimerDia`, `IReadOnlyList<Recordatorio> Recordatorios`, `bool IncluirRutinas`;
  - `EventCallback<Guid> AlAbrir`;
  - `EventCallback<DateOnly> AlCrear`;
  - `EventCallback<(Guid Id, DateOnly Dia)> AlMover`;
  - `EventCallback<DateOnly> AlVerMas`.

  El marcado de la Fase 3 no cambia: `.dia-semana`, `.celda-vacia`, `.celda[data-dia]`, `.hoy`, `.evento[data-evento]` y `.mas`.

Comportamiento nuevo (solo si el padre pasó el callback, `HasDelegate`):
- **`AlCrear`:** click en el fondo de la celda (no en un chip) → `AlCrear(dia)`. La celda lleva la clase `clickeable`.
- **`AlMover`:**
  - un chip lleva `draggable="true"` solo si `r.Repeticion is null && r.Tipo != Rutina`;
  - la celda acepta `dragover` (preventDefault) y, en `drop`, llama a `AlMover((id, dia))` si el día es distinto del actual del recordatorio;
  - mientras se arrastra encima, la celda lleva la clase `destino`.
- **`AlVerMas`:** "+N más" es un `<button class="mas" data-test="ver-mas-{yyyy-MM-dd}">` que llama a `AlVerMas(dia)`. Sin el callback, sigue siendo texto.
- **En el Inicio:**
  - calcula el `Rango` con `AgendaInicio.Rango(_vista, Hoy, PrimerDia)`;
  - pasa `AlVerMas` = `Nav.NavigateTo($"calendario?vista=semana&dia={dia:yyyy-MM-dd}")`;
  - no pasa `AlCrear` ni `AlMover`.

- [ ] **Step 1: Mover el componente, renombrarlo y adaptar los 4 tests del calendario en `InicioTests`.** El helper construye el `Rango` con `AgendaInicio.Rango`.
- [ ] **Step 2: Correr.** `.superpowers/sdd/t.sh InicioTests` → falla por compilación hasta terminar el renombre. Después, verde.
- [ ] **Step 3: Escribir los tests nuevos que fallan** (`CalendarioTests`, con una grilla de diciembre 2026):
  - `Grilla_ClickEnCelda_AvisaCrearEseDia`;
  - `Grilla_SinCallbackDeCrear_LaCeldaNoEsClickeable`: sin la clase `clickeable`;
  - `Grilla_SoltarChipEnOtroDia_AvisaMover`: `DragStart` en el chip y `Drop` en la celda del 15 → `(id, 15/12)`;
  - `Grilla_SoltarEnElMismoDia_NoAvisa`;
  - `Grilla_RepetidoNoEsArrastrable`: el chip no tiene `draggable="true"`;
  - `Grilla_VerMas_AvisaElDia`;
  - `Inicio_VerMas_NavegaALaSemanaDeEseDia` (en `InicioTests`): con 5 eventos hoy, click en `ver-mas-2026-12-09` → `Nav.Uri` termina en `calendario?vista=semana&dia=2026-12-09`.
- [ ] **Step 4: Correr y ver que fallan.** `.superpowers/sdd/t.sh "CalendarioTests|Inicio_VerMas"` → fallan los 7.
- [ ] **Step 5: Implementar y correr.** Mismo filtro → 7 correctas. Además, `.superpowers/sdd/t.sh InicioTests` sigue en verde.
- [ ] **Step 6: Commit.** `feat: grilla mensual compartida con crear, mover y ver más`.

### Task 4: `VistaSemana` con franjas horarias

**Files:**
- Create: `src/Acordate/Components/Calendario/VistaSemana.razor` (+css)
- Test: `tests/Acordate.Tests/Components/CalendarioTests.cs`

**Interfaces:**
- Consumes: `AgendaInicio.EventosPorDia`, `AgendaCalendario.Franja`, `PresentacionRecordatorio.VariableColor`.
- Produces: el componente `VistaSemana` con estos parámetros:
  - `DateOnly Desde` (primer día de la semana), `DateOnly Hoy`, `IReadOnlyList<Recordatorio> Recordatorios`, `bool IncluirRutinas`;
  - `EventCallback<Guid> AlAbrir`;
  - `EventCallback<(DateOnly Dia, TimeOnly? Hora)> AlCrear`;
  - `EventCallback<(Guid Id, DateOnly Dia, int? Franja)> AlMover`.

Marcado:
- **Grilla de 8 columnas:** etiqueta horaria + 7 días.
- **Encabezado:** por día, un `.cabecera-dia[data-dia]` con "Lun 7"; hoy lleva la clase `hoy`.
- **Filas, en orden:**
  - "Todo el día" (franja null);
  - "00–06" (franja 0);
  - "07:00" … "23:00" (franjas 7…23).
- **Celdas:** cada una es un `.franja[data-dia][data-franja]`; en "Todo el día", `data-franja="todo"`.
- **Chips:** un `.evento[data-evento]` con "HH:mm Título" (sin hora en "Todo el día"), color como en `GrillaMes`, ubicado en la franja `AgendaCalendario.Franja(r.Hora)`.
- **Click en una franja vacía:** `AlCrear((dia, hora))`. La hora es null en "Todo el día", 06:00 en "00–06" y h:00 en el resto.
- **Arrastrar:** con las mismas reglas que en `GrillaMes`. `drop` → `AlMover((id, dia, franja))`, salvo que sea el mismo día y la misma franja.
- **Estilo:**
  - filas de 40px;
  - la grilla dentro de un contenedor con `max-height: 70vh; overflow-y: auto`;
  - líneas `var(--ac-linea)`;
  - hoy con `var(--ac-hoy)`.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `Semana_EncabezadoConHoyResaltado`: 7 `.cabecera-dia` y `.cabecera-dia.hoy[data-dia=2026-12-09]`.
  - `Semana_EventosEnSuFranja`:
    - 02:00 → `[data-franja='0']`;
    - 23:45 → `[data-franja='23']`;
    - sin hora → `[data-franja='todo']`;
    - todos en la columna de su día.
  - `Semana_ClickEnFranja_AvisaCrearConHora`: click en el 10/12 franja 15 → `(10/12, 15:00)`; en "todo" → `(10/12, null)`.
  - `Semana_SoltarEnOtraFranja_AvisaMover`: chip de las 10:30 del 9/12 soltado en el 11/12 franja 15 → `(id, 11/12, 15)`.
  - `Semana_SoltarEnLaMismaFranja_NoAvisa`.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "CalendarioTests.Semana_"` → falla porque el componente no existe.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr y ver que pasan.** Mismo filtro → 5 correctas.
- [ ] **Step 5: Commit.** `feat: vista semana con franjas horarias`.

### Task 5: Página Calendario

**Files:**
- Modify: `src/Acordate/Pages/Calendario.razor` (+ `.razor.css` nuevo)
- Test: `tests/Acordate.Tests/Components/CalendarioTests.cs`

**Interfaces:**
- Consumes:
  - `AgendaCalendario` (todo lo de la Tarea 1);
  - `GrillaMes`, `VistaSemana`;
  - `RecordatoriosService.ObtenerActivosAsync`, `.Cambio`, `.ReprogramarAsync`;
  - `AbrirRecordatorio.NuevoAsync(d, TipoRecordatorio.Importante, fecha, hora)` y `EditarAsync`;
  - `ConfiguracionService.Actual.PrimerDiaSemana`.

Layout:
- **Encabezado de la página:**
  - a la izquierda, `<h1 class="titulo-pagina">` con `AgendaCalendario.Titulo(...)`, con `data-test="titulo"`;
  - a la derecha, los botones `anterior` (‹), `hoy` ("Hoy") y `siguiente` (›), todos con `data-test`;
  - después, el selector `ver-mes` / `ver-semana` (estilo `.vb` del Inicio, con `aria-pressed`);
  - y el switch `MudSwitch` "Mostrar rutinas" (`data-test="mostrar-rutinas"`).
- **Debajo:** un `ac-panel` con `GrillaMes` (el rango sale de `AgendaCalendario.Rango(Mes, _ancla, …)`) o `VistaSemana` (`Desde` = `Rango(Semana, …).Desde`).

Comportamiento:
- **Dirección:** `[SupplyParameterFromQuery] string? Vista` y `string? Dia`. `vista=semana` → Semana; cualquier otra cosa → Mes. `Dia` con formato `yyyy-MM-dd` válido → `_ancla`; si no, hoy. Se lee en `OnParametersSet`.
- **Navegación:** anterior/siguiente → `_ancla = AgendaCalendario.Mover(_vista, _ancla, ∓1)`; "Hoy" → `_ancla = hoy`. Cambiar de vista conserva `_ancla`.
- **Crear:** `AlCrear` → `NuevoAsync`. En el mes la hora es null.
- **Mover:**
  - en el mes: `ReprogramarAsync(id, dia, r.Hora)`;
  - en la semana: `ReprogramarAsync(id, dia, AgendaCalendario.HoraAlSoltar(r.Hora, franja))`.
- **Abrir:** `AlAbrir` → `EditarAsync`.
- **Ver más:** `AlVerMas` en el mes → pasa a Semana con `_ancla = dia`.
- **Datos:** carga `ObtenerActivosAsync` en `OnInitializedAsync`, se suscribe a `Svc.Cambio` (recarga) y se desuscribe en `Dispose`.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `Pagina_ArrancaEnMesDeHoy`: el título es "Diciembre 2026" y hay 31 `.celda`.
  - `Pagina_SiguienteYAnterior_YHoy`: siguiente → "Enero 2027"; anterior dos veces → "Noviembre 2026"; Hoy → "Diciembre 2026".
  - `Pagina_QueryVistaSemanaYDia`: `calendario?vista=semana&dia=2026-12-30` → título "28 dic 2026 – 3 ene 2027".
  - `Pagina_QueryDiaInvalido_CaeEnHoy`: `?dia=cualquiera` → "Diciembre 2026".
  - `Pagina_MostrarRutinas`: con una rutina diaria, 0 chips; prender el switch → 31 chips.
  - `Pagina_SoltarEnOtroDia_Reprograma`: en el repo la fecha nueva queda guardada y la hora se conserva; el chip aparece en la celda nueva.
  - `Pagina_ClickEnDiaVacio_AbreNuevoConEsaFecha`: el diálogo muestra la fecha (`input` del date picker con "15/12/2026").
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "CalendarioTests.Pagina_"` → fallan los 7.
- [ ] **Step 3: Implementar la página.**
- [ ] **Step 4: Correr la suite completa.** `.superpowers/sdd/t.sh` → todas correctas (unas 205: 167 + 38 nuevas).
- [ ] **Step 5: Verificar en el navegador** (reiniciar el preview después de los tests):
  - mes y semana en claro y en oscuro;
  - navegar a enero y volver;
  - crear desde un día y desde una franja;
  - arrastrar un recordatorio a otro día y a otra hora, y recargar para ver que quedó guardado;
  - "+N más" desde el Inicio lleva a la semana correcta.
- [ ] **Step 6: Commit.** `feat: pestaña Calendario con mes, semana, crear y arrastrar`.
