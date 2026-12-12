# Tanda C1 — Conexión con IA y «Mejorar con IA» en notas — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Conectar Acordate a Gemini, OpenAI o Claude con la clave del usuario y ofrecer «Mejorar con IA» en el editor de notas, con vista previa.

**Architecture:** Un `IClienteIa` con tres implementaciones (Gemini y OpenAI por `HttpClient`, Claude por el SDK oficial `Anthropic`), elegidas por `IaService` según `ConexionIa`. `ConexionIa` se guarda aparte de `Configuracion` (almacén `config`, clave `"ia"`) para que no entre en el backup. Configuración suma la categoría «IA»; el editor de notas suma un botón de Quill que abre un panel Blazor de vista previa.

**Tech Stack:** .NET 10 Blazor WASM, MudBlazor 9.15, Quill 2.0.3, xUnit + bUnit 2.15, paquete NuGet `Anthropic`.

**Spec:** `docs/superpowers/specs/2026-12-12-acordate-tanda-c-design.md`

## Global Constraints

- La IA no aparece en ningún lado hasta conectarla: sin conexión probada, ni la categoría muestra usos ni el editor muestra el botón.
- La clave nunca va al backup, al repo ni a logs; «Borrar todos los datos» la borra.
- Nada se reemplaza sin pasar por la vista previa.
- Se manda solo el texto que se mejora y las instrucciones de la acción.
- Claude: modelo sugerido `claude-opus-5-5`, `effort: low`, sin `temperature`, beta `server-side-fallback-2026-07-01` con `fallbacks: "default"`, encabezado `anthropic-dangerous-direct-browser-access: true`.
- Tiempo máximo por pedido: 30 s.
- Textos de error exactos del diseño, sección «Errores».
- Los tests nunca llaman a un proveedor real.

## Review Focus

- Una clave con espacios o saltos de línea pegados al copiar: se recorta antes de usar y guardar.
- Cerrar la nota o el panel mientras la IA está pensando: el resultado tardío se descarta y no toca la nota.
- Selección vacía o que es solo espacios: se trabaja sobre toda la nota; una nota vacía no llama a la IA.
- Un backup importado no trae ni borra la conexión de IA.
- Respuesta de la IA vacía o solo espacios: se muestra «La IA no devolvió texto.» y no se ofrece Reemplazar.

---

### Task 1: Modelo, almacenamiento y clientes de IA

**Files:**
- Create: `src/Acordate/Models/ConexionIa.cs`, `src/Acordate/Services/Ia/IClienteIa.cs`, `src/Acordate/Services/Ia/ClienteGemini.cs`, `src/Acordate/Services/Ia/ClienteOpenAi.cs`, `src/Acordate/Services/Ia/ClienteClaude.cs`, `src/Acordate/Services/Ia/IaService.cs`, `src/Acordate/Storage/IAlmacenIa.cs`, `src/Acordate/Storage/AlmacenIaIndexedDb.cs`, `src/Acordate/Storage/AlmacenIaEnMemoria.cs`
- Modify: `src/Acordate/Program.cs` (registro), `src/Acordate/Acordate.csproj` (paquete `Anthropic`), `src/Acordate/Services/BackupService.cs` (borrar todo también borra `"ia"`)
- Test: `tests/Acordate.Tests/Services/IaServiceTests.cs`, `tests/Acordate.Tests/Services/ClientesIaTests.cs`, `tests/Acordate.Tests/Fakes/ClienteIaFalso.cs`

**Interfaces:**
- Produces:
  - `enum ProveedorIa { Gemini, OpenAi, Claude }`
  - `class ConexionIa { ProveedorIa Proveedor; string Clave = ""; string Modelo = ""; bool Probada; bool MejorarNotas = true; }`
  - `interface IClienteIa { Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct); }` — lanza `ErrorIa`.
  - `sealed class ErrorIa(string mensaje) : Exception(mensaje)` con los textos del diseño.
  - `IaService`: `ConexionIa? Actual`, `bool Conectada` (= `Actual is { Probada: true }`), `bool UsoMejorarNotas`, `event Action? Cambio`, `Task InicializarAsync()`, `Task<string?> ProbarYGuardarAsync(ConexionIa c)` (null si salió bien, si no el mensaje de error), `Task DesconectarAsync()`, `Task GuardarUsosAsync(bool mejorarNotas)`, `Task<string> CompletarAsync(string instrucciones, string texto, CancellationToken ct)`.
  - `static string IaService.ModeloSugerido(ProveedorIa p)`.
  - `Func<ConexionIa, IClienteIa>` registrado en DI como fábrica (los tests la reemplazan por `ClienteIaFalso`).

- [ ] **Step 1: Confirmar ids de modelos sugeridos** para Gemini y OpenAI en la documentación de cada proveedor (el económico vigente para texto) y fijarlos en `ModeloSugerido`. Claude: `claude-opus-5-5`. Ledger: `Ruling:` con los ids elegidos y la fuente.

- [ ] **Step 2: Tests de `IaService`** (`IaServiceTests`), con `AlmacenIaEnMemoria` y `ClienteIaFalso` (devuelve un texto fijo o lanza un `ErrorIa` configurado):
  - `Probar_BienGuarda_YQuedaConectada` → `ProbarYGuardarAsync` devuelve null, `Conectada` true, almacén tiene la conexión con `Probada = true`.
  - `Probar_Error_NoGuarda` → devuelve el mensaje del `ErrorIa`, `Conectada` false, almacén vacío.
  - `Probar_ClaveConEspacios_SeRecorta` → guarda `"abc"` para `"  abc\n"`.
  - `Desconectar_BorraClaveYUsos` → `Actual` null, almacén vacío.
  - `GuardarUsos_ApagaMejorarNotas` → `UsoMejorarNotas` false.
  - `Completar_SinConexion_Lanza` → `ErrorIa`.
- [ ] **Step 3: Tests de clientes** (`ClientesIaTests`) con un `HttpMessageHandler` falso que guarda el pedido y devuelve una respuesta armada:
  - `Gemini_ArmaPedido` → POST a `…/v1beta/models/{modelo}:generateContent`, encabezado `x-goog-api-key`, el texto en `contents`; devuelve el texto de `candidates[0].content.parts[0].text`.
  - `OpenAi_ArmaPedido` → POST a `https://api.openai.com/v1/chat/completions`, `Authorization: Bearer <clave>`, mensajes system + user; devuelve `choices[0].message.content`.
  - `Errores_SeTraducen` (Theory sobre Gemini y OpenAI): 401/403 → texto de clave inválida; 429 → cuota; 500 → «La IA devolvió un error (código 500).»; excepción de red o timeout → sin conexión.
  - `Claude_RespuestaRechazada_LanzaRechazo`: si el SDK permite inyectar el `HttpClient`, con el mismo handler (stop_reason `refusal`) → texto de rechazo. Si no lo permite, `Ruling:` y se cubre en el navegador.
- [ ] **Step 4: Correr y ver que fallan** — `.superpowers/sdd/t.sh "FullyQualifiedName~IaService|FullyQualifiedName~ClientesIa"`. Expected: errores de compilación por tipos inexistentes.
- [ ] **Step 5: Implementar.** Agregar `Anthropic` con `dotnet add src/Acordate package Anthropic`. `ClienteClaude` usa `client.Beta.Messages.Create` con `Model`, `MaxTokens = 4096`, `OutputConfig.Effort = Low`, `Betas = ["server-side-fallback-2026-07-01"]`, `Fallbacks = new Default()`, el encabezado de navegador, y revisa `StopReason == "refusal"` antes de leer el texto. Timeout de 30 s con `CancellationTokenSource.CancelAfter`. `AlmacenIaIndexedDb` usa `getEstado/putEstado` con clave `"ia"`. `BackupService` al borrar todo borra `"ia"`; al importar no la toca (test: `Importar_NoTocaLaConexionIa`, `BorrarTodo_BorraLaConexionIa` en `BackupServiceTests`).
- [ ] **Step 6: Correr y ver que pasan**, después la suite completa. Expected: todo verde.
- [ ] **Step 7: Commit** `feat: conexión con IA (Gemini, OpenAI o Claude)`.

### Task 2: Configuración → IA

**Files:**
- Create: `src/Acordate/Components/Configuracion/SeccionIa.razor` (+ `.razor.css`)
- Modify: `src/Acordate/Pages/Configuracion.razor` (categoría `("ia", "IA", Icons.Material.Outlined.AutoAwesome)` antes de «Datos»)
- Test: `tests/Acordate.Tests/Pages/ConfiguracionPageTests.cs`

**Interfaces:**
- Consumes: `IaService` (tarea 1).

- [ ] **Step 1: Tests** (con `ClienteIaFalso`):
  - `Ia_SinConexion_NoMuestraUsos` → hay `data-test=ia-proveedor-gemini|openai|claude`, `ia-clave`, `ia-modelo`, `ia-probar`, el aviso `ia-aviso`; no hay `ia-usos`.
  - `Ia_ElegirProveedor_CompletaModeloSugerido` → clic en `ia-proveedor-claude` deja `ia-modelo` en `claude-opus-5-5`; no pisa un modelo ya escrito a mano en ese mismo proveedor.
  - `Ia_ProbarBien_MuestraConectadoYUsos` → `ia-estado` dice «✓ Conectado», aparece `ia-usos` con `ia-uso-mejorar-notas` tildado.
  - `Ia_ProbarMal_MuestraError` → `ia-error` con el mensaje; sin `ia-usos`.
  - `Ia_Desconectar_VuelveAlInicio` → tras `ia-desconectar`, sin `ia-usos` y con la clave vacía.
  - `Ia_ClaveOculta_YMostrar` → `ia-clave` es `type=password`; `ia-mostrar-clave` lo pasa a `text`.
- [ ] **Step 2: Correr y ver que fallan.**
- [ ] **Step 3: Implementar `SeccionIa`** siguiendo el estilo de `SeccionDiseno` (radios con `aria-checked` como texto `"true"/"false"`). Enlaces «Cómo conseguirla»: `https://aistudio.google.com/apikey`, `https://platform.openai.com/api-keys`, `https://console.anthropic.com/settings/keys`, con `target=_blank rel=noopener`. Texto del aviso tal como el diseño. Mientras prueba, el botón dice «Probando…» y está deshabilitado.
- [ ] **Step 4: Correr y ver que pasan**, después la suite completa.
- [ ] **Step 5: Commit** `feat: apartado IA en Configuración`.

### Task 3: «Mejorar con IA» en el editor de notas

**Files:**
- Create: `src/Acordate/Services/Ia/AccionesIa.cs`, `src/Acordate/Components/Notas/PanelMejorarIa.razor` (+ `.razor.css`)
- Modify: `src/Acordate/wwwroot/js/acordate-editor.js`, `src/Acordate/Components/Notas/EditorNota.razor`
- Test: `tests/Acordate.Tests/Services/AccionesIaTests.cs`, `tests/Acordate.Tests/Components/EditorNotaTests.cs`

**Interfaces:**
- Consumes: `IaService.Conectada`, `IaService.UsoMejorarNotas`, `IaService.CompletarAsync`, `IaService.Cambio`.
- Produces:
  - `enum AccionIa { Corregir, Aclarar, Resumir, PasarALista }`, `static string AccionesIa.Instrucciones(AccionIa a)`, `static string AccionesIa.Nombre(AccionIa a)` («Corregir», «Hacer más claro», «Resumir», «Pasar a lista»).
  - JS: `crear(elemento, formato, dotnet, conIa)` agrega el botón `.ql-ia` solo si `conIa`; su handler llama `dotnet.invokeMethodAsync("AlMejorarConIa", textoSeleccionadoOTodo, haySeleccion)`. `export function aplicarIa(elemento, texto, modo, comoLista)` con `modo` = `"reemplazar"` | `"insertar"`, que actúa sobre la selección guardada al abrir el panel (o toda la nota) y dispara el cambio normal (`AlCambiar`).
  - `[JSInvokable] Task AlMejorarConIa(string texto, bool haySeleccion)` en `EditorNota`.

- [ ] **Step 1: Tests de `AccionesIa`**: cada acción tiene instrucciones no vacías que piden responder solo con el texto; `PasarALista` pide una línea por ítem sin viñetas.
- [ ] **Step 2: Tests de `EditorNota`** (bUnit, JS en modo Loose, `ClienteIaFalso`):
  - `SinIa_NoPasaConIaAlEditor` → la llamada `crear` recibe `conIa = false`.
  - `ConIa_PasaConIa` → `conIa = true` con conexión probada y uso prendido; `false` con el uso apagado.
  - `MejorarConIa_MuestraMenuDeAcciones` → tras invocar `AlMejorarConIa("texto", true)`, aparece `panel-ia` con `ia-accion-corregir|aclarar|resumir|lista`.
  - `ElegirAccion_MuestraVistaPrevia` → la IA falsa devuelve «Texto mejorado»; aparece `ia-resultado` con ese texto y `ia-reemplazar`, `ia-insertar`, `ia-descartar`.
  - `Reemplazar_LlamaAplicarIa` → se invoca `aplicarIa` con `"reemplazar"` y el texto; el panel se cierra.
  - `Insertar_LlamaAplicarIa` → igual con `"insertar"`.
  - `Descartar_NoTocaLaNota` → no se invoca `aplicarIa`.
  - `ErrorDeIa_SeMuestra` → `ia-error` con el texto del `ErrorIa`, sin `ia-reemplazar`.
  - `RespuestaVacia_NoOfreceReemplazar` → «La IA no devolvió texto.».
  - `NotaVacia_NoLlamaALaIa` → `AlMejorarConIa("   ", false)` no abre el panel ni llama a la IA.
  - `CerrarMientrasPiensa_DescartaResultado` → con una IA falsa que espera, se cierra el panel; al terminar no se invoca `aplicarIa`.
- [ ] **Step 3: Correr y ver que fallan.**
- [ ] **Step 4: Implementar.** `PanelMejorarIa` muestra «Pensando…» con «Cancelar» (cancela el `CancellationToken`). En JS, `aplicarIa` con `comoLista` inserta cada línea con formato `list: "bullet"`. El ícono del botón: destellos en SVG, con título y `aria-label` «Mejorar con IA».
- [ ] **Step 5: Correr y ver que pasan**, después la suite completa.
- [ ] **Step 6: Probar en el navegador** con la IA simulada no es posible; comprobar al menos que sin conexión la barra no tiene el botón y que la categoría IA se ve bien en modo claro y oscuro.
- [ ] **Step 7: Docs**: `docs/diseno.md` (Configuración → IA, «Mejorar con IA» en notas) y `docs/mejoras.md` (C1 hecha, C2 pendiente).
- [ ] **Step 8: Commit** `feat: mejorar notas con IA`.
