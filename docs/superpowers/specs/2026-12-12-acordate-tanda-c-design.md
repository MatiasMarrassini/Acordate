# Tanda C — IA opcional (diseño)

Fecha: 2026-12-12 · Aprobado por Matías en la conversación («Sí, escribilo»).

## Intención

Que Acordate pueda usar una IA para ayudar a escribir, **sin que la IA aparezca en ningún lado hasta conectarla** (idea de Matías, ver `docs/mejoras.md`). Gemini gratis es el caso básico; quien tenga un plan pago de OpenAI o Claude también tiene que poder usarlo. Cada uso se prende o apaga por separado.

## Objetivos

- Configuración → **IA**: proveedor, clave y modelo, con «Probar conexión» y «Desconectar».
- Una vez conectada, una lista de **usos**, cada uno con su interruptor.
- **C1 (este plan):** la conexión y «Mejorar con IA» en las notas.
- **C2 (plan aparte, después):** «Entender con IA» en la carga rápida, «Sugerir pasos» en la checklist y fechas sin día explícito en las notas.

## No objetivos

- Servidor propio o proxy: la app sigue siendo solo del navegador.
- Chat con la IA, o IA que actúe sola sin que toques un botón.
- Mandar a la IA otras notas o recordatorios además del texto que estás mejorando.

## Anti-objetivos

- Que la clave termine en el backup, en el repo o en algún log.
- Que algo se reemplace sin vista previa.
- Que con la IA desconectada o con el uso apagado quede un botón, un texto o un hueco de la IA.

## Enfoques

1. **Elegido: llamadas directas desde el navegador a cada proveedor**, detrás de una interfaz `IClienteIa`. Los tres aceptan llamadas del navegador. Gemini y OpenAI se llaman con `HttpClient`; Claude con el SDK oficial `Anthropic` para C#, con el encabezado de acceso directo desde el navegador.
2. Un solo formato «compatible con OpenAI» para los tres: menos código, pero Claude y Gemini lo ofrecen como compatibilidad y no como su API principal; se descarta.
3. Un servidor intermedio que guarde la clave: más seguro, pero rompe la idea de app solo de navegador y suma hosting; se descarta.

## Cómo funciona

### Conexión (Configuración → IA)

- **Proveedor:** Gemini, OpenAI o Claude (botones tipo radio, como Tema).
- **Clave:** campo de contraseña con «Mostrar» y un enlace «Cómo conseguirla» a la página de claves de cada proveedor.
- **Modelo:** texto libre, que se completa con un modelo sugerido al elegir el proveedor:
  - Claude: `claude-opus-5-5`.
  - Gemini y OpenAI: el modelo económico vigente para texto. El id exacto se confirma contra la documentación de cada proveedor al implementar (tarea 1).
- **«Probar conexión»:** manda un pedido mínimo. Si responde, queda «✓ Conectado» y se guarda; si no, muestra el error en castellano y no se guarda.
- **«Desconectar»:** borra la clave y apaga todos los usos.
- **Aviso al conectar**, visible antes de probar: en los planes gratuitos el proveedor puede usar lo que le mandás para mejorar sus productos; conviene restringir la clave a la API y a las direcciones de la app (`localhost` y la de GitHub Pages).
- **Usos** (aparecen solo con la conexión hecha): «Mejorar con IA en las notas» (prendido por defecto). En C2 se suman los otros tres, apagados por defecto.

### Dónde se guarda

- Un registro aparte, `ConexionIa`, en el almacén `config` de IndexedDB con su propia clave (`"ia"`), no dentro de `Configuracion`.
- Por eso **no entra en el backup**, y «Borrar todos los datos» también lo borra.
- Guarda: proveedor, clave, modelo, si la prueba salió bien y los interruptores de cada uso.

### «Mejorar con IA» en las notas

- Un botón nuevo en la barra del editor, con un ícono de destellos, visible solo con la IA conectada y el uso prendido.
- Al tocarlo abre un menú con cuatro acciones: **Corregir**, **Hacer más claro**, **Resumir**, **Pasar a lista**.
- **Sobre qué trabaja:** el texto seleccionado; si no hay selección, toda la nota.
- **Vista previa:** un panel con el resultado y tres botones: **Reemplazar** (cambia lo seleccionado o toda la nota), **Insertar debajo** (agrega el resultado después de la selección o al final) y **Descartar**. Mientras espera muestra «Pensando…» y se puede cancelar.
- El resultado entra como texto plano: el formato de lo reemplazado se pierde. «Pasar a lista» entra como lista con viñetas.
- **Qué se manda:** las instrucciones de la acción (en castellano rioplatense, «respondé solo con el texto resultante») y el texto. Nada más.

### Errores

Todos en castellano y sin tocar la nota:
- clave inválida o sin permiso → «La clave no es válida. Revisala en Configuración → IA.»;
- cuota agotada → «Se acabó la cuota del proveedor. Probá más tarde.»;
- sin red o el proveedor no contesta en 30 s → «No se pudo contactar a la IA. Revisá la conexión.»;
- el proveedor se niega a procesar el texto → «El proveedor no quiso procesar este texto.»;
- cualquier otro → «La IA devolvió un error (código N).»

## Restricciones

- Sin dependencias nuevas salvo el paquete oficial `Anthropic` para el proveedor Claude.
- Pedidos con Claude: `claude-opus-5-5` sugerido, esfuerzo bajo (`effort: low`), sin `temperature`, con el respaldo ante rechazos del servidor (`fallbacks: "default"`, beta `server-side-fallback-2026-07-01`).
- Tiempo máximo por pedido: 30 s.
- Los tests usan una IA simulada; ninguno llama a un proveedor real.

## Decisiones que quedan para quien implementa

- Los textos exactos de las instrucciones de cada acción.
- El ícono del botón, dentro del estilo de la barra de Quill.
- Cómo se ve el panel de vista previa, siguiendo el estilo de los demás paneles.
