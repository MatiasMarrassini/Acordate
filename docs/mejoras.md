# Acordate — Mejoras después de la v1

Lista de mejoras acordada con Matías el 2026-12-11. Cada tanda se diseña y se planifica por separado antes de construirla.
La conexión real con Google y el deploy a GitHub Pages (fase 7) quedan para el final.

**Orden (Matías, 2026-12-11):** tanda A ✅ → diálogo simple ✅ → tanda B ✅ → tags ✅ → tanda D ✅ → tanda C1 (IA: conexión y «Mejorar con IA») ✅ → tanda C2 ✅ → **al final** (prueba real de Google y de la IA, deploy).

## Tanda A — uso diario (diseño: `superpowers/specs/2026-12-11-acordate-tanda-a-design.md`, plan: `superpowers/plans/2026-12-11-acordate-tanda-a.md`)

1. **Carga rápida con lenguaje natural**, sin IA: escribir «mañana 9 pagar la tarjeta» y que complete fecha y hora.
2. **Posponer un aviso**: en 10 min, en 1 h, mañana; desde el panel de avisos. Los botones en la notificación de Windows quedan para después (requieren pasar las notificaciones al Service Worker).
3. **Atajos de teclado**: `N` crear, `/` buscar, `Esc` cerrar.
4. **Búsqueda global**: recordatorios, notas y archivo en un solo buscador.

## Tanda B — notas ✅ hecha

> Hecha el 2026-12-11 ([diseño](superpowers/specs/2026-12-11-acordate-tanda-b-design.md)). Cambió una cosa de lo anotado abajo: no se guarda HTML sino el documento de Quill, así que **el backup no cambia de versión** y no hace falta limpiar HTML.

- **Editor con formato**, como Keep o Notas de Apple: negrita, cursiva, subrayado, tachado, título y subtítulo, listas, enlaces y **listas tildables**. Tres tamaños (título, subtítulo, texto) en vez de un tamaño libre, para no recargar.
  - Las notas existentes se convierten solas (las líneas con `-` pasan a viñetas). El backup sube de versión y los viejos se siguen importando.
  - El HTML se limpia antes de mostrarlo. La búsqueda sigue funcionando sobre el texto.
  - Más adelante, el mismo editor en la descripción de los recordatorios.
- **Nota → recordatorio**: convertir una línea de una nota en recordatorio. Detectar fechas en una nota y sugerir agregarlas al calendario, en lo posible **sin IA**.

## Tanda C — IA (opcional)

- ✅ **C1** (hecha, [diseño](superpowers/specs/2026-12-12-acordate-tanda-c-design.md)): Configuración → IA y «Mejorar con IA» en las notas.
- ✅ **C2** (hecha, [plan](superpowers/plans/2026-12-12-acordate-tanda-c2.md)): «Entender con IA» en la carga rápida, «Sugerir pasos» en la checklist, «Buscar fechas con IA» en las notas.

Idea de Matías: la IA es una opción que **no aparece en ningún lado hasta conectarla**.

- **Configuración → IA**, un apartado propio:
  - La conexión: proveedor, clave y modelo, con «Probar conexión» (como en ApplyPilot). Pensado para que alguien con un **modelo pago mejor** también pueda usarlo; Gemini gratis es solo el caso básico.
  - Una vez conectado, aparecen **opciones para elegir hasta dónde se usa la IA**, una por una:
    - Lo más básico: el botón **«Mejorar con IA»** en las notas (corregir, aclarar, resumir, pasar a lista), siempre con vista previa y «Reemplazar / Insertar debajo / Descartar».
    - Más avanzado: ayuda en la carga rápida para frases libres, sugerir subtareas para un recordatorio, revisar una nota en busca de fechas. Lo que se pueda hacer sin IA se hace sin IA; la opción de IA lo mejora.
- **Cuidados**: sin servidor, la clave queda en el navegador. No va en el backup ni en el repo. Recomendar restringir la clave a la API y a las direcciones de la app. Avisar al conectar que en planes gratuitos el proveedor puede usar lo que se le manda. La IA solo actúa cuando el usuario toca el botón.

## Tanda D — extras

- ✅ **Antes de la tanda D** (hecho; ideas de Matías, 2026-12-12, [diseño](superpowers/specs/2026-12-12-acordate-ver-editar-design.md)): abrir un recordatorio existente en una **vista de lectura** con «Editar» y «Borrar»; «Todo el día» como switch con **Desde/Hasta**; hora con **máscara** («2359» → 23:59).

- ✅ **Tanda D** (hecha, [diseño](superpowers/specs/2026-12-12-acordate-tanda-d-design.md)): checklist dentro de un recordatorio; rachas en las rutinas con grilla de 4 semanas; fondo personalizado (paleta por modo o imagen propia); calendario usable con teclado.
- ✅ **Diálogo de recordatorio más simple** (hecho, [diseño](superpowers/specs/2026-12-11-acordate-dialogo-simple-design.md)) (idea de Matías, 2026-12-11): hoy muestra todo de golpe (tipo, importancia, fecha, hora, repetición, aviso, Google). Que por defecto se vea solo **título, descripción e importancia**, y el resto en secciones plegables («Cuándo», «Repetición», «Avisos», «Google»), cerradas al abrir.
  - A pensar: si una sección tiene algo cargado (por ejemplo una fecha), mostrar un resumen en su encabezado («Cuándo: mañana 9:00») o abrirla sola; y si el tipo se elige o se deduce (Rutina si hay repetición).
- ✅ **Tags (etiquetas)** (hechos, [diseño](superpowers/specs/2026-12-11-acordate-tags-design.md)) — van antes que el resto de la tanda D — para notas, recordatorios y eventos del calendario (idea de Matías, 2026-12-11). Ej.: el tag «Facultad» en la nota «estudiar capítulo 3», en el recordatorio «examen» y en la rutina «clases».
  - Filtrar por tag en cada pestaña.
  - Una **pestaña nueva de tags**: elegís o buscás un tag y ves todo lo de ese tag como un Inicio filtrado: arriba el calendario con sus eventos, después los recordatorios y después las notas.
  - A pensar en el diseño: color por tag, cómo se ponen rápido (por ejemplo `#facultad` en la carga rápida) y si los eventos traídos de Google pueden llevar tags (son de solo lectura en Google, pero el tag viviría en Acordate).
- Fondo personalizado (colores o imágenes).
- Accesibilidad: chips del calendario usables con teclado.

## Al final

- Probar Google con una cuenta real (Client ID + permiso `calendar.app.created`).
- Pendientes del informe de diferencias: formato de hora, sincronizar después de guardar durante otra sincronización, click en la notificación de un evento de Google, qué hace «Borrar todo» con Google.
- Fase 7: deploy a GitHub Pages y README con capturas.
