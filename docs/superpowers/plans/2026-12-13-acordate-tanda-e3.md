# Tanda E3 — Avisos y calendario (mejoras 18–22) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Deshacer al borrar, eventos de varios días, pestaña «Hoy», resumen de rutinas y posponer desde la notificación de Windows.

**Architecture:** Deshacer usa el Snackbar de MudBlazor con una acción y una copia del ítem borrado que el servicio vuelve a guardar. Los eventos de varios días son un campo `FechaFin` en `Recordatorio` que `Recurrencia.OcurreEn` respeta; los avisos siguen mirando solo el primer día. «Hoy» es una página nueva con su `NavItem`. El resumen de rutinas sale de una función pura nueva en `Rachas`. Posponer desde Windows muestra la notificación con el service worker (con dos acciones) y el service worker le avisa a la app, que pospone con `NotificacionesService.PosponerAsync`.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9.15, bUnit + xUnit, service worker.

**Spec:** `docs/superpowers/specs/2026-12-12-acordate-tanda-e-design.md` (sección E3).

## Global Constraints

- La versión del backup no cambia; `FechaFin` es opcional y null reproduce lo de hoy.
- «Hoy» se puede ocultar como las demás pestañas; su tecla es su posición visible.
- Si el navegador no deja mostrar la notificación por el service worker, se muestra como hoy (sin botones).

## Review Focus

1. Un recordatorio de varios días avisa una sola vez (el primer día), aunque se vea en todos los días del rango.
2. Cambiar a «se repite» o sacar «Todo el día» borra el «Hasta el».
3. Deshacer después de que la lista ya se recargó devuelve el ítem con sus etiquetas, checklist e historial; si estaba en Google, se vuelve a crear allá.
4. La pestaña «Hoy» no muestra dos veces una rutina que además tiene fecha hoy.
5. Un pedido de posponer que llega para un aviso que ya no existe (recordatorio borrado) no rompe nada.

---

### Task 1: Deshacer al borrar (20)
**Files:** `Services/RecordatoriosService.cs` (`RestaurarAsync(Recordatorio copia)`), `Services/NotasService.cs` (`RestaurarAsync(Nota copia)`), `Components/Recordatorios/VerRecordatorio.razor`, `Components/Recordatorios/VistaArchivo.razor`, `Components/Notas/EditorNota.razor`.
- [ ] Tests: borrar desde la vista ya no pide confirmación y muestra «Borrado · Deshacer»; tocar Deshacer lo vuelve a guardar igual (etiquetas, checklist, historial); si tenía `GoogleEventId`, vuelve sin id y con cambios pendientes; lo mismo para una nota.

### Task 2: Eventos de varios días (19)
**Files:** `Models/Recordatorio.cs` (`DateOnly? FechaFin`), `Services/Recurrencia.cs`, `Services/CalculadorAvisos.cs`, `Services/PresentacionRecordatorio.cs` (`TextoFecha` con fin: «17 – 20 dic»), `Components/Recordatorios/DialogoRecordatorio.razor` («Hasta el»), mapeo de Google (`MapeoRecordatorio`, lectura).
- [ ] Tests: `OcurreEn` en cada día del rango; avisa solo el primer día; el diálogo muestra «Hasta el» solo con todo el día y sin repetición, y lo borra al cambiar; un fin anterior al inicio no deja guardar; a Google va como todo el día con fin exclusivo; un cambio de fin en Google vuelve.

### Task 3: Pestaña «Hoy» (21)
**Files:** Create `Pages/Hoy.razor`, `Services/AgendaHoy.cs`; Modify `Layout/NavItems.cs`.
- [ ] Tests: `AgendaHoy` separa atrasados, con hora (ordenados), todo el día y rutinas sin repetir; la página muestra los eventos de Google de hoy; «Hoy» es la sexta pestaña y se puede ocultar.

### Task 4: Resumen de rutinas (22)
**Files:** `Services/Rachas.cs` (`Resumen(Recordatorio, DateOnly hoy) : (int HechasSemana, int TocaSemana, int? PorcentajeMes)`), `Components/Recordatorios/ListaRutinas.razor`, `Components/Recordatorios/VerRecordatorio.razor`.
- [ ] Tests: semana de lunes a hoy, solo los días que tocan; último mes = últimos 30 días desde que existe; sin días que toquen, sin porcentaje; el texto aparece en Rutinas y en la vista.

### Task 5: Posponer desde la notificación de Windows (18)
**Files:** `Services/NotificadorJs.cs` (`MostrarAsync(..., string? posponer)`), `wwwroot/js/acordate-notif.js`, `wwwroot/service-worker.js`, `wwwroot/service-worker.published.js`, Create `Components/PosponerDesdeNotificacion.razor` (escucha al service worker y lee `?posponer=&min=`), `Layout/MainLayout.razor`.
- [ ] Tests: los avisos de recordatorios piden botones (pasan la clave) y los de Google o el resumen no; el componente pospone 10 min o 1 hora con la clave recibida; una clave que no existe no hace nada.
