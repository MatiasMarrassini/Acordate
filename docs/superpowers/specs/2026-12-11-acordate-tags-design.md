# Tags (etiquetas) — diseño

> Fecha: 2026-12-11. Idea de Matías, anotada en [`docs/mejoras.md`](../../mejoras.md). Aprobado por Matías («Sí, escribilo»).

## Por qué

Matías quiere agrupar por tema cosas que viven en distintas pestañas. Ejemplo: con el tag «Facultad», la nota «estudiar capítulo 3», el recordatorio «examen» y la rutina «clases» quedan juntos, y se pueden ver todos a la vez, como un Inicio filtrado por ese tema.

## Qué entra

1. **Qué es un tag.** Un nombre y un color. Se crea solo la primera vez que lo usás, con un color que se elige automáticamente de una paleta. Un ítem puede llevar varios tags. Los nombres no distinguen mayúsculas ni tildes («facultad» y «Facultad» son el mismo tag) y se muestran como se escribieron la primera vez.
2. **Cómo se pone.**
   - **Diálogo de recordatorio:** una fila «+ Etiqueta» debajo de Importancia, siempre a la vista. Escribís y sugiere los tags que ya existen; Enter agrega el elegido o crea uno nuevo. Cada tag puesto se ve como un chip con ✕ para sacarlo.
   - **Nota:** la misma fila, debajo del título. Se guarda sola, como el resto de la nota.
   - **Carga rápida:** «#facultad examen el viernes» pone el tag «facultad» y lo quita del título. Si no existe, lo crea. También vale en «+ Agregar» del tablero y pasa al diálogo completo desde «Más opciones».
3. **Dónde se ven.** Chips de color en las cards del tablero y en las tarjetas de notas (como máximo 3 más «+N»). Tocar un chip abre la pestaña Etiquetas con ese tag elegido, sin abrir la card ni la nota.
4. **Pestaña Etiquetas** (nueva, quinta, tecla `5`):
   - Arriba, los tags como chips con su cantidad de ítems. Se elige uno, que queda en la dirección (`etiquetas?id=…`).
   - Abajo, todo lo de ese tag: el **calendario** (2 semanas o mes, como en Inicio), los **recordatorios** activos (no archivados) y las **notas**.
   - Sin tags todavía: un texto que explica cómo se crean.
5. **Filtro en Recordatorios y en Notas.** Un selector «Etiqueta» al lado de la búsqueda («Todas» o un tag) que filtra el tablero y las rutinas, o la grilla de notas. No se guarda entre visitas. El Calendario no lo suma: para eso está la pestaña.
6. **Configuración → Etiquetas** (categoría nueva, después de Diseño): la lista de tags con su color y cuántos ítems lo usan. Se puede cambiar el color, renombrar (si el nombre nuevo ya existe, no se acepta) y borrar (pide confirmación, y lo saca de todos los recordatorios y notas).

## Cómo se guarda

- La lista de tags vive en la **Configuración** (`Etiquetas`: id, nombre y color). Así entra en el backup sin cambiar su versión.
- Los recordatorios y las notas guardan los **ids** de sus tags. Renombrar no toca los ítems; un id que ya no existe (tag borrado, backup viejo) se ignora.
- Los eventos de Google **no** llevan tags (por ahora).

## Enfoques

- **Lista de tags en la Configuración, ítems con ids** (elegido): renombrar y cambiar el color son un solo cambio, sin tocar la base, y entra en el backup tal cual.
- **Ítems con el nombre del tag (texto):** más simple, pero renombrar obliga a reescribir cada ítem y el color no tiene dónde vivir.
- **Una tabla nueva en IndexedDB para los tags:** obliga a subir la versión de la base y del backup para algo chico.

## Fuera de alcance

- Tags en los eventos de Google.
- Tags en la búsqueda global.
- Filtro por tag en el Calendario (lo cubre la pestaña Etiquetas).
- Recordar el filtro elegido entre visitas.

## Lo que decide quien construye

La paleta exacta (8 colores legibles en claro y oscuro), los íconos, cómo se ven los chips y el selector, y el orden de la lista de tags (alfabético).
