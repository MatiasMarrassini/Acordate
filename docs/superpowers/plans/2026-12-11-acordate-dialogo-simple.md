# Diálogo de recordatorio más simple — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** El diálogo de recordatorio muestra solo título, descripción e importancia; el resto va en secciones plegables cerradas con un resumen.

**Architecture:** Un componente `SeccionPlegable` (encabezado-botón + contenido siempre renderizado, oculto por CSS). Los resúmenes son funciones puras en `PresentacionRecordatorio`. `DialogoRecordatorio` se reordena en secciones y abre la que tiene un error al guardar.

**Tech Stack:** Blazor WASM, MudBlazor 9, xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-11-acordate-dialogo-simple-design.md`

## Global Constraints

- Textos en español rioplatense; los resúmenes, exactos como en el diseño.
- Sin dependencias nuevas.
- Los `data-test` existentes del diálogo (`titulo`, `fecha`, `hora`, `repeticion-*`, `dia-*`, `notificar`, `aviso`, `google`, `tipo-*`, `importancia-*`, `avance`, `historial`, `guardar`) no cambian.

## Review Focus

1. Rutina sin hora con «Cuándo» cerrada → al guardar se abre «Cuándo» y se ve «Las rutinas necesitan una hora» → test `Guardar_RutinaSinHora_AbreCuandoConElError` (Tarea 2).
2. Semanal sin días con «Repetición» cerrada → se abre «Repetición» → test `Guardar_SemanalSinDias_AbreRepeticion` (Tarea 2).
3. Cambiar algo dentro de una sección actualiza su resumen sin cerrarla → test `CambiarHora_ActualizaElResumen` (Tarea 2).
4. Abrir para editar un recordatorio con todo cargado → secciones cerradas con resúmenes correctos → test `Editar_SeccionesCerradasConResumen` (Tarea 2).
5. Google desconectado → «Avisos» no menciona Google → test `Avisos_SinGoogle_ResumenSinGoogle` (Tarea 2).

---

### Task 1: SeccionPlegable y resúmenes

**Files:**
- Create: `src/Acordate/Components/SeccionPlegable.razor`, `src/Acordate/Components/SeccionPlegable.razor.css`
- Modify: `src/Acordate/Services/PresentacionRecordatorio.cs`, `src/Acordate/Components/Recordatorios/CargaRapidaDialogo.razor` (usa `TextoRepeticion`)
- Test: `tests/Acordate.Tests/Components/SeccionPlegableTests.cs`, `tests/Acordate.Tests/Services/PresentacionRecordatorioTests.cs` (agregar)

**Interfaces:**
- Produces:
  - `SeccionPlegable`: `[Parameter] string Titulo`, `[Parameter] string? Resumen`, `[Parameter] bool Abierta` + `AbiertaChanged` (two-way), `[Parameter] string Clave` (→ `data-test="seccion-{Clave}"` en el encabezado), `[Parameter] RenderFragment ChildContent`. Encabezado `<button aria-expanded>`; contenido en `<div class="contenido">` con clase `cerrada` cuando no está abierta (siempre renderizado).
  - `PresentacionRecordatorio.ResumenCuando(DateOnly? fecha, TimeOnly? hora, DateOnly hoy)` → `TextoFecha` o «Sin fecha» (con hora y sin fecha: «Todos los días · 08:00» no aplica acá; sin fecha y con hora → «A las 08:00»).
  - `PresentacionRecordatorio.TextoRepeticion(Repeticion? r)` → «No se repite», «Todos los días», «Los lunes, jueves», «Todas las semanas», «Todos los meses, el 5», «Todos los meses».
  - `PresentacionRecordatorio.ResumenAvisos(bool notificar, AvisoAnticipado aviso, bool google)` → «En el momento» / «5 min antes» / «15 min antes» / «1 hora antes» / «1 día antes» / «Sin aviso», más « · Google» si `google`.

- [ ] **Step 1: Write the failing tests**
  - `SeccionPlegableTests`: `ArrancaCerrada_ContenidoOculto` (clase `cerrada`, `aria-expanded="false"`, el contenido igual está en el DOM); `ClickEnEncabezado_Abre` (`aria-expanded="true"`, sin `cerrada`, dispara `AbiertaChanged(true)`); `MuestraTituloYResumen`.
  - `PresentacionRecordatorioTests`: `ResumenCuando` (sin fecha ni hora → «Sin fecha»; mañana 9 → «Mañana · 09:00»; sin fecha con hora → «A las 08:00»); `TextoRepeticion` (null, diaria, semanal lunes+jueves → «Los lunes, jueves», mensual 5); `ResumenAvisos` (sin aviso, 1 hora antes con Google → «1 hora antes · Google»).
- [ ] **Step 2: Run to verify they fail** — `dotnet test Acordate.slnx --filter "FullyQualifiedName~SeccionPlegable|FullyQualifiedName~PresentacionRecordatorio"` → FAIL (no compila).
- [ ] **Step 3: Implement.** `CargaRapidaDialogo` reemplaza su `TextoRepeticion` privado por el de `PresentacionRecordatorio` (los tests de la carga rápida tienen que seguir pasando).
- [ ] **Step 4: Run the whole suite** — `dotnet test Acordate.slnx` → PASS.
- [ ] **Step 5: Commit** — `feat: secciones plegables y resúmenes del recordatorio`

### Task 2: Diálogo en secciones

**Files:**
- Modify: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor`, `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor.css`
- Test: `tests/Acordate.Tests/Components/DialogoRecordatorioTests.cs` (agregar)

**Interfaces:**
- Consumes: Tarea 1 completa.
- Secciones con `Clave`: `cuando`, `repeticion`, `avisos`, `tipo`, `historial`.

- [ ] **Step 1: Write the failing tests**
  - `Nuevo_SoloTituloDescripcionEImportanciaALaVista`: fuera de las secciones solo están `titulo`, `descripcion` y los botones `importancia-*`; existen los cinco encabezados menos `historial` (nuevo) y todos con `aria-expanded="false"`.
  - `Editar_SeccionesCerradasConResumen`: recordatorio Importante, mañana 09:00, semanal lunes, aviso 1 hora antes, 2 avances → resúmenes «Mañana · 09:00», «Los lunes», «1 hora antes», «Importante», «2 avances».
  - `CambiarHora_ActualizaElResumen`: abrir «Cuándo», cambiar la hora → el resumen de «Cuándo» cambia y la sección sigue abierta.
  - `Guardar_RutinaSinHora_AbreCuandoConElError` y `Guardar_SemanalSinDias_AbreRepeticion` (Review Focus 1 y 2).
  - `Avisos_SinGoogle_ResumenSinGoogle` (con el contexto sin Google de los tests existentes).
- [ ] **Step 2: Run to verify they fail** — `dotnet test Acordate.slnx --filter "FullyQualifiedName~DialogoRecordatorioTests"` → FAIL.
- [ ] **Step 3: Implement.** Orden: Título, Descripción, Importancia, y las secciones en el orden del diseño. `GuardarAsync` abre `cuando` si `_errorHora` y `repeticion` si `_errorDias`.
- [ ] **Step 4: Run the whole suite** — `dotnet test Acordate.slnx` → PASS (los tests viejos del diálogo encuentran los campos aunque las secciones estén cerradas).
- [ ] **Step 5: Check in the browser** (reiniciar el servidor después de los tests): nuevo recordatorio en modo oscuro → solo tres campos y cinco encabezados; abrir/cerrar; editar «Turno médico» → resúmenes; sin errores en la consola.
- [ ] **Step 6: Commit** — `feat: diálogo de recordatorio con secciones plegables`
