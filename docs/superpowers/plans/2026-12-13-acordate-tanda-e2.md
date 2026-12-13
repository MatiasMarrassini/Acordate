# Tanda E2 — Etiquetas, hora y pestañas (mejoras 9, 10, 16, 17) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que se note que se pueden poner varias etiquetas, filtrar por varias, elegir 12 o 24 h para mostrar las horas y mostrar, ocultar y reordenar las pestañas.

**Architecture:** El selector y el filtro de etiquetas son componentes propios (`Components/Etiquetas`); el filtro múltiple reemplaza a `FiltroEtiqueta` en Recordatorios y Notas, y la pestaña Etiquetas pasa a elegir varias. El formato de hora es un parámetro `bool doce` en `PresentacionRecordatorio` (sin estado estático, porque las pruebas corren en paralelo) que las vistas leen de `Configuracion.Formato24h`. Las pestañas configurables son dos campos nuevos de `Configuracion` que `NavItems` y `Atajos` respetan.

**Tech Stack:** Blazor WASM .NET 10, MudBlazor 9.15, bUnit + xUnit.

**Spec:** `docs/superpowers/specs/2026-12-12-acordate-tanda-e-design.md` (sección E2).

## Global Constraints

- La versión del backup no cambia; los campos nuevos de `Configuracion` tienen valores por defecto que reproducen lo de hoy.
- Inicio y Configuración no se pueden ocultar.
- Los campos para escribir la hora siguen en 24 h con la máscara; el formato solo cambia cómo se muestran.

## Review Focus

1. Un backup viejo (sin los campos nuevos) se importa y deja todas las pestañas visibles en el orden de siempre.
2. Con el filtro en «todas» y ninguna etiqueta tildada, se ve todo (no se vacía la lista).
3. Un tag borrado que seguía en el filtro deja de filtrar.
4. «12 h» muestra 00:30 como «12:30 a. m.» y 12:00 como «12:00 p. m.».
5. Con una pestaña oculta, su tecla no lleva a ningún lado y las demás siguen el orden visible.

---

### Task 1: Varias etiquetas a la vista (9)

**Files:** `Components/Etiquetas/SelectorEtiquetas.razor`; test `tests/Acordate.Tests/Components/SelectorEtiquetasTests.cs` (o el existente del selector).

- [ ] Tests: después de agregar una etiqueta con Enter, el campo sigue abierto y vacío; Escape lo cierra; con alguna puesta y el campo cerrado, el botón dice «+ Otra»; sin ninguna, «+ Etiqueta».
- [ ] Implementación y suite verde; commit.

### Task 2: Filtro por varias etiquetas (16)

**Files:** Create `Components/Etiquetas/FiltroEtiquetas.razor` (reemplaza a `FiltroEtiqueta.razor`), `Services/FiltroEtiquetasLogica.cs` (o un método estático en el componente); Modify `Pages/Recordatorios.razor`, `Components/Recordatorios/Tablero.razor`, `Components/Recordatorios/ListaRutinas.razor`, `Pages/Notas.razor`, `Pages/Etiquetas.razor`.

**Interfaces:** `public sealed record FiltroTags(IReadOnlyList<Guid> Ids, bool Todas)` con `bool Coincide(IReadOnlyCollection<Guid> etiquetas)` y `FiltroTags Aplicable(EtiquetasService)` (descarta ids borrados); `FiltroTags.Ninguno`.

- [ ] Tests: `Coincide` con «cualquiera» y «todas»; filtro vacío coincide con todo; id borrado se ignora; en Recordatorios y Notas, tildar dos etiquetas muestra los ítems con cualquiera de ellas y, en «todas», solo los que tienen las dos; crear con el filtro puesto le pone todas las elegidas; la pestaña Etiquetas acepta varias (`?id=…&id=…`) y muestra lo que coincide según el modo.
- [ ] Implementación y suite verde; commit.

### Task 3: Formato de hora 12 / 24 h (10)

**Files:** `Services/PresentacionRecordatorio.cs` (`Hora(TimeOnly, bool doce)`, parámetro `bool doce = false` en `TextoHoras`, `TextoFecha`, `ResumenCuando`), `Components/Configuracion/SeccionGeneral.razor` (opción), y las vistas que muestran horas (cards, calendario mes y semana, Inicio, rutinas, vista de lectura, avisos en pantalla, detalle de evento de Google, notificaciones).

- [ ] Tests: `Hora(09:30, doce: true)` → «9:30 a. m.», `Hora(00:30, true)` → «12:30 a. m.», `Hora(12:00, true)` → «12:00 p. m.», `Hora(18:05, false)` → «18:05»; Configuración → General tiene «24 h / 12 h» y guarda `Formato24h`; con 12 h, la card y la vista de lectura muestran «6:00 p. m.».
- [ ] Implementación y suite verde; commit.

### Task 4: Pestañas configurables (17)

**Files:** `Models/Configuracion.cs` (`List<string> PestanasOcultas`, `List<string> OrdenPestanas`), `Layout/NavItems.cs` (`Visibles(Configuracion)`), `Layout/Sidebar.razor`, `Services/Atajos.cs`, `Components/Configuracion/SeccionPestanas.razor`.

**Interfaces:** `NavItems.Visibles(Configuracion c) : IReadOnlyList<NavItem>` (orden y ocultas aplicadas; Inicio siempre); la tecla de cada pestaña es su posición visible (1…N).

- [ ] Tests: `Visibles` con orden y ocultas; Inicio no se puede ocultar; ids desconocidos en la configuración se ignoran y las pestañas nuevas aparecen al final; la barra lateral muestra solo las visibles en orden; la tecla `2` va a la segunda visible; en Configuración → Pestañas, ocultar/mostrar y subir/bajar guardan.
- [ ] Implementación y suite verde; commit.
