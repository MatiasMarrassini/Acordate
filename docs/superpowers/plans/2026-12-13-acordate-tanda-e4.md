# Tanda E4 (contenido) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Plantillas de recordatorios, notas con imágenes y color de texto, descripción con formato, exportar a .ics e imprimir el calendario (mejoras 23–25).

**Architecture:** Las plantillas viven en `Configuracion.Plantillas` (así entran en el backup sin cambiar su versión). El editor Quill gana `color` e `image` (solo en notas) y un modo «descripción» sin imágenes ni botones propios de notas. La exportación .ics reutiliza `MapeoRecordatorio.Rrule`. La impresión es CSS `@media print`.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9.15, Quill 2.0.3, bUnit, xUnit.

**Spec:** docs/superpowers/specs/2026-12-12-acordate-tanda-e-design.md (E4)

## Global Constraints
- Imágenes: achicadas a 1280 px como JPEG; si quedan de más de 400 KB no se agregan y se avisa.
- Color de texto: paleta de 6.
- Descripción con formato: se guarda formato y texto plano; Google, búsqueda y tarjetas usan el texto plano.
- .ics: recordatorios con fecha (rutinas y repeticiones como RRULE), sin eventos traídos de Google.
- Impresión: vista actual del calendario, blanco y negro legible.

## Review Focus
1. Una plantilla con etiquetas borradas después: al usarla no aparecen etiquetas fantasma.
2. Importar un backup viejo sin `Plantillas`: no rompe.
3. Una nota con imagen: la tarjeta y la búsqueda siguen funcionando (la imagen no entra en el texto plano).
4. Un recordatorio con descripción vieja (solo texto): se ve y se edita igual.
5. .ics: caracteres especiales (comas, punto y coma, saltos de línea) escapados; líneas largas plegadas.

---

### Task 1: Plantillas
**Files:** `Models/Plantilla.cs`, `Models/Configuracion.cs`, `Services/Plantillas.cs`, `Components/Recordatorios/DialogoRecordatorio.razor` (`PlantillaInicial`), `AbrirRecordatorio.NuevoAsync(..., Plantilla? plantilla)`, `VerRecordatorio.razor` («Guardar como plantilla», data-test `guardar-plantilla`), `CargaRapidaDialogo.razor` (ítems `plantilla-{Nombre}` en «Más opciones»), `Pages/Recordatorios.razor` (menú `desde-plantilla`), `Components/Configuracion/SeccionPlantillas.razor` (renombrar `nombre-plantilla-{Nombre}`, borrar `borrar-plantilla-{Nombre}`).
**Tests:** `PlantillasTests` (Desde copia los campos sin fechas, checklist sin tildar; Aplicar da ítems nuevos y filtra etiquetas inexistentes); diálogo con plantilla precargada; guardar como plantilla desde la vista; renombrar y borrar en Configuración.

### Task 2: Notas con imágenes y color; descripción con formato
**Files:** `wwwroot/js/acordate-editor.js` (formatos `color`, `image`; botón imagen; pegado; achicar con canvas), `Services/DocumentoNota.cs` (color en la paleta; imagen como bloque; texto plano sin imágenes), `Components/Notas/TarjetaNota.razor`, `Models/Recordatorio.cs` (`DescripcionFormato`), `Components/EditorTexto.razor` (editor de la descripción), `DialogoRecordatorio.razor`, `VerRecordatorio.razor`.
**Tests:** `DocumentoNotaTests` (color de la paleta se lee, color fuera de la paleta se ignora, imagen no entra en el texto plano, imagen solo `data:image/`); la vista muestra la descripción con formato; una descripción vieja sin formato se ve igual.

### Task 3: Exportar .ics e imprimir
**Files:** `Services/ExportarIcs.cs`, `Components/Configuracion/SeccionDatos.razor` (`exportar-ics`), `Pages/Calendario.razor` (`imprimir`), `wwwroot/css/acordate.css` (`@media print`).
**Tests:** `ExportarIcsTests` (todo el día con fin exclusivo, con hora en hora local, RRULE de rutina, sin eventos de Google, escape y plegado, varios días).
