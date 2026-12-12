# Tanda B — notas con formato — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Notas con formato (Quill), tildables desde la tarjeta, y líneas de una nota que se convierten en recordatorios.

**Architecture:** La nota guarda el Delta de Quill en `Nota.Formato` y su texto plano en `Nota.Cuerpo`. `DocumentoNota` (C#, puro) lee el Delta en líneas con tramos, convierte notas viejas y alterna tildes; las tarjetas lo dibujan con Blazor. El editor es Quill vía un módulo JS chico. Las sugerencias usan `InterpreteRapido`.

**Tech Stack:** Blazor WASM, MudBlazor 9, Quill 2.0.3, xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-11-acordate-tanda-b-design.md`

## Global Constraints

- Quill **2.0.3**, copiado en `src/Acordate/wwwroot/lib/quill/` (`quill.js`, `quill.snow.css`, `LICENSE`), desde `https://registry.npmjs.org/quill/-/quill-2.0.3.tgz`. Sin CDN.
- Formatos permitidos en Quill y en el dibujo: `header` (1, 2), `bold`, `italic`, `underline`, `strike`, `list` (`bullet`, `ordered`, `checked`, `unchecked`), `link`. Todo lo demás se ignora.
- Enlaces solo `http:`, `https:`, `mailto:`.
- Nunca `MarkupString` con contenido de una nota.
- `Cuerpo` siempre igual al texto plano del documento (sin `\n` final de Quill).
- Textos en español rioplatense.

## Review Focus

1. Nota vieja con `- ` y líneas vacías → la tarjeta se ve igual que antes y el editor la abre como viñetas → tests `Leer_NotaVieja_GuionesSonVinetas`, `DesdeTextoPlano_GuionesPasanALista` (Tarea 1).
2. Delta con un enlace `javascript:` o un atributo desconocido → se muestra como texto sin enlace → test `Leer_EnlaceInseguro_QuedaComoTexto` (Tarea 1).
3. Tildar desde la tarjeta una nota abierta en el editor no pisa lo que se escribe → el editor relee la nota al abrir; tildar desde la tarjeta solo es posible con el diálogo cerrado (la tarjeta queda debajo del diálogo modal). Test `TildarDesdeTarjeta_GuardaYReordenaNada` (Tarea 2).
4. Cerrar el editor enseguida después de escribir guarda `Formato` y `Cuerpo` juntos → test `AlCambiar_LuegoCerrar_GuardaFormatoYTexto` (Tarea 3).
5. Línea con solo hora no es sugerencia; línea con día sí, y desaparece después de crear el recordatorio → tests `Sugerencias_SoloLineasConDia`, `Sugerencia_CrearRecordatorio_Desaparece` (Tarea 4).

---

### Task 1: Documento de la nota

**Files:**
- Modify: `src/Acordate/Models/Nota.cs` (agregar `public string? Formato { get; set; }`)
- Create: `src/Acordate/Services/DocumentoNota.cs`
- Test: `tests/Acordate.Tests/Services/DocumentoNotaTests.cs`

**Interfaces — Produces:**
- `enum TipoLinea { Texto, Titulo, Subtitulo, Vineta, Numerada, Tildable }`
- `record Tramo(string Texto, bool Negrita = false, bool Cursiva = false, bool Subrayado = false, bool Tachado = false, string? Enlace = null)`
- `record LineaNota(TipoLinea Tipo, IReadOnlyList<Tramo> Tramos, bool Tildada = false)` — reemplaza al `LineaNota(bool EsVineta, string Texto)` de `FormatoNota` (borrar `FormatoNota.Lineas`; actualizar sus usos y tests).
- `static class DocumentoNota`:
  - `IReadOnlyList<LineaNota> Leer(Nota n)` — desde `Formato` si hay; si no, desde `Cuerpo` (líneas con `-` → `Vineta`, el resto `Texto`).
  - `string DesdeTextoPlano(string cuerpo)` → Delta JSON (`{"ops":[...]}`) con las líneas `-` como `list: bullet`.
  - `string TextoPlano(string formato)` — concatena los `insert` de texto, sin el `\n` final.
  - `string AlternarTilde(string formato, int linea)` — la línea `linea` (0-based, contando todas) pasa `checked`↔`unchecked`; otra línea o índice fuera de rango → igual.
- Ops con `insert` no texto (imágenes, embeds) se ignoran. Formato inválido (JSON roto) → se lee como nota vieja desde `Cuerpo`.

- [ ] **Step 1: Failing tests** — `Leer_NotaVieja_GuionesSonVinetas`, `Leer_DeltaConFormatos` (título, subtítulo, negrita+cursiva en un tramo, tachado, subrayado, numerada, tildada y sin tildar), `Leer_EnlaceInseguro_QuedaComoTexto` (`javascript:alert(1)` → `Enlace == null`; `https://x.com` se conserva), `Leer_FormatoRoto_UsaCuerpo`, `DesdeTextoPlano_GuionesPasanALista`, `TextoPlano_SinSaltoFinal`, `AlternarTilde_SoloLaLineaPedida`.
- [ ] **Step 2: Run** — `dotnet test Acordate.slnx --filter "FullyQualifiedName~DocumentoNota"` → FAIL (no compila).
- [ ] **Step 3: Implement** con `System.Text.Json` (`JsonNode`). Una línea de Delta termina en un `insert` con `\n`; los atributos de ese `\n` son los de la línea.
- [ ] **Step 4: Run the whole suite** → PASS.
- [ ] **Step 5: Commit** — `feat: documento de nota con formato (Delta de Quill)`

### Task 2: Tarjetas con formato y tildar desde la tarjeta

**Files:**
- Modify: `src/Acordate/Components/Notas/TarjetaNota.razor` (+ `.css`), `src/Acordate/Services/NotasService.cs`, `src/Acordate/Pages/Notas.razor`
- Test: `tests/Acordate.Tests/Components/TarjetaNotaTests.cs` (crear o agregar), `tests/Acordate.Tests/Services/NotasServiceTests.cs`

**Interfaces:**
- Consumes: Tarea 1.
- Produces: `NotasService.AlternarTildeAsync(Guid id, int linea)` — aplica `DocumentoNota.AlternarTilde` y guarda; **no** cambia `ActualizadoEn` (tildar no reordena la grilla). `TarjetaNota`: `[Parameter] EventCallback<int> AlTildar`; cada tildable es un `<button role="checkbox" aria-checked data-test="tilde-{linea}">` con `@onclick:stopPropagation`.

- [ ] **Step 1: Failing tests** — tarjeta: `Tarjeta_DibujaFormatos` (`h`/`strong`/`em`/`u`/`s`, enlace con `target=_blank rel=noopener`), `Tarjeta_TildarNoAbreLaNota` (click en `tilde-2` → `AlTildar(2)`, `AlAbrir` no). Servicio: `TildarDesdeTarjeta_GuardaYReordenaNada`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.** Tildados: tachados y apagados. Notas vieja sigue igual a la vista.
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Commit** — `feat: tarjetas de notas con formato y tildables`

### Task 3: Editor Quill

**Files:**
- Create: `src/Acordate/wwwroot/lib/quill/{quill.js,quill.snow.css,LICENSE}` (del tarball, `dist/quill.js`, `dist/quill.snow.css`), `src/Acordate/wwwroot/js/acordate-editor.js`
- Modify: `src/Acordate/wwwroot/index.html` (cargar `lib/quill/quill.snow.css`, `lib/quill/quill.js`, `js/acordate-editor.js`), `src/Acordate/wwwroot/service-worker*.js` si lista archivos a mano, `src/Acordate/Components/Notas/EditorNota.razor` (+ `.css`), `src/Acordate/wwwroot/css/acordate.css` (Quill en claro/oscuro con `--ac-*`)
- Test: `tests/Acordate.Tests/Components/EditorNotaTests.cs` (agregar)

**Interfaces:**
- `acordateEditor.crear(elemento, formato, dotnet)` — crea Quill (`theme: 'snow'`, `formats` de Global Constraints, barra: título/subtítulo/texto, B I U S, viñetas/numerada/tildable, enlace, quitar formato, y un botón «Crear recordatorio»). En `text-change` llama `dotnet.invokeMethodAsync('AlCambiar', JSON.stringify(quill.getContents()), quill.getText())`. El botón llama `dotnet.invokeMethodAsync('AlCrearRecordatorio', textoDeLaLineaDelCursor)`.
- `acordateEditor.destruir(elemento)`.
- `EditorNota`: `[JSInvokable] Task AlCambiar(string formato, string texto)` → `_n.Formato = formato; _n.Cuerpo = texto.TrimEnd('\n')` + guardado diferido existente. Pasa a Quill `Formato ?? DocumentoNota.DesdeTextoPlano(Cuerpo)`. El `textarea` desaparece; el `data-test="cuerpo-nota"` va en el contenedor del editor. `[JSInvokable] Task AlCrearRecordatorio(string linea)` se implementa en la Tarea 4 (acá puede quedar sin hacer nada).

- [ ] **Step 1: Download Quill** — bajar el tarball, verificar `package/package.json` version `2.0.3` y licencia BSD-3, copiar los tres archivos.
- [ ] **Step 2: Failing tests** — `Editor_NotaVieja_PasaElDeltaConvertido` (JSInterop: `acordateEditor.crear` recibe el Delta de `DesdeTextoPlano`), `AlCambiar_LuegoCerrar_GuardaFormatoYTexto`, `Editor_AlCerrar_DestruyeQuill`. Actualizar los tests que escribían en el `textarea` para que usen `AlCambiar`.
- [ ] **Step 3: Run** → FAIL.
- [ ] **Step 4: Implement.**
- [ ] **Step 5: Whole suite** → PASS.
- [ ] **Step 6: Browser check** (reiniciar el servidor): escribir con cada formato, tildar, pegar texto de otro lado, modo oscuro, cerrar y reabrir; la tarjeta muestra lo mismo; la búsqueda encuentra texto en negrita; sin errores en consola.
- [ ] **Step 7: Commit** — `feat: editor de notas con formato (Quill)`

### Task 4: Nota → recordatorio

**Files:**
- Modify: `src/Acordate/Services/CargaRapida.cs` (`CargaRapida` suma `public bool DiaExplicito { get; init; }`, true cuando el texto nombró un día: hoy/mañana/pasado/día de semana/«en N días»/fecha), `src/Acordate/Components/Notas/EditorNota.razor` (+ `.css`)
- Create: `src/Acordate/Services/SugerenciasNota.cs`
- Test: `tests/Acordate.Tests/Services/SugerenciasNotaTests.cs`, `tests/Acordate.Tests/Services/InterpreteRapidoTests.cs` (agregar), `tests/Acordate.Tests/Components/EditorNotaTests.cs` (agregar)

**Interfaces:**
- `record SugerenciaNota(int Linea, string TextoLinea, CargaRapida Carga)`
- `SugerenciasNota.Buscar(string textoPlano, DateOnly hoy, TimeOnly ahora)` → una por línea no vacía cuyo `Interpretar(...).DiaExplicito` es true, en orden. Líneas de más de 200 caracteres se saltean.
- Abrir el recordatorio: `AbrirRecordatorio.NuevoAsync(Dialogos, carga.Tipo, carga.Fecha, carga.Hora, carga.Titulo, carga.Repeticion, carga.Importancia)`; si devuelve true, la sugerencia se oculta (set en memoria por `TextoLinea`).

- [ ] **Step 1: Failing tests** — intérprete: `DiaExplicito` true para «mañana pagar», «viernes 18 turno», «20/12 luz»; false para «a las 9 llamar» y «comprar pan». Sugerencias: `Sugerencias_SoloLineasConDia`. Editor: `Editor_MuestraSugerencias` (nota con «viernes 18 turno médico» → chip con «Turno médico»), `Sugerencia_CrearRecordatorio_Desaparece` (click → diálogo de recordatorio con el título; guardar → el chip ya no está), `AlCrearRecordatorio_AbreElDialogoConLaLinea`.
- [ ] **Step 2: Run** → FAIL.
- [ ] **Step 3: Implement.** Las sugerencias se recalculan desde `Cuerpo` en cada `AlCambiar`.
- [ ] **Step 4: Whole suite** → PASS.
- [ ] **Step 5: Update docs** — `docs/diseno.md` §10 (formato, tildables, sugerencias) y `docs/mejoras.md` (tanda B hecha, la corrección sobre backup/HTML).
- [ ] **Step 6: Browser check** — nota con «viernes 18 turno médico» → sugerencia → diálogo cargado → guardar → aparece en el Calendario; «Crear recordatorio» desde la barra con el cursor en otra línea.
- [ ] **Step 7: Commit** — `feat: sugerir recordatorios desde las notas`
