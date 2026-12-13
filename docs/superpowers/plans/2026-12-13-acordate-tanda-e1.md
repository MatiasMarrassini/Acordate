# Tanda E1 — Arreglos (mejoras 1–8 y 11–15) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Corregir los errores y detalles anotados en `docs/mejoras.md` (1–8, 11–15) sin cambiar la versión del backup.

**Architecture:** Cambios chicos y localizados: el intérprete de la carga rápida (`Services/CargaRapida.cs`), el diálogo de recordatorio y la carga rápida, `PresentacionRecordatorio`, `NotificacionesService`, `GoogleCalendarService`, `RespuestasIa`, y CSS/atributos de accesibilidad.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9.15, bUnit + xUnit, JS modules en `wwwroot/js`.

**Spec:** `docs/superpowers/specs/2026-12-12-acordate-tanda-e-design.md` (sección E1).

## Global Constraints

- Textos en castellano rioplatense, como el resto de la app.
- La versión del backup no cambia; los campos nuevos son opcionales.
- Tests: `.superpowers/sdd/t.sh [filtro]`; la suite completa tiene que quedar en verde.

## Review Focus

1. Frases que ya se entendían bien («viernes 18 turno médico», «mañana 9 pagar», «a las 9 y media», «hoy 18hs») no pueden cambiar de resultado con las reglas nuevas de hora.
2. Un título sin fecha ni hora («La Plata viaje», «A la pasada comprar pan») queda intacto.
3. Cambiar el tipo de un recordatorio que se está *editando* sigue igual que antes (solo el tipo).
4. Pedidos de sincronización que hace la propia sincronización no disparan otra (sin bucle).
5. Respuestas de la IA con texto o llaves alrededor del JSON se siguen leyendo, y una respuesta ilegible sigue dando `Invalida`.

---

### Task 1: Intérprete de la carga rápida (2, 12, 13)

**Files:** Modify `src/Acordate/Services/CargaRapida.cs`; Test `tests/Acordate.Tests/Services/InterpreteRapidoTests.cs`

**Interfaces:** Produces `CargaRapida.HoraFin { get; init; } : TimeOnly?`.

- [ ] Tests (fallan primero), con `hoy` = sábado 2026-12-12 y `ahora` 10:00:
  - `"todos los lunes gimnasio"` → `Hora` 09:00, `Repeticion` semanal lunes.
  - `"el lunes a la mañana dentista"` → `Fecha` 2026-12-14, `Hora` 09:00, `Titulo` "Dentista"; `"mañana a la tarde café"` → 16:00; `"hoy a la noche cine"` → 20:00.
  - `"a las 12 de la noche llamar"` → 00:00.
  - `"cena 8 pm"`, `"cena 8pm"`, `"cena 8 p. m."` → 20:00, título "Cena"; `"gym 9 am"` → 09:00; `"12 am"` → 00:00.
  - `"invitar a las 2 primas"` → `Hora` null, título "Invitar a las 2 primas"; `"hoy 2 pastillas"` → `Hora` null, título "2 pastillas".
  - `"29 de febrero cumple"` → `Fecha` null, título "29 de febrero cumple"; `"31/02 algo"` → `Fecha` null.
  - `"La Plata viaje"` → título "La Plata viaje"; `"Mañana: llamar"` → título "Llamar".
  - Rangos: `"de 18 a 20 reunión"` → 18:00 / `HoraFin` 20:00, título "Reunión"; `"reunión 18 a 20hs"`; `"de 9:30 a 11 clase"` → 09:30 / 11:00. Un rango con fin ≤ inicio no es rango.
- [ ] Implementación: rutina sin hora → 09:00; período suelto «a/por la mañana|tarde|noche» sin hora → 09/16/20; «12 de la noche» → 00:00; regex am/pm (primero en el orden); «a las N» y número suelto no son hora si los sigue una palabra plural terminada en «as/os» distinta de «horas»; fecha con mes o barra inválidos corta la búsqueda de fecha; conectores del borde del título se sacan solo si tocan algo reconocido (la puntuación sola, incluido «:», siempre); regex de rango antes de las horas sueltas.
- [ ] Suite verde y commit `feat(carga rápida): rangos, am/pm, «a la mañana» y títulos que no pierden palabras`.

### Task 2: Diálogo de recordatorio y carga rápida (1, 3, 8, HoraFin)

**Files:** `Components/Recordatorios/DialogoRecordatorio.razor`, `Components/Recordatorios/CargaRapidaDialogo.razor`, `Components/Recordatorios/AbrirRecordatorio.cs`, `Services/RecordatoriosService.cs`, `Services/PresentacionRecordatorio.cs`; tests en `DialogoRecordatorioTests`, `CargaRapidaTests` (o el archivo existente de la carga rápida), `PresentacionRecordatorioTests`, `RecordatoriosServiceTests`.

**Interfaces:** Consumes `CargaRapida.HoraFin`. Produces `PresentacionRecordatorio.TextoRepeticion(Repeticion?, DateOnly? fecha = null)`, `PresentacionRecordatorio.ResumenCuando(..., bool rutina = false)`, `PresentacionRecordatorio.SeMandaAGoogle(Recordatorio)`; `AbrirRecordatorio.NuevoAsync(..., TimeOnly? horaFin = null)`.

- [ ] Tests (fallan primero):
  - Nuevo recordatorio con importancia Alta, un ítem de checklist y una etiqueta; cambiar de tipo → los tres siguen.
  - `TextoRepeticion(mensual sin día, 2026-12-15)` → "Todos los meses, el 15"; `ResumenCuando(null, null, hoy, rutina: true)` → "Sin hora"; `SeMandaAGoogle` falso para un General sin fecha, verdadero para una rutina sin fecha o un recordatorio con fecha (siempre que `EnviarAGoogle`).
  - `CrearDesdeCargaAsync` guarda `HoraFin`; la vista previa de la carga rápida muestra «18:00 – 20:00».
  - Dos Enter seguidos en la carga rápida crean un solo recordatorio.
- [ ] Implementación según el diseño; guard `_creando` en la carga rápida.
- [ ] Suite verde y commit.

### Task 3: Atajos, notificaciones, sincronización y «Borrar todo» (3, 4, 5, 6)

**Files:** `wwwroot/js/acordate-atajos.js`, `wwwroot/js/acordate-notif.js`, `Services/NotificadorJs.cs`, `Services/NotificacionesService.cs`, `Services/Google/GoogleCalendarService.cs`, `Components/Configuracion/SeccionDatos.razor`; tests en `NotificacionesServiceTests`, `GoogleCalendarServiceTests`, `SeccionDatos`/`Configuracion` tests.

**Interfaces:** `INotificadorNavegador.MostrarAsync(string titulo, string cuerpo, string tag, string destino)` (destino relativo: `recordatorios?abrir={id}`, `calendario?dia=yyyy-MM-dd`, `recordatorios`); `NotificacionesService.OlvidarPospuestosAsync()`.

- [ ] Tests (fallan primero): aviso externo → destino `calendario?dia=…`; aviso de recordatorio → `recordatorios?abrir=…`; `OlvidarPospuestosAsync` deja `Pospuestos` vacío y nada en pantalla; pedido de sincronización durante una sincronización con pendientes → otra sincronización a los 3 s; sin pendientes → ninguna; «Borrar todo» desconecta Google.
- [ ] JS: los atajos ignoran `e.repeat` y no actúan con `.mud-popover-open` presente (se verifica en el navegador).
- [ ] Suite verde y commit.

### Task 4: Diseño y accesibilidad (7, 11)

**Files:** CSS de Inicio y Calendario (botones de vista), `VistaRecordatorio.razor`, `DialogoRecordatorio.razor`, componente de la grilla de racha, `SeccionPlegable.razor`, selectores de color (fondo, nota, etiqueta).

- [ ] Tests (fallan primero): casilla de checklist con `aria-label="Hecho: <texto>"`; cada día de la grilla de racha con texto accesible de fecha y estado; encabezado de `SeccionPlegable` con `aria-controls` que apunta a su contenido; grupo de colores con `role="radiogroup"` y flechas que mueven la selección.
- [ ] CSS: botón elegido con borde azul y sin fondo blanco (verificar en el navegador, oscuro y claro).
- [ ] Suite verde y commit.

### Task 5: IA (14, 15)

**Files:** `Services/Ia/RespuestasIa.cs`, `Components/Recordatorios/CargaRapidaDialogo.razor`; tests `RespuestasIaTests`, `CargaRapidaIaTests`.

- [ ] Tests (fallan primero): JSON con llaves en el texto previo («Claro {ver abajo}: {…}») se lee; coma final se acepta; hora «18:30:00»; pasos sin líneas ```` ``` ````, sin «Estos son los pasos:», sin `**`, «3.5 kg de harina» entero; fechas repetidas una sola vez y como mucho 10; «Entender con IA» con una repetición propia («todos los lunes…») conserva la repetición y el tipo Rutina; un `#tag` que vuelve en el título de la IA se saca.
- [ ] Suite verde y commit.
