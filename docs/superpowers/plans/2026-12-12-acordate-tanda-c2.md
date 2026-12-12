# Tanda C2 — IA en la carga rápida, la checklist y las fechas de las notas — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sumar los tres usos de IA de la tanda C que faltan, cada uno con su interruptor y apagado por defecto: «Entender con IA» en la carga rápida, «Sugerir pasos» en la checklist y «Buscar fechas con IA» en las notas.

**Architecture:** Los tres usan `IaService.CompletarAsync` (tanda C1) con instrucciones que piden JSON o una línea por ítem; un `RespuestasIa` estático (puro y testeable) convierte la respuesta en `CargaRapida`, pasos o sugerencias, tolerando bloques ```json. Lo que devuelve la IA siempre pasa por una vista previa o una confirmación antes de guardarse.

**Tech Stack:** .NET 10 Blazor WASM, MudBlazor 9.15, xUnit + bUnit 2.15.

**Spec:** `docs/superpowers/specs/2026-12-12-acordate-tanda-c-design.md` (sección «Los usos», puntos 2 a 4; aprobada por Matías). Plan de C1: `docs/superpowers/plans/2026-12-12-acordate-tanda-c1.md`.

## Global Constraints

- Lo mismo que C1: sin conexión probada no aparece nada; cada uso tiene su interruptor; la IA actúa solo al tocar un botón; se manda solo el texto en juego (más la fecha de hoy, que hace falta para entender «el finde»); los tests nunca llaman a un proveedor real.
- Los tres usos nuevos arrancan **apagados**.
- Lo que no se puede leer de la respuesta da «La IA no devolvió una respuesta válida.», sin tocar nada.
- La fecha de hoy se manda como `yyyy-MM-dd` con el día de la semana en castellano.

## Review Focus

- La IA devuelve JSON envuelto en ```json … ``` o con texto antes y después: se toma el primer objeto o arreglo JSON.
- Fechas inválidas («2026-02-30») u horas fuera de rango en la respuesta: ese campo queda vacío, no rompe.
- Editar el texto de la carga rápida después de «Entender con IA»: se vuelve al intérprete propio (no queda pegado un resultado viejo).
- Cerrar el diálogo mientras la IA piensa: el resultado tardío se descarta.
- Pasos sugeridos vacíos, repetidos o de más de 200 caracteres: se descartan; como mucho 10.

---

### Task 1: Usos nuevos y lectura de respuestas

**Files:**
- Modify: `src/Acordate/Models/ConexionIa.cs`, `src/Acordate/Services/Ia/IaService.cs`, `src/Acordate/Components/Configuracion/SeccionIa.razor`
- Create: `src/Acordate/Services/Ia/RespuestasIa.cs`
- Test: `tests/Acordate.Tests/Services/RespuestasIaTests.cs`, `tests/Acordate.Tests/Services/IaServiceTests.cs`, `tests/Acordate.Tests/Pages/ConfiguracionPageTests.cs`

**Interfaces:**
- Produces:
  - `ConexionIa`: `bool EntenderCargaRapida`, `bool SugerirPasos`, `bool FechasEnNotas` (los tres `false` por defecto).
  - `IaService`: `bool UsoCargaRapida`, `bool UsoSugerirPasos`, `bool UsoFechasNotas` (conectada y prendido); `Task GuardarUsosAsync(Func<ConexionIa, ConexionIa> cambio)`.
  - `RespuestasIa`: `static string Hoy(DateOnly hoy)` («sábado 2026-12-12»); `static string InstruccionesCarga(DateOnly hoy)`; `static string InstruccionesPasos`; `static string InstruccionesFechas(DateOnly hoy)`; `static CargaRapida? LeerCarga(string respuesta)`; `static IReadOnlyList<string> LeerPasos(string respuesta)`; `static IReadOnlyList<SugerenciaNota> LeerFechas(string respuesta)`; `const string Invalida = "La IA no devolvió una respuesta válida."`.
  - JSON de la carga: `{"titulo": string, "fecha": "yyyy-MM-dd"|null, "hora": "HH:mm"|null, "importancia": "baja"|"media"|"alta"|"urgente"|null}`; tipo: Importante si hay fecha o importancia ≥ alta, si no General.
  - JSON de las fechas: arreglo de `{"linea": string, "titulo": string, "fecha": "yyyy-MM-dd", "hora": "HH:mm"|null}`; sin fecha válida se descarta.

- [ ] **Step 1: Tests** de `RespuestasIa`: `LeerCarga_JsonLimpio`, `LeerCarga_ConBloqueDeCodigoYTextoAlrededor`, `LeerCarga_FechaInvalida_QuedaSinFecha`, `LeerCarga_HoraInvalida_QuedaSinHora`, `LeerCarga_SinTitulo_EsNull`, `LeerCarga_NoEsJson_EsNull`; `LeerPasos_UnaLineaPorPaso_SinVinetasNiNumeros` («- a», «2. b», «• c» → a, b, c), `LeerPasos_DescartaVaciosRepetidosYLargos_MaximoDiez`; `LeerFechas_Arreglo`, `LeerFechas_DescartaSinFecha`, `LeerFechas_NoEsJson_Vacio`; `Hoy_DiceElDiaEnCastellano`. En `IaServiceTests`: `UsosNuevos_ArrancanApagados`, `GuardarUsos_PrendeUno`. En `ConfiguracionPageTests`: `Ia_Conectada_MuestraLosCuatroUsos` (`ia-uso-mejorar-notas`, `ia-uso-carga-rapida`, `ia-uso-sugerir-pasos`, `ia-uso-fechas-notas`), `Ia_PrenderUso_LoGuarda` (carga rápida).
- [ ] **Step 2: Correr y ver que fallan.**
- [ ] **Step 3: Implementar.** Para encontrar el JSON: desde el primer `{` o `[` (según lo esperado) hasta el último `}` o `]`. Leer con `JsonDocument`, campos opcionales, sin excepciones hacia afuera.
- [ ] **Step 4: Correr y ver que pasan**, y la suite completa.
- [ ] **Step 5: Commit** `feat: usos de IA para la carga rápida, los pasos y las fechas`.

### Task 2: «Entender con IA» en la carga rápida

**Files:**
- Modify: `src/Acordate/Components/Recordatorios/CargaRapidaDialogo.razor` (+ `.razor.css` si hace falta)
- Test: `tests/Acordate.Tests/Components/CargaRapidaIaTests.cs`

**Interfaces:**
- Consumes: `IaService.UsoCargaRapida`, `IaService.CompletarAsync`, `RespuestasIa.InstruccionesCarga`, `RespuestasIa.LeerCarga`.

- [ ] **Step 1: Tests** (IA simulada): `SinUso_NoHayBoton` (`entender-ia` ausente con la IA desconectada o el uso apagado); `ConUso_BotonSoloConTexto`; `EntenderConIa_ActualizaVistaPrevia_YCreaConEso` (la IA devuelve `{"titulo":"Llamar a la abuela","fecha":"2026-12-19","hora":"16:00"}` → la vista previa muestra «Llamar a la abuela» y la fecha; `crear-rapido` guarda ese recordatorio); `EditarTexto_DescartaLoDeLaIa`; `RespuestaInvalida_MuestraError_YNoCambiaNada`; `ErrorDeIa_SeMuestra`; `MasOpciones_UsaLoDeLaIa` (Nuevo recordatorio abre el diálogo con el título y la fecha de la IA); la instrucción mandada contiene la fecha de hoy y el texto mandado es lo escrito.
- [ ] **Step 2: Correr y ver que fallan.**
- [ ] **Step 3: Implementar.** Botón «✨ Entender con IA» al lado de «Más opciones», visible con el uso prendido y texto no vacío; mientras piensa dice «Pensando…» y está deshabilitado. `Carga` devuelve la carga de la IA si existe y el texto no cambió desde el pedido; los `#tags` escritos se conservan (se agregan a la carga de la IA). Un aviso chico «Entendido con IA» en la vista previa. Al cerrar el diálogo se cancela el pedido.
- [ ] **Step 4: Correr y ver que pasan**, y la suite completa.
- [ ] **Step 5: Commit** `feat: entender la carga rápida con IA`.

### Task 3: «Sugerir pasos» en la checklist

**Files:**
- Modify: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (+ `.razor.css`)
- Test: `tests/Acordate.Tests/Components/DialogoRecordatorioTests.cs`

**Interfaces:**
- Consumes: `IaService.UsoSugerirPasos`, `RespuestasIa.InstruccionesPasos`, `RespuestasIa.LeerPasos`.

- [ ] **Step 1: Tests:** `SugerirPasos_SinUso_NoHayBoton`; `SugerirPasos_SinTitulo_Deshabilitado`; `SugerirPasos_MuestraPropuestaTildada` (IA devuelve «Reservar\nComprar torta» → `paso-sugerido-0/1` tildados); `SugerirPasos_AgregaSoloLosElegidos` (destildar uno, `agregar-pasos` → solo el otro en la checklist); `SugerirPasos_Cancelar_NoAgregaNada`; `SugerirPasos_NoRepiteLosQueYaEstan`; lo mandado es el título y la descripción.
- [ ] **Step 2: Correr y ver que fallan.**
- [ ] **Step 3: Implementar.** Dentro de la sección «Checklist», un botón «✨ Sugerir pasos»; la propuesta es una lista con casillas (todas tildadas), «Agregar los elegidos» y «Cancelar». No guarda: se suma a la checklist del formulario, que se guarda con «Guardar» como siempre.
- [ ] **Step 4: Correr y ver que pasan**, y la suite completa.
- [ ] **Step 5: Commit** `feat: sugerir pasos con IA`.

### Task 4: «Buscar fechas con IA» en las notas y docs

**Files:**
- Modify: `src/Acordate/Components/Notas/EditorNota.razor` (+ `.razor.css`), `docs/diseno.md`, `docs/mejoras.md`
- Test: `tests/Acordate.Tests/Components/NotasIaTests.cs`

**Interfaces:**
- Consumes: `IaService.UsoFechasNotas`, `RespuestasIa.InstruccionesFechas`, `RespuestasIa.LeerFechas`, la apertura de recordatorio que ya usan las sugerencias (`AbrirRecordatorioAsync`).

- [ ] **Step 1: Tests:** `BuscarFechas_SinUso_NoHayBoton`; `BuscarFechas_SumaSugerencias` (IA devuelve una fecha para «la semana que viene llamar a Juan» → aparece `sugerencia-ia-0` con «Llamar a Juan»); `BuscarFechas_NoRepiteLasQueYaSugiereElIntérprete` (misma línea que una sugerencia sin IA → no se duplica); `SugerenciaIa_AbreElRecordatorioConEsaFecha`; `BuscarFechas_NotaVacia_NoLlamaALaIa`; `BuscarFechas_Error_SeMuestra`; `EditarLaNota_BorraLasSugerenciasDeIa` (se vuelven a pedir).
- [ ] **Step 2: Correr y ver que fallan.**
- [ ] **Step 3: Implementar.** Botón «✨ Buscar fechas con IA» en la zona de sugerencias (visible con el uso prendido y la nota con texto, haya o no sugerencias sin IA). Las sugerencias de la IA se muestran con ✨ al lado de las otras y desaparecen al cambiar el texto.
- [ ] **Step 4: Correr y ver que pasan**, y la suite completa.
- [ ] **Step 5: Docs:** `docs/diseno.md` §10 (notas), §8 (checklist / carga rápida), §11.3 y §13 (IA) — C2 hecha; `docs/mejoras.md` — C2 ✅.
- [ ] **Step 6: Commit** `feat: buscar fechas con IA en las notas`.
