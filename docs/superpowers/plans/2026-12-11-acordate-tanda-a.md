# Acordate — Tanda A (uso diario) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Carga rápida en lenguaje natural, posponer avisos, atajos de teclado y búsqueda global.

**Architecture:** El intérprete de la carga rápida y la búsqueda son lógica pura en `Services` (tests de tabla con xUnit). Posponer extiende el estado de avisos que ya se guarda en IndexedDB. Los atajos son un listener de teclado en JS que llama a .NET, igual que `TemaJs`; la decisión de qué hace cada tecla queda en C#.

**Tech Stack:** .NET 10, Blazor WebAssembly, MudBlazor 9.15, xUnit, bUnit 2.15, `FakeTimeProvider`.

**Spec:** `docs/superpowers/specs/2026-12-11-acordate-tanda-a-design.md` (y `docs/diseno.md` como referencia general).

## Global Constraints

- Todo lo que use la hora usa `TimeProvider` (nunca `DateTime.Now`).
- Textos de la interfaz en castellano rioplatense, como el resto de la app.
- Sin dependencias nuevas (ni NuGet ni JS de terceros).
- Las búsquedas y el intérprete no distinguen mayúsculas ni tildes.
- Posponer **no** cambia la fecha del recordatorio.
- Un atajo no se dispara con foco en un campo de texto, con un diálogo abierto, ni con Ctrl, Alt o Win apretados.
- Tests primero; la suite completa (`dotnet test Acordate.slnx`) en verde al cerrar cada tarea.

## Review Focus

1. Un número que no es hora queda en el título: «pagar 2 facturas» no tiene hora → test `Interpretar_NumeroSuelto_QuedaEnElTitulo` (Tarea 1).
2. El día de la semana de hoy apunta a la semana que viene: «lunes» dicho un lunes → test `Interpretar_DiaDeLaSemanaDeHoy_EsLaProxima` (Tarea 1).
3. Un día del mes que no existe en el mes en curso pasa al próximo mes que lo tenga: «el 31» un 10 de febrero → 31 de marzo → test `Interpretar_DiaDelMesQueNoExiste_PasaAlProximoQueLoTiene` (Tarea 1).
4. Un pospuesto cuyo recordatorio se borró, finalizó o archivó antes de vencer no avisa → test `Pospuesto_RecordatorioFinalizado_NoAvisa` (Tarea 3).
5. Una tecla con foco en un campo o con un diálogo abierto no hace nada → test `Para_EnCampoOConDialogo_NoHaceNada` (Tarea 5).

---

## File Structure

| Archivo | Responsabilidad |
|---|---|
| `src/Acordate/Services/CargaRapida.cs` (nuevo) | `record CargaRapida` y `static class InterpreteRapido` |
| `src/Acordate/Components/Recordatorios/CargaRapidaDialogo.razor` + `AbrirCargaRapida.cs` (nuevos) | Diálogo de carga rápida con vista previa |
| `src/Acordate/Models/EstadoAvisos.cs`, `Models/Aviso.cs` | Pospuestos y su clave propia |
| `src/Acordate/Services/NotificacionesService.cs` | `PosponerAsync` y disparo de pospuestos |
| `src/Acordate/Services/Texto.cs` (nuevo) | Comparación sin mayúsculas ni tildes, compartida |
| `src/Acordate/Services/BusquedaGlobal.cs` (nuevo) | Búsqueda pura en recordatorios, notas y archivo |
| `src/Acordate/Components/BuscarDialogo.razor` + `AbrirBusqueda.cs` (nuevos) | Diálogo de búsqueda |
| `src/Acordate/Services/Atajos.cs` (nuevo) | Qué acción corresponde a cada tecla |
| `src/Acordate/wwwroot/js/acordate-atajos.js`, `Components/AtajosTeclado.razor`, `Components/AyudaAtajos.razor` (nuevos) | Listener de teclado y ayuda |
| `src/Acordate/Layout/Sidebar.razor`, `Layout/NavItems.cs`, `Layout/MainLayout.razor` | Ítems «Buscar» y «Nuevo», tooltips con la tecla, montar los atajos |

---

### Task 1: Intérprete de la carga rápida

**Files:**
- Create: `src/Acordate/Services/CargaRapida.cs`
- Test: `tests/Acordate.Tests/Services/InterpreteRapidoTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record CargaRapida(string Titulo, TipoRecordatorio Tipo, DateOnly? Fecha, TimeOnly? Hora, Repeticion? Repeticion, Importancia? Importancia)` en `Acordate.Services`.
  - `public static class InterpreteRapido { public static CargaRapida Interpretar(string texto, DateOnly hoy); }`

- [ ] **Step 1: Write the failing tests**

Hoy fijo: `new DateOnly(2026, 12, 9)` (miércoles). Un `[Theory]` de tabla para las fechas y horas, más casos sueltos:

```csharp
[Theory]
[InlineData("mañana 9 pagar la tarjeta", "Pagar la tarjeta", "2026-12-10", "09:00")]
[InlineData("hoy a las 21 sacar la basura", "Sacar la basura", "2026-12-09", "21:00")]
[InlineData("pasado mañana llamar al banco", "Llamar al banco", "2026-12-11", null)]
[InlineData("viernes 18hs turno médico", "Turno médico", "2026-12-11", "18:00")]
[InlineData("el próximo lunes 9:30 dentista", "Dentista", "2026-12-14", "09:30")]
[InlineData("en 3 días renovar el DNI", "Renovar el DNI", "2026-12-12", null)]
[InlineData("en 2 semanas vacuna", "Vacuna", "2026-12-23", null)]
[InlineData("el 15 pagar expensas", "Pagar expensas", "2026-12-15", null)]
[InlineData("el 5 pagar expensas", "Pagar expensas", "2027-01-05", null)]
[InlineData("20/12 cumple de Juan", "Cumple de Juan", "2026-12-20", null)]
[InlineData("3/1/2027 a la 1 viaje", "Viaje", "2027-01-03", "01:00")]
[InlineData("15 de enero renovar seguro", "Renovar seguro", "2027-01-15", null)]
[InlineData("mañana 8 de la noche cena", "Cena", "2026-12-10", "20:00")]
[InlineData("mañana al mediodía almuerzo", "Almuerzo", "2026-12-10", "12:00")]
[InlineData("Mañana 9.30 Reunión", "Reunión", "2026-12-10", "09:30")]
public void Interpretar_FechaYHora(string texto, string titulo, string? fecha, string? hora)
// Assert: Titulo == titulo; Fecha == (fecha is null ? null : DateOnly.Parse(fecha)); Hora == (hora is null ? null : TimeOnly.Parse(hora))
```

Casos sueltos, uno por test:

```csharp
Interpretar_SinNadaReconocible_EsGeneralConTodoElTexto        // "comprar yerba" → General, Titulo "Comprar yerba", sin fecha, hora, repetición ni importancia
Interpretar_ConFecha_EsImportante                             // "mañana pagar luz" → Tipo Importante
Interpretar_Urgente_EsImportanteUrgente                       // "urgente llamar a mamá" → Importante, Importancia Urgente, Titulo "Llamar a mamá", Fecha null
Interpretar_ImportanteSinFecha_EsAlta                         // "importante revisar contrato" → Importante, Importancia Alta
Interpretar_TodosLosDias_EsRutinaDiaria                       // "todos los días 8 sacar al perro" → Rutina, Repeticion(Diaria), Hora 08:00, Fecha null, Titulo "Sacar al perro"
Interpretar_LosLunesYJueves_EsRutinaSemanal                   // "los lunes y jueves 19 gimnasio" → Rutina, Semanal, Dias [Monday, Thursday], Hora 19:00
Interpretar_CadaMesEl5_EsRutinaMensual                        // "cada mes el 5 pagar alquiler" → Rutina, Mensual, DiaDelMes 5, Fecha null
Interpretar_ALaManana_NoEsUnaFecha                            // "llamar a la mañana" → Fecha null, Titulo "Llamar a la mañana"
Interpretar_NumeroSuelto_QuedaEnElTitulo                      // "pagar 2 facturas" → Hora null, Titulo "Pagar 2 facturas"
Interpretar_DiaDeLaSemanaDeHoy_EsLaProxima                    // hoy miércoles 2026-12-09, "miércoles pagar" → 2026-12-16
Interpretar_DiaDelMesQueNoExiste_PasaAlProximoQueLoTiene      // hoy 2027-02-10, "el 31 pagar" → 2027-03-31
Interpretar_FechaPasadaDelAño_EsElAñoQueViene                 // hoy 2026-12-09, "3 de marzo dentista" → 2027-03-03
Interpretar_SinTildesNiMayusculas                             // "MANANA a las 9 Banco" → 2026-12-10, 09:00, Titulo "Banco"
Interpretar_SoloFecha_TituloVacio                             // "mañana 9" → Titulo ""
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test Acordate.slnx --filter FullyQualifiedName~InterpreteRapidoTests`
Expected: FAIL (no compila: `InterpreteRapido` no existe).

- [ ] **Step 3: Implement `InterpreteRapido.Interpretar(string texto, DateOnly hoy) -> CargaRapida`**

Trabajar sobre una copia normalizada (minúsculas, sin tildes, «ñ» como «n») con las mismas posiciones que el original, así lo que se saca de la normalizada se saca del original. Reconocer por expresiones regulares, en este orden, y quitar cada parte reconocida: repetición, fechas (días de la semana, `hoy` / `mañana` / `pasado mañana`, `en N días/semanas`, `dd/mm[/aaaa]`, `N de <mes>`, `el N`), horas, importancia. `mañana` es fecha salvo dentro de `a la mañana` / `de la mañana`. El número suelto vale como hora solo inmediatamente después de una fecha reconocida o tras `a las` / `a la`. Tipo según el spec (§1). Título: espacios colapsados, sin conectores colgando al principio (`a`, `el`, `para`) y primera letra en mayúscula.

- [ ] **Step 4: Run to verify they pass**

Run: `dotnet test Acordate.slnx --filter FullyQualifiedName~InterpreteRapidoTests`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/Acordate/Services/CargaRapida.cs tests/Acordate.Tests/Services/InterpreteRapidoTests.cs
git commit -m "feat: intérprete de la carga rápida en lenguaje natural"
```

---

### Task 2: Carga rápida en la app

**Files:**
- Modify: `src/Acordate/Services/RecordatoriosService.cs` (nuevo método junto a `CrearRapidoAsync`)
- Create: `src/Acordate/Components/Recordatorios/CargaRapidaDialogo.razor`, `src/Acordate/Components/Recordatorios/AbrirCargaRapida.cs`
- Modify: `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor` (dos parámetros iniciales), `src/Acordate/Components/Recordatorios/AbrirRecordatorio.cs` (`NuevoAsync`), `src/Acordate/Components/Recordatorios/Tablero.razor` (`TeclaAltaAsync`), `src/Acordate/Layout/Sidebar.razor`
- Test: `tests/Acordate.Tests/Services/RecordatoriosServiceTests.cs`, `tests/Acordate.Tests/Components/CargaRapidaTests.cs` (nuevo), `tests/Acordate.Tests/Components/TableroTests.cs`

**Interfaces:**
- Consumes: `CargaRapida`, `InterpreteRapido.Interpretar` (Tarea 1).
- Produces:
  - `Task<Recordatorio> RecordatoriosService.CrearDesdeCargaAsync(CargaRapida carga, EstadoTablero columna = EstadoTablero.Pendiente)`: `ArgumentException` si el título está vacío. Parte de `RecordatorioFactory.Crear(carga.Tipo, carga.Titulo, Ahora)` y pisa con lo que no es null (`Fecha`, `Hora`, `Repeticion`, `Importancia`). Si no es Rutina, `Estado = columna` y `Orden` al final de la columna.
  - `static Task<bool> AbrirCargaRapida.NuevaAsync(IDialogService d)`.
  - `AbrirRecordatorio.NuevoAsync(..., Repeticion? repeticion = null, Importancia? importancia = null)`, con `DialogoRecordatorio.RepeticionInicial` e `ImportanciaInicial` (`[Parameter]`).
  - En la barra lateral, un botón `data-test="nuevo"` con texto «Nuevo» que abre la carga rápida (Tarea 5 le agrega la tecla al tooltip).

- [ ] **Step 1: Write the failing tests**

```csharp
// RecordatoriosServiceTests
CrearDesdeCarga_AplicaLoEntendido      // CargaRapida("Banco", Importante, 2026-12-10, 09:00, null, Urgente) → guardado con esa fecha, hora e importancia Urgente, Notificar true
CrearDesdeCarga_Rutina_SinColumna      // CargaRapida("Perro", Rutina, null, 08:00, Repeticion(Diaria), null) → Tipo Rutina, Repeticion Diaria, Hora 08:00
CrearDesdeCarga_TituloVacio_Falla      // Titulo "" → ArgumentException, nada guardado
CrearDesdeCarga_EnColumna_QuedaAlFinal // con una card en EnCurso, crear en EnCurso → Estado EnCurso, Orden mayor que la existente

// CargaRapidaTests (bUnit, dialogo con MudDialogProvider como en NotificacionesUiTests)
Dialogo_MuestraLoEntendido            // escribir "mañana 9 banco" en [data-test=texto-rapido] → [data-test=vista-previa] contiene "Banco", "Mañana" y "09:00"
Dialogo_Enter_Crea                    // Enter → un recordatorio "Banco" en el repo con Fecha 2026-12-10 y el diálogo cerrado
Dialogo_TituloVacio_NoCrea            // "mañana 9" + Enter → nada en el repo; vista previa contiene "Falta el título"
Sidebar_Nuevo_AbreCargaRapida         // click en [data-test=nuevo] → aparece [data-test=texto-rapido]

// TableroTests
Agregar_EntiendeFechaYHora            // "+ Agregar" en Pendiente, escribir "viernes 18 llamar al banco" + Enter → card "Llamar al banco" en Pendiente con Fecha 2026-12-11 y Hora 18:00
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test Acordate.slnx --filter "FullyQualifiedName~CrearDesdeCarga|FullyQualifiedName~CargaRapidaTests|FullyQualifiedName~Agregar_EntiendeFechaYHora"`
Expected: FAIL (no compila).

- [ ] **Step 3: Implement**

`CrearDesdeCargaAsync` como en Interfaces. `CargaRapidaDialogo`: un `input` `data-test="texto-rapido"` con foco, `@bind:event="oninput"`; la vista previa (`data-test="vista-previa"`) usa `PresentacionRecordatorio.TextoFecha` y `TextoImportancia`, y si el título está vacío muestra «Falta el título». `Enter` crea y cierra; botón «Más opciones» cierra y llama a `AbrirRecordatorio.NuevoAsync` con todo lo entendido. En el tablero, `TeclaAltaAsync` interpreta el texto y llama a `CrearDesdeCargaAsync(carga, columna)`; si salió una Rutina, muestra el snackbar «Se creó la rutina «X» (está en Rutinas)».

- [ ] **Step 4: Run to verify they pass, then the whole suite**

Run: `dotnet test Acordate.slnx`
Expected: PASS, sin fallas.

- [ ] **Step 5: Commit**

```bash
git add src tests
git commit -m "feat: carga rápida desde la barra lateral y el tablero"
```

---

### Task 3: Posponer avisos

**Files:**
- Modify: `src/Acordate/Models/EstadoAvisos.cs`, `src/Acordate/Models/Aviso.cs`, `src/Acordate/Services/NotificacionesService.cs`, `src/Acordate/Components/PanelAvisos.razor`
- Test: `tests/Acordate.Tests/Services/NotificacionesServiceTests.cs`, `tests/Acordate.Tests/Components/NotificacionesUiTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record Pospuesto(Guid RecordatorioId, bool Externo, DateOnly Ocurrencia, DateTime Momento, string Titulo, string Detalle, Importancia Importancia)` en `Acordate.Models`; `EstadoAvisos.Pospuestos : List<Pospuesto>` (por defecto vacía; un estado guardado sin la propiedad se lee igual).
  - `Aviso.PospuestoPara : DateTime?` (`init`). Con valor, `Clave` es `"{RecordatorioId}:p{PospuestoPara:yyyyMMddHHmm}:{Ocurrencia:yyyy-MM-dd}"`; sin valor, la de siempre. La fecha sigue al final, así la limpieza de `Avisados` por fecha sigue funcionando.
  - `public enum Posponer { Minutos10, Hora1, Manana }` en `Acordate.Models`.
  - `Task NotificacionesService.PosponerAsync(string clave, Posponer cuanto)`: saca el aviso de `EnPantalla` y guarda un `Pospuesto` con `Momento` = ahora + 10 min, ahora + 1 h, o mañana a `Configuracion.HoraAvisoTodoElDia`. Clave desconocida: no hace nada.

- [ ] **Step 1: Write the failing tests**

```csharp
// NotificacionesServiceTests (FakeTimeProvider, como los existentes)
Posponer10Minutos_VuelveAAvisar          // aviso en pantalla → PosponerAsync(clave, Minutos10) → EnPantalla vacío; avanzar 9 min + Chequear → nada; avanzar 1 min más + Chequear → notificador recibió el título otra vez y EnPantalla tiene 1
PosponerManana_UsaLaHoraDeTodoElDia      // a las 20:00, Manana → el pospuesto guardado tiene Momento = mañana 09:00
Posponer_NoCambiaElRecordatorio          // después de posponer, el recordatorio conserva Fecha y Hora originales
Pospuesto_SobreviveARecargar             // posponer, crear un NotificacionesService nuevo con el mismo almacén, avanzar y Chequear → avisa
Pospuesto_RecordatorioFinalizado_NoAvisa // posponer, finalizar el recordatorio (o borrarlo), avanzar y Chequear → no notifica y el pospuesto ya no está
Pospuesto_VencidoConLaAppCerrada_VaAlResumen // posponer 10 min, avanzar 3 h y Chequear → una notificación "Acordate: te perdiste 1 aviso"
PosponerDosVeces_AvisaDosVeces           // posponer, que avise, volver a posponer, que avise de nuevo (claves distintas)
PosponerEventoDeGoogle_VuelveAAvisar     // con AvisarEventosGoogle y un evento externo avisado, posponer 1 h → a la hora vuelve a avisar con "📅 Acordate:"

// NotificacionesUiTests
Panel_Posponer_SacaElAviso               // click en [data-test=posponer] y después en [data-test=posponer-10] → el aviso desaparece del panel
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test Acordate.slnx --filter "FullyQualifiedName~Pospon"`
Expected: FAIL (no compila).

- [ ] **Step 3: Implement**

En `ChequearAsync`, después de calcular los avisos normales: los pospuestos con `Momento <= ahora` se convierten en `Aviso` con `PospuestoPara = Momento` (y `Externo` si corresponde), salvo los de recordatorios que ya no existen, están archivados o finalizados (no Rutina), que se descartan. Todos los vencidos salen de `Pospuestos`. Se suman a la lista antes de `NotificarAsync`, así entran en el resumen si están atrasados. En el panel, un `MudMenu` «Posponer» (`data-test="posponer"`) con «10 minutos» (`posponer-10`), «1 hora» (`posponer-60`) y «Mañana» (`posponer-manana`), con `stopPropagation` para no abrir el recordatorio.

- [ ] **Step 4: Run the whole suite**

Run: `dotnet test Acordate.slnx`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src tests
git commit -m "feat: posponer avisos desde el panel"
```

---

### Task 4: Búsqueda global

**Files:**
- Create: `src/Acordate/Services/Texto.cs`, `src/Acordate/Services/BusquedaGlobal.cs`, `src/Acordate/Components/BuscarDialogo.razor`, `src/Acordate/Components/AbrirBusqueda.cs`
- Modify: `src/Acordate/Services/FormatoNota.cs` (usa `Texto.Contiene`), `src/Acordate/Services/RecordatoriosService.cs` (`Contiene` usa `Texto.Contiene`), `src/Acordate/Pages/Recordatorios.razor`, `src/Acordate/Components/Recordatorios/VistaArchivo.razor`, `src/Acordate/Layout/Sidebar.razor`
- Test: `tests/Acordate.Tests/Services/BusquedaGlobalTests.cs` (nuevo), `tests/Acordate.Tests/Components/BuscarTests.cs` (nuevo)

**Interfaces:**
- Produces:
  - `public static class Texto { public static bool Contiene(string? donde, string texto); }`: sin mayúsculas ni tildes (lo que hoy hace `FormatoNota.Contiene`).
  - `public sealed record ResultadoBusqueda(IReadOnlyList<Recordatorio> Recordatorios, IReadOnlyList<Nota> Notas, IReadOnlyList<Recordatorio> Archivo)`.
  - `public static class BusquedaGlobal { public static ResultadoBusqueda Buscar(string? texto, IEnumerable<Recordatorio> recordatorios, IEnumerable<Nota> notas); }`: texto vacío → tres listas vacías. Recordatorios no archivados: primero los que no son Rutina, después por fecha (sin fecha al final) y título. Notas: el orden de `FormatoNota.Ordenar`. Archivo: `FinalizadoEn` descendente.
  - `static Task AbrirBusqueda.MostrarAsync(IDialogService d)`.
  - `Recordatorios.razor` acepta `?vista=archivo&buscar=texto` (`[SupplyParameterFromQuery]`), y `VistaArchivo` recibe `[Parameter] string? BusquedaInicial`.
  - En la barra lateral, un botón `data-test="buscar"` con texto «Buscar».

- [ ] **Step 1: Write the failing tests**

```csharp
// BusquedaGlobalTests
Buscar_TextoVacio_NoDevuelveNada
Buscar_EncuentraEnTituloDescripcionEHistorial   // tres recordatorios, uno con el texto en cada lugar → los tres
Buscar_SinTildesNiMayusculas                    // "REUNION" encuentra "Reunión"
Buscar_SeparaArchivados                         // uno archivado → va a Archivo y no a Recordatorios
Buscar_EncuentraNotasPorTituloYCuerpo
Buscar_OrdenRecordatorios                       // rutina, importante con fecha 12/12, general sin fecha, importante con fecha 10/12 → 10/12, 12/12, sin fecha, rutina

// BuscarTests (bUnit)
Dialogo_MuestraGruposYLimite                    // 7 recordatorios que coinciden → 5 visibles en el grupo y el texto "y 2 más"
Dialogo_EnterAbreElPrimero                      // escribir, Enter → se abre el diálogo del recordatorio (aparece su título en un campo editable)
Dialogo_FlechaAbajoMarcaElSiguiente             // ArrowDown → el segundo resultado tiene la clase "marcado"
Dialogo_Archivado_VaAlArchivoConLaBusqueda      // Enter sobre un archivado → NavigationManager.Uri termina en "recordatorios?vista=archivo&buscar=banco"
Sidebar_Buscar_AbreElDialogo                    // click en [data-test=buscar] → aparece [data-test=texto-busqueda]
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test Acordate.slnx --filter "FullyQualifiedName~BusquedaGlobalTests|FullyQualifiedName~BuscarTests"`
Expected: FAIL (no compila).

- [ ] **Step 3: Implement**

`BuscarDialogo`: `input` `data-test="texto-busqueda"` con foco; tres grupos con encabezado («Recordatorios», «Notas», «Archivo»), 5 por grupo y «y N más»; el índice marcado recorre los visibles en orden y se reinicia al cambiar el texto. `Enter`: recordatorio → `AbrirRecordatorio.EditarAsync`; nota → `AbrirNota.EditarAsync`; archivado → navegar a `recordatorios?vista=archivo&buscar=<texto escapado>`. Sin texto: «Escribí para buscar en recordatorios, notas y archivo». Sin resultados: «No encontré nada con «texto»».

- [ ] **Step 4: Run the whole suite**

Run: `dotnet test Acordate.slnx`
Expected: PASS (incluidos los tests de Notas y del Archivo, que ahora usan `Texto.Contiene`).

- [ ] **Step 5: Commit**

```bash
git add src tests
git commit -m "feat: búsqueda global en recordatorios, notas y archivo"
```

---

### Task 5: Atajos de teclado

**Files:**
- Create: `src/Acordate/Services/Atajos.cs`, `src/Acordate/wwwroot/js/acordate-atajos.js`, `src/Acordate/Components/AtajosTeclado.razor`, `src/Acordate/Components/AyudaAtajos.razor`
- Modify: `src/Acordate/Layout/MainLayout.razor` (monta `<AtajosTeclado />`), `src/Acordate/Layout/NavItems.cs` (tecla por ítem), `src/Acordate/Layout/Sidebar.razor` (tooltips)
- Test: `tests/Acordate.Tests/Services/AtajosTests.cs` (nuevo), `tests/Acordate.Tests/Components/AtajosTecladoTests.cs` (nuevo)

**Interfaces:**
- Consumes: `AbrirCargaRapida.NuevaAsync` (Tarea 2), `AbrirBusqueda.MostrarAsync` (Tarea 4).
- Produces:
  - `public sealed record TeclaPresionada(string Tecla, bool Ctrl, bool Alt, bool Meta, bool EnCampo, bool HayDialogo)`.
  - `public enum AccionAtajo { Nuevo, Buscar, IrInicio, IrCalendario, IrRecordatorios, IrNotas, Ayuda }`.
  - `public static class Atajos { public static AccionAtajo? Para(TeclaPresionada t); public static IReadOnlyList<(string Tecla, string Descripcion)> Lista { get; } }`.
  - `NavItem` suma `string Tecla` («1» a «4»).
  - `AtajosTeclado` expone `[JSInvokable] public Task AlPresionarAsync(TeclaPresionada t)`.

- [ ] **Step 1: Write the failing tests**

```csharp
// AtajosTests
[Theory]
[InlineData("n", AccionAtajo.Nuevo)] [InlineData("N", AccionAtajo.Nuevo)] [InlineData("/", AccionAtajo.Buscar)]
[InlineData("1", AccionAtajo.IrInicio)] [InlineData("2", AccionAtajo.IrCalendario)] [InlineData("3", AccionAtajo.IrRecordatorios)]
[InlineData("4", AccionAtajo.IrNotas)] [InlineData("?", AccionAtajo.Ayuda)]
Para_TeclasConocidas(string tecla, AccionAtajo accion)
Para_TeclaDesconocida_NoHaceNada        // "x" → null
Para_ConModificador_NoHaceNada          // "n" con Ctrl, con Alt o con Meta → null
Para_EnCampoOConDialogo_NoHaceNada      // "n" con EnCampo, y "/" con HayDialogo → null
Lista_TieneUnaEntradaPorAtajo           // Lista contiene N, /, 1, 2, 3, 4, ? y Esc

// AtajosTecladoTests (bUnit, JSInterop en modo Loose)
Presionar1_VaAlInicio                   // AlPresionarAsync(new("1", ...)) → NavigationManager.Uri es la base
Presionar3_VaARecordatorios             // → termina en "recordatorios"
PresionarN_AbreLaCargaRapida            // → aparece [data-test=texto-rapido]
PresionarBarra_AbreLaBusqueda           // "/" → aparece [data-test=texto-busqueda]
PresionarSigno_AbreLaAyuda              // "?" → el markup contiene "Atajos de teclado" y "Búsqueda global"
Sidebar_TooltipsMuestranLaTecla         // [data-test=buscar] tiene title "Buscar (/)"; [data-test=nuevo] "Nuevo (N)"; el link de Inicio "Inicio (1)"
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test Acordate.slnx --filter "FullyQualifiedName~AtajosTests|FullyQualifiedName~AtajosTecladoTests"`
Expected: FAIL (no compila).

- [ ] **Step 3: Implement**

`acordate-atajos.js` exporta `suscribir(dotnet)` y `desuscribir()`. En `keydown` del documento arma la `TeclaPresionada` (`EnCampo`: el destino es `input`, `textarea`, `select` o `isContentEditable`; `HayDialogo`: existe `.mud-dialog-container`). Si no hay modificadores, ni campo, ni diálogo, y la tecla está en la lista (`n N / 1 2 3 4 ?`, comentario que apunte a `Atajos.Lista`), hace `preventDefault()` (así `/` no se escribe en el campo que se abre) y llama a `AlPresionarAsync`. `AtajosTeclado` importa el módulo en `OnAfterRenderAsync(firstRender)`, ejecuta la acción de `Atajos.Para` (navegar o abrir el diálogo) y se desuscribe en `DisposeAsync`. `AyudaAtajos` es un diálogo con el título «Atajos de teclado» y una tabla con `Atajos.Lista`. La descripción de `/` es «Búsqueda global».

- [ ] **Step 4: Run the whole suite**

Run: `dotnet test Acordate.slnx`
Expected: PASS

- [ ] **Step 5: Check in the browser**

Con el servidor de desarrollo (reiniciarlo después de correr los tests): `N` abre la carga rápida, `/` la búsqueda, `1`–`4` cambian de pestaña, `?` muestra la ayuda; con el foco en el buscador de Notas, escribir `n` no abre nada. Sin errores en la consola.

- [ ] **Step 6: Commit**

```bash
git add src tests
git commit -m "feat: atajos de teclado"
```
