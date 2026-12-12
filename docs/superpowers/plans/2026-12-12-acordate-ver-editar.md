# Ver, editar y borrar; Desde/Hasta; hora con máscara — plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** abrir un recordatorio existente en una vista de lectura con Editar y Borrar; «Todo el día» como switch con Desde/Hasta; hora con máscara.

**Architecture:** componente nuevo `CampoHora` (texto con máscara + reloj), campo `Recordatorio.HoraFin` que llega a textos, calendario y Google, y diálogo nuevo `VerRecordatorio` al que pasa a apuntar `AbrirRecordatorio.EditarAsync`.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9, xUnit + bUnit (`MudBunitContext`), `FakeTimeProvider`.

**Spec:** `docs/superpowers/specs/2026-12-12-acordate-ver-editar-design.md`

## Global Constraints

- Textos de la UI en castellano rioplatense; errores: «Hora no válida», «Tiene que ser después de Desde».
- Hora en 24 h, formato «HH:mm». Rango en textos: «18:00 – 20:00» (con espacios), en el chip de la vista semana «18:00–20:00».
- Sin `HoraFin`, Google sigue con 30 minutos (`MapeoRecordatorio.DuracionConHora`).
- `HoraFin` sin `Hora` se guarda null.
- Uno nuevo se abre en edición; uno existente, en la vista.

## Review Focus

1. Guardar con «Hasta» igual o anterior a «Desde» → no guarda, error y «Cuándo» abierta → test `Guardar_HastaAntesQueDesde_MuestraError` (Tarea 2).
2. Encender «Todo el día» con Desde y Hasta cargadas → se guardan las dos en null → test `TodoElDia_BorraDesdeYHasta` (Tarea 2).
3. Escribir «2575» y salir → no cambia la hora guardada y muestra «Hora no válida» → test `Imposible_NoCambiaElValor` (Tarea 1).
4. Un cambio de Google con fin a los 30 min exactos no inventa un `HoraFin` → test `Remoto_FinA30Minutos_SinHoraFin` (Tarea 3).
5. Borrar desde la vista un recordatorio con evento de Google lo anota para borrar allá → test `Ver_Borrar_ConGoogle_LoAnota` (Tarea 4).

---

### Task 1: CampoHora (máscara)

**Files:**
- Create: `src/Acordate/Components/CampoHora.razor` (+ `.razor.css`), `src/Acordate/Services/MascaraHora.cs`
- Modify: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (reemplaza el `MudTimePicker` de Hora)
- Test: `tests/Acordate.Tests/Services/MascaraHoraTests.cs`, `tests/Acordate.Tests/Components/CampoHoraTests.cs`

**Interfaces:**
- Produces: `static bool MascaraHora.Interpretar(string? texto, out TimeOnly? hora)` (true si es válido; vacío = true con null). `CampoHora` con `[Parameter] TimeOnly? Valor`, `EventCallback<TimeOnly?> ValorChanged`, `string Etiqueta`, `string DataTest`, `bool Error` (borde rojo externo), `string? TextoError`.

- [ ] **Step 1: tests de `MascaraHora`** — theory `Interpreta(texto, esperado)` con «2359»→23:59, «930»→09:30, «9»→09:00, «18»→18:00, «7:5»→07:05, «18:30»→18:30, «0»→00:00, « 1830 »→18:30; theory `Rechaza` con «2575», «24», «2400», «abc», «12:60», «12345»; `Vacio_EsSinHora` («» y null → true, null).
- [ ] **Step 2:** correr, ver que falla (no existe `MascaraHora`).
- [ ] **Step 3:** implementar `MascaraHora`. Solo dígitos y un «:». Sin «:»: 1–2 dígitos = hora; 3 = H MM; 4 = HH MM. Hora 0–23, minutos 0–59.
- [ ] **Step 4: tests de `CampoHora`** (bUnit): `Escribir2359_YSalir_Devuelve2359` (input `data-test` + `Change("2359")` → `ValorChanged` con 23:59 y el input muestra «23:59»); `Imposible_NoCambiaElValor` (Valor 18:00, `Change("2575")` → sin `ValorChanged`, texto «Hora no válida» visible); `Vacio_DevuelveNull`; `Valor_SeMuestraFormateado` (Valor 07:05 → «07:05»).
- [ ] **Step 5:** implementar `CampoHora`: `input type=text inputmode=numeric maxlength=5 placeholder="hh:mm"` con el estilo de los campos outlined del diálogo; botón de reloj que abre un `MudTimePicker` en modo `PickerVariant.Dialog` (o `Inline` en popover) y al elegir llama `ValorChanged`. Al cambiar `Valor` desde afuera, actualiza el texto.
- [ ] **Step 6:** usarlo en `DialogoRecordatorio` para «Hora» (`data-test="hora"`); ajustar los tests existentes del diálogo que escribían en el picker para usar `input[data-test=hora]`.
- [ ] **Step 7:** suite completa verde; commit `feat: hora con máscara`.

### Task 2: Desde/Hasta y switch Todo el día

**Files:**
- Modify: `src/Acordate/Models/Recordatorio.cs`, `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor`, `src/Acordate/Services/PresentacionRecordatorio.cs`, `src/Acordate/Components/Recordatorios/CardRecordatorio.razor`, `src/Acordate/Components/Calendario/VistaSemana.razor`, `src/Acordate/Services/RecordatoriosService.cs`
- Test: `PresentacionRecordatorioTests.cs`, `DialogoRecordatorioTests.cs`, `RecordatoriosServiceTests.cs`

**Interfaces:**
- Produces: `public TimeOnly? HoraFin { get; set; }` en `Recordatorio`. `PresentacionRecordatorio.TextoFecha(DateOnly? fecha, TimeOnly? hora, DateOnly hoy, TimeOnly? horaFin = null)` y `ResumenCuando(..., TimeOnly? horaFin = null)`; `static string TextoHoras(TimeOnly? hora, TimeOnly? horaFin, string separador = " – ")`.

- [ ] **Step 1: tests de presentación** — `TextoFecha_ConFin` («Hoy · 18:00 – 20:00»), `ResumenCuando_SinFechaConFin` («A las 18:00 – 20:00» → usar «De 18:00 a 20:00»), `TextoFecha_FinSinHora_SeIgnora`.
- [ ] **Step 2: tests del diálogo** — `TodoElDia_EncendidoPorDefectoSinHora` (switch `data-test="todo-el-dia"` checked y sin campos de hora); `ApagarTodoElDia_MuestraDesdeYHasta` (`input[data-test=hora]` y `input[data-test=hora-fin]`); `Guardar_ConDesdeYHasta` (18:00 y 20:00 guardados); `Guardar_HastaAntesQueDesde_MuestraError` (no guarda, texto «Tiene que ser después de Desde», «Cuándo» abierta); `TodoElDia_BorraDesdeYHasta`; `Rutina_SinSwitch` (con tipo Rutina no aparece el switch y sí Desde/Hasta).
- [ ] **Step 3: test del servicio** — `Guardar_HoraFinSinHora_SeLimpia`.
- [ ] **Step 4:** correr, ver que fallan.
- [ ] **Step 5:** implementar. El switch es un `MudSwitch` (o el switch que ya usa «Avisarme») con la etiqueta «Todo el día». Apagarlo sin hora deja Desde vacía con foco; guardar con el switch apagado y Desde vacía en algo que no es rutina → se guarda como todo el día (no es error). `RecordatoriosService.GuardarAsync`/`CrearAsync`: `HoraFin = Hora is null ? null : HoraFin`.
- [ ] **Step 6:** card y vista semana usan el texto con fin (chip «18:00–20:00 Título»).
- [ ] **Step 7:** suite verde; commit `feat: desde y hasta, con el switch Todo el día`.

### Task 3: HoraFin en Google

**Files:**
- Modify: `src/Acordate/Models/EventoGoogleDeseado.cs`, `src/Acordate/Models/EventoRemoto.cs`, `src/Acordate/Services/Google/MapeoRecordatorio.cs`, `src/Acordate/Services/Google/MapeoGoogle.cs`, `src/Acordate/Services/Google/ConciliadorGoogle.cs`
- Test: `MapeoRecordatorioTests.cs`, `MapeoGoogleTests.cs`, `ConciliadorGoogleTests.cs`

**Interfaces:**
- Produces: `EventoGoogleDeseado(..., TimeOnly? Hora, string? Rrule, TimeOnly? HoraFin = null)`; `EventoRemoto(..., Guid? AcordateId, TimeOnly? HoraFin = null)`.

- [ ] **Step 1: tests** — `Deseado_LlevaHoraFin`; `Cuerpo_ConHoraFin_TerminaAEsaHora` (end 20:00); `Cuerpo_SinHoraFin_Dura30Minutos` (ya existe un test parecido: mantenerlo); `Remoto_ConFin_LeeHoraFin` (start 18:00, end 20:00 → 20:00); `Remoto_FinA30Minutos_SinHoraFin`; `Conciliar_CambioDeGoogle_ActualizaHoraFin`.
- [ ] **Step 2:** correr, ver que fallan.
- [ ] **Step 3:** implementar. El fin se lee del `end` del evento solo si tiene `dateTime` y es el mismo día; si es inicio + 30 min, null.
- [ ] **Step 4:** suite verde; commit `feat: la hora de fin viaja a Google`.

### Task 4: Vista de lectura con Editar y Borrar

**Files:**
- Create: `src/Acordate/Components/Recordatorios/VerRecordatorio.razor` (+ `.razor.css`)
- Modify: `src/Acordate/Components/Recordatorios/AbrirRecordatorio.cs`, `docs/diseno.md` (§8.2 y §11.2: HoraFin; §8.3: vista de lectura y borrar), `docs/mejoras.md`
- Test: `tests/Acordate.Tests/Components/VerRecordatorioTests.cs`; ajustar los tests que abrían un recordatorio existente esperando el formulario (buscar usos de `EditarAsync` y de clicks en cards seguidos de `data-test=guardar`).

**Interfaces:**
- Consumes: `PresentacionRecordatorio` (Tarea 2), `ChipsEtiquetas`, `RecordatoriosService.AgregarAvanceAsync`, `BorrarDefinitivoAsync`.
- Produces: `VerRecordatorio` con `[Parameter] Guid Id`; devuelve en el resultado del diálogo `"editar"`, `"borrado"` o cancelado. `AbrirRecordatorio.EditarAsync(d, id)` → abre la vista; si vuelve `"editar"`, abre `DialogoRecordatorio` y después vuelve a la vista. Nuevo `AbrirRecordatorio.EditarDirectoAsync(d, id)` para quien necesite el formulario.

- [ ] **Step 1: tests** — `Ver_MuestraTituloDescripcionYResumen` (título, descripción, «18:00 – 20:00», «1 día antes», «Importante»); `Ver_SinDescripcion_NoMuestraElBloque`; `Ver_AgregarAvance` (campo `data-test=nuevo-avance` + `Agregar` → aparece en la lista y se guarda); `Ver_Editar_AbreElFormulario` (click `data-test=editar` → aparece `data-test=guardar`); `Ver_Borrar_PideConfirmacionYBorra` (Cancelar no borra; Borrar borra); `Ver_Borrar_ConGoogle_LoAnota` (con `GoogleEventId` → `EventosGoogleABorrar` lo contiene y el texto dice «También se borra de Google Calendar.»); `Ver_NoExiste_SeCierra`; `Nuevo_AbreDirectoElFormulario`.
- [ ] **Step 2:** correr, ver que fallan.
- [ ] **Step 3:** implementar la vista y el cambio en `AbrirRecordatorio`.
- [ ] **Step 4:** ajustar los tests de páginas que abrían el formulario (tablero, calendario, inicio, búsqueda, avisos) para pasar por `editar` o verificar la vista.
- [ ] **Step 5:** actualizar `docs/diseno.md` y marcar en `docs/mejoras.md`.
- [ ] **Step 6:** suite verde; commit `feat: ver un recordatorio antes de editarlo, y borrarlo`.
