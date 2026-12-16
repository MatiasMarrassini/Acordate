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

## Lista para elegir (2026-12-12)

Pedido de Matías: juntar detalles y funciones para elegir y hacerlos de una. Los números sirven para elegir.

### Errores
1. Cambiar el tipo de un recordatorio nuevo borra la checklist y los tags (también los pasos sugeridos por la IA).
2. Una rutina creada con la carga rápida sin hora no se puede volver a guardar desde el diálogo hasta ponerle una.
3. Doble Enter en la carga rápida crea el recordatorio dos veces; mantener apretada la `N` abre dos diálogos; los atajos andan con un menú abierto.
4. La notificación de un evento de Google abre el tablero, donde ese evento no está.
5. Un cambio guardado mientras se sincroniza con Google espera hasta 5 minutos.
6. «Borrar todos los datos» no borra los avisos pospuestos (y falta decidir qué hace con Google).

### Detalles de diseño
7. El botón elegido de «2 semanas / Mes» (Inicio) y «Mes / Semana» (Calendario) se ve blanco en modo oscuro.
8. Resúmenes del diálogo: «Todos los meses» sin el día, «· Google» de más en un General sin fecha, «Sin fecha» en una rutina (debería decir «Sin hora»).
9. Que se note más que un ítem puede tener varias etiquetas (el «+ Etiqueta» queda, pero no se ve claro).
10. Formato de hora 12 / 24 h en Configuración (el campo existe, no está en pantalla).
11. Accesibilidad: casillas que se anuncian todas «Hecho», grilla de racha y colores sin teclado.

### Carga rápida e IA
12. Frases que entiende mal: «el lunes a la mañana…», «a las 12 de la noche», «8 pm», «invitar a las 2 primas», «29 de febrero»; títulos que pierden palabras («La Plata viaje») o quedan con «:».
13. Rangos: «de 18 a 20» como Desde / Hasta.
14. «Entender con IA»: que entienda repeticiones («todos los lunes») y no meta los #tags en el título.
15. Pasos sugeridos sin ``` ni introducciones; horas con segundos; JSON rodeado de texto.

### Funciones nuevas
16. **Filtrar por varias etiquetas** (Matías), en Recordatorios, Notas y la pestaña Etiquetas, eligiendo «cualquiera» o «todas».
17. Pestañas configurables: mostrar, ocultar y reordenar.
18. Posponer desde la notificación de Windows (botones en la notificación).
19. Eventos de varios días (un viaje del 17 al 20).
20. «Deshacer» unos segundos después de borrar o archivar.
21. Vista «Hoy»: lo de hoy en una sola columna, para tener al costado.
22. Resumen de rutinas por semana o mes (además de la racha).
23. Plantillas: armar un recordatorio con su checklist una vez y reusarlo.
24. Notas: imágenes y colores de texto; editor con formato en la descripción de los recordatorios.
25. Exportar el calendario a `.ics` o imprimir la semana.
26. Usar Acordate desde el celular con los mismos datos (sincronizar vía Google Drive, diseño §11.4).

## Al final

- ~~Probar Google con una cuenta real~~ ✅ 2026-12-13: Drive y Calendar funcionan.
- Pendientes del informe de diferencias: formato de hora, sincronizar después de guardar durante otra sincronización, click en la notificación de un evento de Google, qué hace «Borrar todo» con Google.
- Fase 7: deploy a GitHub Pages y README con capturas.

## Orden decidido (2026-12-14)

1. **Un solo inicio de sesión con Google.** Un «Entrar con Google» pide Drive y Calendar juntos; en Cuenta y sincronización hay dos interruptores («Sincronizar mis datos con Drive», «Sincronizar con Google Calendar») que valen para toda la cuenta. Calendar sale de Integraciones.
2. **Landing y bienvenida.** Una landing estática en la raíz del sitio (la app en `/app/`), una bienvenida chica dentro de la app (Google recomendado o invitado con nombre) y páginas de privacidad y condiciones. Google las exige para dejar el modo de prueba.
3. **Publicar** en GitHub Pages y pedir la verificación a Google.
4. **Botones de sugerencias y de bugs.**
5. **Extensión para Edge** (abajo).

## Hecho: entrar con Google y guardar en Drive (punto 26) ✅ probado con la cuenta real el 2026-12-13

- Entrar con la cuenta de Google; los datos se guardan en la carpeta privada de la app en tu Drive.
- Cada dispositivo sigue con su copia local y sincroniza al abrir, al volver a la app y unos segundos después de cada cambio.
- Si se cambió lo mismo en dos dispositivos, se junta ítem por ítem y gana el cambio más reciente; los borrados se recuerdan.
- La clave de la IA no viaja. Para usarlo desde el celular, la app tiene que estar publicada.

## Lo último: extensión para Edge (decidido 2026-12-13)

- Para que los avisos salgan aunque la pestaña de Acordate esté dormida o cerrada: la app le pasa los próximos avisos y la extensión los programa con las alarmas del navegador, con «Posponer».
- Se publica en la tienda de complementos de Edge.
- Va al final, con la app ya pulida, para no tener que cambiarla muchas veces.
- Mientras tanto: Edge → Configuración → Sistema y rendimiento → «Nunca suspender estos sitios» con la dirección de Acordate.

## Pendientes menores de la tanda E

Quedaron anotados en las revisiones; ninguno rompe el uso diario.

- rangos ignoran «y media», la parte del día y am/pm en el fin («de 11 a 12 y media»)
- «de la mañana» después de un día se toma como hora («mañana leer el diario de la mañana»)
- «Entender con IA» pierde el «Hasta» de un rango
- si guardar falla, la carga rápida queda trabada hasta reabrirla
- un tooltip abierto (MudTooltip) frena los atajos
- las flechas eligen, pero Tab sigue pasando por cada opción del grupo
- Escape del selector de etiquetas suma un listener por cada etiqueta agregada
- Enter con el campo de etiqueta vacío no devuelve el foco al botón
- subir/bajar una pestaña junto a una oculta parece no hacer nada
- la dirección de Etiquetas puede quedar con «modo=todas» con una sola etiqueta
- «Hasta el» viejo puede mostrarse en la tarjeta/vista de uno que se repite (solo visual)
- «Esta semana» empieza siempre el lunes aunque la semana configurada empiece el domingo
- comentario de documentación mal ubicado en Rachas.cs
- si guardar falla por otra validación, «Hasta el» se borra antes
- Deshacer de uno que estaba en Google borra y vuelve a crear el evento (se pierde lo agregado en Google)
- backup editado a mano con Plantillas null o campos null puede romper pantallas
- una descripción vieja con líneas que empiezan con «-» se convierte en viñetas al editarla
- lo escrito en el campo simple antes de que cargue el editor de la descripción se puede perder
- el editor de la descripción acepta títulos y listas numeradas pegados
- borrar una plantilla no pide confirmación ni ofrece Deshacer
- «Desde plantilla» en la carga rápida descarta los #tags y la hora de fin escritos
- el menú «Desde plantilla» de Recordatorios no lleva el foco adentro al abrirse
- una foto con mucho detalle se rechaza en vez de probar con menos calidad

## Idea suelta — constancia de rutinas (Matías, 2026-12-16)

> Sin diseñar todavía: se profundiza en otra charla.

- **Una pestaña nueva, «Constancia»**, con todas las rutinas. Ejemplos: «Ir al gimnasio», «Hacer flexiones en casa», «Leer 30 min».
  - Muestra **los días del año como puntitos**, marcados los días en que se hizo.
  - Muestra **datos de constancia**: mejor mes, promedios, etc.
- **Un cuadrito de rachas en el Inicio**, para motivar. Cada rutina elige desde su tarjeta si aparece ahí o no.
- **Los datos alcanzan:** `Recordatorio.DiasCompletados` guarda cada día tildado y nunca se recorta (solo se saca un día si lo destildás). Los días «no hechos» no se guardan: se deducen de la repetición de la rutina (`Recurrencia.OcurreEn`). `Rachas` ya calcula la racha actual, la mejor y el resumen de la semana y del mes.
- **Punto a decidir:** si cambiás la repetición de una rutina (por ejemplo, de lunes a viernes pasa a todos los días), el pasado se recalcula con la regla nueva y cambian los días «no hechos» de antes. Para que la historia quede fija habría que guardar las reglas anteriores con su fecha.
  - **Propuesta (charlada con Matías el 2026-12-16):** al cambiar la repetición, guardar la regla vieja con la fecha hasta la que valió. La regla nueva vale de hoy en adelante, y el pasado se evalúa con la regla que regía cada día. Pesa casi nada: unos 100 bytes por cambio, contra unos 4 KB por año de días tildados. Las rutinas que ya existen arrancan sin historial de reglas y se comportan como hoy.
