# Acordate fase 5 (Notas) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Armar la pestaña Notas, estilo Keep:
- grilla de tarjetas con título y cuerpo libre, donde las líneas que empiezan con `-` se ven como viñetas;
- se pueden fijar arriba, tienen color opcional y búsqueda;
- se guardan solas.

**Architecture:**
- `NotasService` guarda y borra sobre el `IRepositorio<Nota>` que ya existe, y avisa con `Cambio`.
- `FormatoNota` es lógica pura: viñetas, búsqueda y orden.
- `TarjetaNota` dibuja una nota.
- `EditorNota` es un diálogo que guarda solo, con una pausa de 600 ms después de escribir y otra vez al cerrarse.
- `Notas.razor` arma la grilla con buscador y las secciones "Fijadas" y "Otras".

**Tech Stack:** .NET 10, Blazor WASM, MudBlazor 9.15, xUnit + bUnit 2.15 (`MudBunitContext`), `FakeTimeProvider`.

**Spec:** `docs/diseno.md` §10 (Notas) y §12 (estilo).

## Global Constraints

- **Modelo:** `Nota` ya existe y no se modifica (`Id`, `Titulo`, `Cuerpo`, `Fijada`, `Color`, `CreadoEn`, `ActualizadoEn`). Ya entra en el backup.
- **Independencia:** las notas no tienen relación con los recordatorios.
- **Color:** `Nota.Color` guarda una **clave**, no un hex, para que se vea bien en claro y en oscuro:
  - `null` = sin color;
  - las claves son `rojo`, `naranja`, `amarillo`, `verde`, `azul` y `violeta`;
  - una clave desconocida (por ejemplo, de un backup editado a mano) se muestra como sin color.
- **Guardado:** se guardan solas. No hay botón "Guardar" ni "Cancelar". Una nota que queda sin título y sin cuerpo no se guarda, y si ya existía se borra (como en Keep).
- **Orden:** primero las fijadas, después por `ActualizadoEn`, de la más reciente a la más vieja. Fijar o cambiar el color no cambia `ActualizadoEn`; solo editar el texto.
- **Textos:** van en español rioplatense. La fecha y la hora salen siempre de `TimeProvider`.

## Review Focus

1. **Abrir "Nueva nota" y cerrar sin escribir** no deja una nota vacía guardada. **Borrar todo el texto** de una nota existente la elimina. → tests en las Tareas 1 y 4.
2. **Cerrar el diálogo enseguida después de escribir**, antes de que pasen los 600 ms, igual guarda lo último que se escribió. Vale tanto con "Listo" como con la X o Escape. → tests en la Tarea 4.
3. **Buscar** sin distinguir mayúsculas ni tildes ("pelicula" encuentra "Películas"), en el título y en el cuerpo. Las fijadas siguen arriba en los resultados. → tests en la Tarea 2.
4. **Viñetas:**
   - `-` con espacios adelante y `- ` sin texto son viñetas;
   - un guion en el medio de la línea no es viñeta;
   - los saltos de línea `\r\n` no dejan basura;
   - las líneas vacías se respetan.
   → tests en la Tarea 2.
5. **Color desconocido, y persistencia de fijada y color.** Un color desconocido se muestra sin color y no rompe nada. Fijar y cambiar el color quedan guardados después de recargar. → tests en las Tareas 1 y 3.

---

### Task 1: `NotasService`

**Files:**
- Create: `src/Acordate/Services/NotasService.cs`
- Modify: `src/Acordate/Program.cs` (registrar como singleton)
- Test: `tests/Acordate.Tests/Services/NotasServiceTests.cs`

**Interfaces:**
- Consumes: `IRepositorio<Nota>`, `TimeProvider`.
- Produces:
  - `public sealed class NotasService(IRepositorio<Nota> repo, TimeProvider tiempo)`, con `public event Action? Cambio;`.
  - `public static readonly IReadOnlyList<string> NotasService.Colores = ["rojo", "naranja", "amarillo", "verde", "azul", "violeta"];`.
  - `public Task<IReadOnlyList<Nota>> ObtenerTodasAsync()`: todas, ordenadas con `FormatoNota.Ordenar` (Tarea 2). Hasta que exista la Tarea 2, se ordena igual en línea y la Tarea 2 lo reemplaza.
  - `public Task<Nota?> ObtenerAsync(Guid id)`.
  - `public Nota Nueva()`: una nota en memoria, **sin guardar**, con `Id` nuevo y `CreadoEn = ActualizadoEn = ahora`.
  - `public async Task GuardarAsync(Nota nota)`:
    - si `Titulo` y `Cuerpo` están en blanco, borra la nota si existía y si no, no hace nada;
    - en cualquier otro caso, `ActualizadoEn = ahora` y la guarda;
    - en los dos casos dispara `Cambio` solo si hubo un cambio en el repo.
  - `public Task FijarAsync(Guid id, bool fijada)` y `public Task CambiarColorAsync(Guid id, string? color)`: no tocan `ActualizadoEn` y disparan `Cambio`. Un color que no está en `Colores` se guarda como `null`.
  - `public Task BorrarAsync(Guid id)`: dispara `Cambio`.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `Nueva_NoSeGuardaHastaTenerTexto`: `Nueva()` deja el repo vacío.
  - `Guardar_ConTexto_GuardaYActualizaFecha`: con el reloj avanzado, `ActualizadoEn` queda en la hora nueva y `Cambio` se dispara una vez.
  - `Guardar_VaciaNueva_NoGuardaNiAvisa`
  - `Guardar_VaciaExistente_LaBorra`: título y cuerpo con espacios, se guarda y el repo queda vacío.
  - `Fijar_NoCambiaActualizadoEn`
  - `CambiarColor_Desconocido_QuedaSinColor`: `"fucsia"` queda `null` y `"verde"` queda `"verde"`.
  - `ObtenerTodas_FijadasPrimeroLuegoMasRecientes`: con A vieja fijada, B reciente y C más reciente, el orden es `["A", "C", "B"]`.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh NotasServiceTests` → falla por compilación.
- [ ] **Step 3: Implementar y registrar en `Program.cs`.**
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh NotasServiceTests` → 7 correctas.
- [ ] **Step 5: Commit.** `feat: servicio de notas`.

### Task 2: `FormatoNota`: viñetas, búsqueda y orden

**Files:**
- Create: `src/Acordate/Services/FormatoNota.cs`
- Modify: `src/Acordate/Services/NotasService.cs` (`ObtenerTodasAsync` usa `FormatoNota.Ordenar`)
- Test: `tests/Acordate.Tests/Services/FormatoNotaTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record LineaNota(bool EsVineta, string Texto);`
  - `public static IReadOnlyList<LineaNota> FormatoNota.Lineas(string cuerpo)`:
    - separa por `\n` y le saca el `\r` final a cada línea;
    - una línea cuyo primer carácter no blanco es `-` es viñeta, con `Texto` = lo que sigue al `-`, sin espacios al principio ni al final;
    - el resto queda como `EsVineta=false` con el texto tal cual (sin `\r`).
  - `public static IReadOnlyList<Nota> FormatoNota.Ordenar(IEnumerable<Nota> notas)`: `Fijada` primero, después `ActualizadoEn` descendente.
  - `public static IReadOnlyList<Nota> FormatoNota.Filtrar(IEnumerable<Nota> notas, string? busqueda)`:
    - con búsqueda vacía o en blanco devuelve todas;
    - si no, las que contienen el texto en `Titulo` o `Cuerpo`, comparando con `CultureInfo.InvariantCulture.CompareInfo.IndexOf(texto, busqueda.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0`;
    - mantiene el orden de entrada.

- [ ] **Step 1: Escribir los tests que fallan.**

```csharp
[Fact] public void Lineas_GuionAlPrincipio_EsVineta() =>
    Assert.Equal([new LineaNota(true, "Uncharted"), new LineaNota(true, "La La Land")],
                 FormatoNota.Lineas("- Uncharted\n-La La Land"));
[Fact] public void Lineas_GuionConEspaciosAdelante_EsVineta() =>
    Assert.Equal(new LineaNota(true, "Regalo"), FormatoNota.Lineas("   - Regalo ")[0]);
[Fact] public void Lineas_GuionEnElMedio_NoEsVineta() =>
    Assert.Equal(new LineaNota(false, "Ida - vuelta"), FormatoNota.Lineas("Ida - vuelta")[0]);
[Fact] public void Lineas_GuionSolo_EsVinetaVacia() =>
    Assert.Equal(new LineaNota(true, ""), FormatoNota.Lineas("-")[0]);
[Fact] public void Lineas_CrLf_YLineasVacias() =>
    Assert.Equal([new LineaNota(false, "Ideas"), new LineaNota(false, ""), new LineaNota(true, "Libro")],
                 FormatoNota.Lineas("Ideas\r\n\r\n- Libro"));
[Fact] public void Filtrar_SinTildesNiMayusculas_EnTituloYCuerpo()
    // "Películas" (título) y "comprar PELÍCULA" (cuerpo) aparecen buscando "pelicula"; "Ideas regalos" no
[Fact] public void Filtrar_Vacia_DevuelveTodasEnElMismoOrden()
```

- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh FormatoNotaTests` → falla porque `FormatoNota` no existe.
- [ ] **Step 3: Implementar** y hacer que `NotasService.ObtenerTodasAsync` use `FormatoNota.Ordenar`.
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh "FormatoNotaTests|NotasServiceTests"` → 14 correctas.
- [ ] **Step 5: Commit.** `feat: viñetas, búsqueda y orden de notas`.

### Task 3: `TarjetaNota` y colores

**Files:**
- Create: `src/Acordate/Components/Notas/TarjetaNota.razor` (+ `.razor.css`)
- Modify: `src/Acordate/wwwroot/css/acordate.css` (variables de color de notas)
- Test: `tests/Acordate.Tests/Components/NotasTests.cs`

**Interfaces:**
- Consumes: `FormatoNota.Lineas`, `NotasService.Colores`.
- Produces: el componente `TarjetaNota` con los parámetros `[Parameter, EditorRequired] Nota Nota`, `EventCallback AlAbrir` y `EventCallback AlFijar`.

**Marcado:**
- La raíz es `<article class="ac-card nota {color-X}" data-nota="{id}">`. Lleva la clase `color-{clave}` solo si `Nota.Color` está en `Colores`.
- **Título:** en `.nota-titulo`, y solo si no está vacío.
- **Cuerpo:**
  - cada línea de `FormatoNota.Lineas` va en un `<div>`;
  - las viñetas llevan la clase `vineta` y se dibujan con `::before { content: "•" }`;
  - una línea vacía es un `<div class="vacia">` de media altura;
  - el cuerpo se corta con CSS (`max-height: 260px; overflow: hidden`, con un degradé abajo).
- **Botón fijar:** `button[data-test="fijar-{id}"]` con el ícono `PushPin` (relleno si está fijada, outlined si no). Lleva `aria-pressed` y `@onclick:stopPropagation`, y llama a `AlFijar`. Se ve al pasar el mouse, o siempre si está fijada.
- Click en la tarjeta → `AlAbrir`.

**Colores en `acordate.css`:** variables `--ac-nota-{clave}` para claro y oscuro (pastel en claro, tono oscuro desaturado en oscuro, siguiendo el bloque de modo oscuro que ya existe). Valores en claro:
- rojo `#ffd6d1`
- naranja `#ffe2bd`
- amarillo `#fff3b0`
- verde `#d3f1df`
- azul `#d6e6ff`
- violeta `#e7dcff`

Valores en oscuro:
- rojo `#4a2826`
- naranja `#4a3520`
- amarillo `#4a4220`
- verde `#1f3d2c`
- azul `#1f3049`
- violeta `#352a4d`

`.nota.color-X` usa `background: var(--ac-nota-X)`.

- [ ] **Step 1: Escribir los tests que fallan** (en `NotasTests`).
  - `Tarjeta_MuestraViñetasYTitulo`: con cuerpo `"- Uncharted\n- La La Land"`, hay 2 `.vineta` y el título es "Películas".
  - `Tarjeta_ColorConocido_AplicaClase_DesconocidoNo`: `"verde"` lleva la clase `color-verde`; `"fucsia"` no lleva ninguna clase `color-`.
  - `Tarjeta_Fijar_NoAbre`: click en `fijar-{id}` llama a `AlFijar` una vez y a `AlAbrir` cero veces.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh NotasTests` → falla por compilación.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr y ver que pasan.** `.superpowers/sdd/t.sh NotasTests` → 3 correctas.
- [ ] **Step 5: Commit.** `feat: tarjeta de nota con viñetas y colores`.

### Task 4: `EditorNota`, el diálogo que guarda solo

**Files:**
- Create: `src/Acordate/Components/Notas/EditorNota.razor` (+ `.razor.css`), `src/Acordate/Components/Notas/AbrirNota.cs`
- Test: `tests/Acordate.Tests/Components/NotasTests.cs`

**Interfaces:**
- Consumes: `NotasService` (`Nueva`, `ObtenerAsync`, `GuardarAsync`, `FijarAsync`, `CambiarColorAsync`, `BorrarAsync`), `TimeProvider`.
- Produces:
  - `public static class AbrirNota`, con `Task NuevaAsync(IDialogService d)` y `Task EditarAsync(IDialogService d, Guid id)`. Abre `EditorNota` con `MaxWidth.Small`, `FullWidth`, `CloseOnEscapeKey`, `CloseButton` y `BackdropClick = true`, y espera a que se cierre.
  - `EditorNota`, con el parámetro `[Parameter] public Guid? Id { get; set; }`. Sin `Id` crea una nota con `Svc.Nueva()`.
  - `public static readonly TimeSpan EditorNota.Pausa = TimeSpan.FromMilliseconds(600);`

**Marcado:**
- Título: `input[data-test=titulo-nota]` (placeholder "Título").
- Cuerpo: `textarea[data-test=cuerpo-nota]` (placeholder "Escribí una nota… (las líneas con - son viñetas)"). Crece solo.
- Colores: una fila de botones `color-ninguno` y `color-{clave}`, el elegido con `aria-pressed="true"`.
- Botón `fijar-nota`.
- Botón `borrar-nota`, solo para una nota ya guardada. Pide confirmación con `ShowMessageBox`: "Se va a borrar «{titulo o 'esta nota'}». No se puede deshacer.", con el botón "Borrar". Si se confirma, borra y cierra.
- Botón `listo` ("Listo"): guarda lo pendiente y cierra.

**Guardado automático:**
- Cada cambio de texto (`@oninput`) actualiza la copia en memoria y reinicia un timer de `TimeProvider.CreateTimer` con `Pausa`. Al vencer, llama a `GuardarAsync` con la copia.
- Fijar y el color se aplican al instante:
  - en una nota que ya existe en el repo, con `FijarAsync` / `CambiarColorAsync`;
  - en una nueva sin guardar, se ponen en la copia y viajan con su primer `GuardarAsync`.
- `Dispose` (que corre al cerrar con la X, con Escape o al hacer click afuera) y "Listo" hacen flush: si hay cambios sin guardar, llaman a `GuardarAsync` en ese momento.

**Edición:** el diálogo edita una copia (JSON, como `DialogoRecordatorio`) para no depender de instancias compartidas.

- [ ] **Step 1: Escribir los tests que fallan** (con `FakeTimeProvider` y `MudDialogProvider`).
  - `Editor_Nueva_CerrarSinEscribir_NoGuarda`: abrir y click en `listo` → repo vacío.
  - `Editor_EscribirYEsperarLaPausa_Guarda`: `Input("Películas")` en el título y `Advance(600 ms)` → hay 1 nota con ese título y el diálogo sigue abierto.
  - `Editor_EscribirYCerrarEnseguida_Guarda`: input en el cuerpo y `listo` sin avanzar el reloj → guardado.
  - `Editor_EscribirYCerrarConLaX_Guarda`: input y click en el botón de cerrar del diálogo (`.mud-dialog button[aria-label='Close dialog']` o el selector equivalente de MudBlazor 9) → guardado.
  - `Editor_BorrarTodoElTexto_EliminaLaNota`: con una nota existente, se vacían título y cuerpo, `listo` → repo vacío.
  - `Editor_ColorYFijar_SeGuardan`: con una nota existente, `color-azul` y `fijar-nota` → en el repo queda `Color == "azul"` y `Fijada == true`.
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "NotasTests.Editor_"` → falla por compilación.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr y ver que pasan.** Mismo filtro → 6 correctas.
- [ ] **Step 5: Commit.** `feat: editor de notas que guarda solo`.

### Task 5: Página Notas

**Files:**
- Modify: `src/Acordate/Pages/Notas.razor` (+ `.razor.css` nuevo)
- Test: `tests/Acordate.Tests/Components/NotasTests.cs`

**Interfaces:**
- Consumes: `NotasService.ObtenerTodasAsync`, `.Cambio`, `.FijarAsync`; `FormatoNota.Filtrar`; `TarjetaNota`; `AbrirNota`.

**Layout:**
- **Encabezado:** `<h1 class="titulo-pagina">Notas</h1>`, un buscador `input[type=search][data-test=buscar-notas]` (placeholder "Buscar en las notas…", filtra mientras escribís con `@bind:event="oninput"`) y el botón `nueva-nota` ("+ Nueva nota").
- **Secciones:**
  - si hay fijadas en el resultado: `<h2>Fijadas</h2>` con su grilla y `<h2>Otras</h2>` con el resto;
  - si no hay fijadas: una sola grilla sin títulos.
- **Grilla:** estilo "masonry" con `columns: 240px; column-gap: 12px;`. Cada tarjeta lleva `break-inside: avoid; margin-bottom: 12px`.
- **Textos de vacío:**
  - sin notas: "Todavía no tenés notas. Creá la primera, por ejemplo «Películas para ver» o «Ideas de regalos».";
  - búsqueda sin resultados: "No hay notas que coincidan.".

**Comportamiento:**
- Carga en `OnInitializedAsync` y se suscribe a `Svc.Cambio` (recarga). Se desuscribe en `Dispose`.
- Click en una tarjeta → `AbrirNota.EditarAsync`.
- Fijar en una tarjeta → `FijarAsync(id, !n.Fijada)`.

- [ ] **Step 1: Escribir los tests que fallan.**
  - `Pagina_SinNotas_MuestraInvitacion`
  - `Pagina_ConFijadas_SeccionesFijadasYOtras`: los `h2` son `["Fijadas", "Otras"]` y la fijada está en la primera sección.
  - `Pagina_Buscar_FiltraYSinResultados`: con `Input("pelicula")` queda 1 `[data-nota]`; con `Input("zzz")` aparece "No hay notas que coincidan.".
  - `Pagina_NuevaNota_AlGuardar_ApareceEnLaGrilla`: `nueva-nota`, escribir el título, `listo` → el `[data-nota]` aparece sin recargar.
  - `Pagina_FijarDesdeLaTarjeta_LaSubeAFijadas`
- [ ] **Step 2: Correr y ver que fallan.** `.superpowers/sdd/t.sh "NotasTests.Pagina_"` → fallan los 5.
- [ ] **Step 3: Implementar la página.**
- [ ] **Step 4: Correr la suite completa.** `.superpowers/sdd/t.sh` → todas correctas (235: 207 + 28 nuevas).
- [ ] **Step 5: Verificar en el navegador** (reiniciar el preview después de los tests):
  - crear notas con viñetas;
  - fijar, poner colores (en claro y en oscuro) y buscar con y sin tildes;
  - cerrar enseguida después de escribir y recargar para ver que se guardó;
  - una nota vacía no queda.
- [ ] **Step 6: Commit.** `feat: pestaña Notas con grilla, fijadas, colores y búsqueda`.
