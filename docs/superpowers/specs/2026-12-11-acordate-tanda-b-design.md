# Tanda B — notas con formato — diseño

> Fecha: 2026-12-11. Origen: [`docs/mejoras.md`](../../mejoras.md), tanda B. Complementa el diseño general, §10 (Notas).

## Por qué

Matías quiere escribir notas como en Keep o Notas de Apple: con formato visible mientras escribe (sin símbolos tipo Markdown), listas para tildar, y que una nota con fechas no se quede en la nota: que se pueda pasar al calendario sin copiar a mano y sin IA.

## Qué entra

1. **Editor con formato.** Negrita, cursiva, subrayado, tachado; **tres tamaños**: título, subtítulo y texto (no un tamaño libre); listas con viñetas, numeradas y **tildables**; enlaces; «quitar formato». Barra de herramientas arriba del cuerpo de la nota, con el estilo de la app en claro y oscuro.
2. **Tarjetas con formato.** La grilla de Notas muestra el formato. Los ítems tildables **se tildan desde la tarjeta**, sin abrir la nota (como Keep).
3. **Nota → recordatorio.**
   - **Sugerencias de fechas:** debajo del cuerpo, las líneas donde se nombra un día («viernes 18 turno médico», «el 20/12 pagar la luz») aparecen como sugerencias «Agregar al calendario». Tocar una abre el diálogo de recordatorio ya cargado (título, fecha, hora, importancia), para confirmar o retocar. Una vez creado, esa sugerencia desaparece mientras la nota siga abierta.
   - **Cualquier línea:** un botón de la barra, «Crear recordatorio», toma la línea donde está el cursor y abre el mismo diálogo cargado con lo que se entienda de ella.
   - Las dos usan el intérprete de la carga rápida (tanda A). Una línea con solo una hora («a las 9 llamar») **no** es sugerencia: sin día explícito habría demasiado ruido.

## Cómo se guarda

- **Quill 2.0.3** (BSD-3) arma el editor. Se guarda copiado en `wwwroot/lib/quill/` (sin CDN: la app funciona sin conexión).
- La nota suma un campo `Formato`: el documento de Quill (su «Delta», JSON con el texto y sus atributos). `Cuerpo` sigue existiendo y guarda **el texto plano** del documento, siempre al día: lo usan la búsqueda de Notas, la búsqueda global y las sugerencias de fechas.
- **Notas viejas** (sin `Formato`): se muestran como hasta ahora (las líneas con `-` como viñetas). Al abrirlas en el editor se convierten: esas líneas pasan a lista con viñetas, el resto a texto. Se guardan con formato recién cuando se edita algo.
- **Seguridad:** el formato nunca se muestra como HTML suelto. Las tarjetas lo dibujan desde el documento con componentes de Blazor (el texto siempre escapado) y solo con los formatos permitidos. Los enlaces solo se aceptan con `http`, `https` o `mailto`; otro esquema se muestra como texto.
- **Backup:** no cambia de versión. `Formato` es un campo más: un backup viejo se importa como nota vieja; uno nuevo en una versión vieja de la app pierde el formato pero no el texto.

> Cambia lo anotado en `mejoras.md` («el backup sube de versión», «el HTML se limpia»): no hace falta subir la versión ni limpiar HTML porque no se guarda HTML.

## Enfoques

- **Quill, guardando su Delta** (elegido por Matías). Quill resuelve lo difícil de escribir con formato (Enter, pegar, deshacer, listas tildables). Su Delta es JSON estructurado: se dibuja sin HTML y permite tildar desde la tarjeta modificando una línea.
- **Quill, guardando HTML:** más simple de mostrar, pero obliga a limpiar HTML (riesgo de inyección) y tildar desde la tarjeta sería editar HTML.
- **Editor propio con lo que trae el navegador:** sin dependencias, pero lleno de casos raros a resolver uno por uno.

## Fuera de alcance

- El editor en la descripción de los recordatorios (queda para después).
- Imágenes, tablas, colores de texto, tamaños libres.
- Recordar qué sugerencias se descartaron entre una apertura y otra.
- IA (tanda C).

## Lo que decide quien construye

Íconos y orden de la barra, el texto exacto de las sugerencias, el estilo de los tildados (tachado y apagado, como Keep), cómo se ve una sugerencia.
