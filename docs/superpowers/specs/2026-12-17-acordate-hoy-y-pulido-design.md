# Acordate: «Hoy» a todo el ancho y pulido visual — diseño

Fecha: 2026-12-17 · Estado: borrador para aprobar (revisado por un lector nuevo)

## Por qué

La app ya funciona; ahora Matías quiere que se vea y se sienta mejor. Hoy, en pantalla ancha, deja
dos tercios vacíos; los checks cuadrados nativos, el pie del diálogo del recordatorio, el número de
versión suelto y las flechitas de ordenar pestañas se ven «burdos»; y casi no hay animaciones (solo
la barra lateral y las secciones plegables). Además pidió un lugar para anotar cosas sueltas del día.

## Objetivos

- Aprovechar el ancho de Hoy con una segunda columna útil.
- Un «To do de hoy» temporal para anotar cosas del día, sin que se pierda nada sin querer.
- Una sola forma de check, redonda y animada, para todo lo que se «hace».
- Un diálogo de recordatorio más limpio.
- Ordenar arrastrando.
- Animaciones sutiles que den sensación de app pulida.

## No objetivos

- No se rediseñan las pantallas enteras ni la paleta de colores.
- El To do no se sincroniza con Drive ni va en el backup: es del día y del dispositivo.
- Nada de animaciones largas o vistosas que hagan sentir lenta la app.

## Anti-objetivos

- Que la app pese más o cargue más lento: lo extra se baja solo cuando se usa (como la IA).
- Perder texto del To do por recargar, por el cartel de «Actualizar» o porque cambió el día.
- Animaciones que molesten a quien pidió menos movimiento (`prefers-reduced-motion`): ahí se apagan.

## Se parte en dos tandas, publicadas por separado

### Tanda 1 — Hoy

**Dos columnas.** Hoy deja de tener `max-width: 560px`. En pantallas anchas (más de ~1000 px de
contenido) son dos columnas: a la izquierda lo de ahora (Atrasado, el día por horas, Rutina de
hoy); a la derecha, de arriba abajo, **To do de hoy**, **Lo importante** (el mismo panel del Inicio:
recordatorios activos, hasta 6 y «Ver todos», **sin** lo de hoy ni lo atrasado, que Hoy ya
muestra a la izquierda; vacío: «Nada más adelante. 🎉») y **Rachas** (el mismo panel del Inicio). Más angosto o
en el celular, una sola columna en este orden: To do, el día, Rutina, Lo importante, Rachas.
Matías usa Hoy siempre a todo el ancho; la columna angosta de la tanda E3 queda solo para pantallas
chicas.

**To do de hoy.**

```
To do de hoy                         [Mandar a Notas]
○ Llamar al dentista
◉ Comprar yerba            (tachado)
• Tel. plomero: 11 5555-0000
[ Escribí algo…                      ☐ Tarea ]
```

- Escribir y Enter agrega un renglón. Cada renglón es **tarea** (círculo que se tacha) o **texto**
  (un punto). El botón «☐ Tarea» del campo decide el tipo del próximo renglón y se acuerda de la
  última elección. Tocar el círculo de una tarea la tacha o destacha.
- **Cambiar el tipo:** cada renglón tiene, al pasar el mouse (o siempre en el celular), un menú «⋯»
  con «Convertir en tarea / en texto» y «Borrar». Tocar el texto lo edita ahí mismo. (Cambio sobre lo
  charlado: el círculo no puede cambiar el tipo porque tocarlo tacha la tarea.)
- **Guardado:** en IndexedDB, en el store `config` con la clave `todo-hoy` (local, como la clave de la
  IA: fuera del backup y de Drive). Se guarda con cada cambio. Guarda la fecha del día y los renglones.
- **Mandar a Notas:** crea una nota titulada `To do 17/12/2026` (fecha del To do, dd/MM/yyyy). Las
  tareas van como ítems de checklist de la nota (tildadas si estaban tachadas); el texto, como
  párrafos. Después, el To do queda vacío y un aviso dice «Mandado a Notas» con «Ver nota».
  Deshabilitado si está vacío.
- **Al cambiar de día (opción C, elegida):** si el To do guardado es de un día anterior y tiene algo,
  Hoy muestra arriba del To do: «Ayer te quedaron N cosas» (o «El 14/12 te quedaron…» si no fue ayer)
  con tres botones:
  - **Pasarlas a hoy:** pasan las tareas sin tachar y los textos; lo tachado se descarta.
  - **Mandar a Notas:** como arriba, con la fecha de ese día.
  - **Descartar:** se borra (con «Deshacer» en el aviso).
  Mientras no elija, el To do de hoy se puede usar igual (lo viejo queda guardado aparte hasta decidir).
  Si lo viejo solo tenía cosas tachadas, se descarta solo.
- **Si se juntan varios días sin decidir** (decisión de Claude, corregible): se guarda una lista de
  días pendientes, cada uno con su fecha. Un solo aviso: «Te quedaron N cosas de días anteriores»;
  los botones valen para todos. «Mandar a Notas» crea una nota por día; «Pasarlas a hoy» las agrega
  al final del To do de hoy en orden de fecha.
- **Varias pestañas o la app instalada abiertas a la vez** (decisión de Claude): cada cambio se
  guarda al instante y avisa a las otras pestañas (BroadcastChannel) para que recarguen el To do;
  además se recarga al volver a la pestaña. Así no se pisa lo escrito en otra.
- «Borrar todos los datos» también borra el To do.
- Si la app queda abierta pasada la medianoche, el cambio de día se detecta con el reloj que Hoy ya
  tiene (cada minuto).

### Tanda 2 — Pulido

**Checks redondos.** Los checks de «hecho» (Rutina de hoy, la lista de rutinas, la checklist del
recordatorio al verlo y al editarlo, el To do) pasan a un componente propio `CheckHecho`: círculo con
borde; al tildar se rellena con el color de acento y aparece la tilde con una animación corta
(~200 ms), y el texto al lado se tacha suave. Los checkbox de **elegir** (calendarios de Google,
filtro de tags, pestañas visibles, pasos sugeridos por la IA) siguen siendo cuadrados porque es la
convención de «selección», pero con el mismo estilo redondeado y colores del tema (decisión de
Claude: corregible).

**Diálogo del recordatorio (ver).**

```
Examen de aptitudes (SIDE)              ● Alta   ✏️  ⋮  ✕
…
```

- Arriba a la derecha: lápiz **Editar** (siempre visible, es lo más usado), **⋮** con «Guardar
  como plantilla» y «Borrar» (en rojo, con el ícono de papelera), y la **✕**.
- Se va el pie entero (Borrar, Guardar como plantilla, Cerrar, Editar). Borrar sigue pidiendo
  confirmación como hoy.

**Versión.** Pasa de suelta abajo a la derecha a debajo de la lista de categorías, en la columna
izquierda (en el celular, debajo de la lista).

**Ordenar arrastrando.** En Configuración → Pestañas, las flechas se reemplazan por un asa «≡» a la
izquierda de cada fila; se arrastra desde el asa (con el dedo también, sin pelear con el scroll) y
las demás filas se reacomodan animadas. Con el teclado, foco en el asa y flechas ↑↓ mueven la fila
(accesible, sin botones visibles). Se usa **SortableJS** (~15 KB comprimido), bajado solo al abrir
esa sección, con un módulo `acordate-ordenar.js` reutilizable (servirá para ordenar las rachas
más adelante). Inicio sigue fijo primero, sin asa.

**Animaciones** (todas cortas, 150–250 ms, y apagadas con `prefers-reduced-motion`):
- Diálogos: aparecen con fundido y escala de 0.96 a 1.
- Cambio de pestaña: el contenido entra con un fundido corto.
- Tarjetas: al pasar el mouse se elevan apenas (sombra y 1–2 px).
- Completar una rutina o un ítem: el check se anima y, si la fila desaparece de la lista, se va con
  fundido y colapso en vez de cortar de golpe.
- Renglones nuevos del To do y del pie de avisos: entran con un fundido corto.

## Cómo se construye (enfoques)

- **Arrastre:** A) SortableJS cargado a demanda — **elegido**: probado con el dedo y en Safari, trae
  la animación de reacomodo, poco peso y solo se baja cuando se usa. B) hecho a mano con pointer
  events — descartado: arrastrar bien en táctil con scroll tiene muchos casos y es fácil que quede
  trabado en el iPhone.
- **To do al cambiar de día:** A) se borra solo; B) lo pendiente pasa solo al otro día; C) pregunta
  — **elegido C**: nunca se pierde nada sin querer y no se acumula solo.
- **El check redondo (`CheckHecho`) se hace en la tanda 1**, porque el To do lo usa; en la tanda 2 se
  aplica al resto de la app.
- **SortableJS** va dentro de la app (`wwwroot/lib`), no de un CDN, para que ande sin internet.
- **Formato del To do:** lista de renglones que pueden ser tarea o texto (no texto libre ni todo
  check), porque hay cosas como un teléfono que no son tareas.
- **Animaciones:** CSS puro (transiciones y `@keyframes`), sin librerías.

## Lo que queda al constructor

- Nombres de componentes y archivos (salvo `CheckHecho`, `acordate-ordenar.js`, la clave
  `todo-hoy`, que se fijan acá).
- El punto exacto de corte de las dos columnas, siempre que el celular sea una columna.
- Los detalles finos de las curvas y duraciones dentro de 150–250 ms.
