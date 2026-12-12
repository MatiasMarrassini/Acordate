# Acordate — Documento de diseño

> *Acordate — tu secretario personal.*
> Estado: **aprobado por Matías** (2026-12-09). Diseño final de la v1.
> Última actualización: 2026-12-11 (ajustado a lo implementado en las fases 1 a 6; ver [`2026-12-11_DRIFT_REPORT.md`](2026-12-11_DRIFT_REPORT.md))

Convención: lo marcado **(Matías)** lo definió el dueño del proyecto. Lo marcado **(propuesta)** lo propuso Claude: el dueño lo vio, pero se puede ajustar. Lo que no está marcado son consecuencias directas de esas decisiones.

---

## 1. Qué es y por qué

Acordate es un **HUB personal** de recordatorios, notas y calendario que vive en una pestaña de Microsoft Edge siempre abierta. Funciona como un secretario: muestra lo que importa hoy y avisa con notificaciones del navegador.

- **Para quién:** uso personal diario de Matías, y además proyecto de portfolio en GitHub (`MatiasMarrassini/Acordate`).
- **Por qué:** centralizar en un solo lugar las rutinas, los pendientes importantes, las ideas sueltas y el calendario, y que la app avise sin depender de acordarse de mirarla.
- **Prioridades (Matías):** que sea útil, rápido y lindo. Que sea C#/.NET suma para el CV, pero no está por encima de la utilidad.

## 2. Objetivos, no-objetivos y anti-objetivos

**Objetivos (v1)**
- Un Inicio que de un vistazo muestre el calendario cercano, lo importante y la rutina del día.
- Recordatorios de tres tipos (Rutina, General, Importante) con importancia, fechas, repetición y notificaciones.
- Tablero estilo Trello para seguir pendientes, con historial de avances.
- Calendario con vistas mensual y semanal.
- Notas rápidas estilo Notas de iPhone / Keep.
- Sincronización bidireccional con Google Calendar.
- Modo claro y oscuro.
- Publicado en GitHub Pages como PWA instalable.

**No-objetivos (v1)**
- Multiusuario, cuentas propias o compartir tableros.
- Sincronizar notas con Google Keep o con Notas de iPhone (no hay API viable; ver §10).
- Usar la app desde el celular con los datos sincronizados (queda para el futuro, vía Google Drive).
- Notificaciones con Edge cerrado (requeriría backend con Web Push).
- Personalización visual avanzada: fondos y colores propios (va después de la v1).

**Anti-objetivos (cosas que harían fracasar el proyecto aunque "funcione")**
- Que se vea recargado o genérico, con estilo Material por defecto. Tiene que verse sobrio y prolijo, como la maqueta.
- Que las rutinas (por ejemplo, "sacar la basura") tapen o compitan con lo realmente importante.
- Perder datos: nada se borra solo y siempre hay forma de exportar.
- Que se pierda un aviso sin enterarse: lo que vence con la app cerrada o dormida se muestra al volver.
- Ensuciar el calendario principal de Google del usuario.

## 3. Restricciones

- **Sin backend.** Todo corre en el navegador. El hosting es estático (GitHub Pages).
- **Navegador objetivo:** Edge (Chromium) en Windows, con la pestaña siempre abierta. Otros navegadores Chromium deberían funcionar, pero no son prioridad.
- **Contexto seguro obligatorio:** las notificaciones y el Service Worker no funcionan en `file://`. En desarrollo se usa `localhost`; en producción, HTTPS de GitHub Pages.
- **Suspensión de pestañas de Edge:** si Edge duerme la pestaña, no hay notificaciones. El usuario debe agregar el sitio a *Configuración → Sistema y rendimiento → "Nunca suspender estos sitios"*. La app lo recuerda en Configuración → Notificaciones.
- **Throttling de pestañas en segundo plano:** Chromium limita los timers de pestañas ocultas a, como mucho, uno por minuto. Por eso el chequeo de recordatorios es cada ~1 minuto y la precisión de los avisos es de ±1 minuto.
- **Google OAuth sin backend:** se usa el flujo de token del navegador (Google Identity Services). El token dura ~1 hora y se renueva cuando hace falta; puede requerir un clic del usuario si la renovación silenciosa falla. Proyecto de Google Cloud en modo "prueba", con el mail de Matías como usuario de prueba.

## 4. Enfoques considerados

| # | Enfoque | A favor | En contra |
|---|---|---|---|
| 1 | **Blazor WebAssembly + MudBlazor** ✅ elegido (Matías) | C# de punta a punta (suma al CV); componentes funcionales listos; rendimiento de sobra para el uso | Primera carga de 2–4 MB (irrelevante con la pestaña siempre abierta); el estilo por defecto es Material, así que el look tipo Trello se hace con CSS y componentes propios |
| 2 | Svelte o React + TypeScript | Lo más liviano y con el mayor ecosistema visual | No aporta al perfil .NET |
| 3 | Vanilla JS (como Mapa-Correlativas) | Cero dependencias | Cuesta mucho más que quede prolijo |
| — | Backend ASP.NET local | — | Obliga a tener un servidor corriendo; descartado |

## 5. Arquitectura

- **Blazor WebAssembly standalone** (.NET actual con soporte LTS o STS vigente), configurado como **PWA** (manifest + Service Worker, funciona offline).
- **MudBlazor** con un tema propio, solo para lo funcional: diálogos, inputs, selectores de fecha y hora, menús, snackbars y switches.
- **Componentes y CSS propios** para el layout, la barra lateral, el tablero, las cards, el calendario y las notas. Así se logra el look de la maqueta.
- **Persistencia:** IndexedDB a través de un módulo JS chico, llamado con JS interop.
- **Capas (propuesta):**
  - `Models`: entidades.
  - `Services`: lógica de recordatorios, recurrencias, notificaciones y archivado.
  - `Storage`: interfaces `IRepositorio<T>`, `IAlmacenConfiguracion` e `IAlmacenEstadoAvisos`, con sus implementaciones en IndexedDB.
  - `Services/Google`: la sincronización con Google Calendar, detrás de `IClienteGoogle` (la única pieza que habla con la API). No hay una interfaz `ISyncProvider` general: se agrega cuando llegue un segundo proveedor (§11.4).
  - `Components` y `Pages`.

  La idea es que sumar la sincronización vía Google Drive en el futuro no obligue a rehacer nada.
- **Notificaciones:** se usa `Notification` del navegador, por interop. La lógica corre en el hilo de la app (no en el Service Worker), porque la pestaña está siempre abierta.

## 6. Navegación y layout

**Barra lateral izquierda (Matías)**
- Por defecto está **minimizada** y se **expande al pasar el mouse**. Se puede **fijar abierta** con un botón.
- (propuesta) Minimizada muestra solo los íconos (~52–56 px).
- (propuesta) Al expandirse por hover se superpone al contenido sin moverlo. Fijada, empuja el contenido.
- (propuesta) El estado (fijada o no) se recuerda.
- Contenido, de arriba hacia abajo:
  - Logo y nombre **Acordate**.
  - Inicio, Calendario, Recordatorios, Notas, Etiquetas (teclas `1` a `5`).
  - *(espacio)*
  - Fijar/Desfijar.
  - **Tuerca → Configuración (Matías)**.
- No hay barra superior. Cada página tiene su propio encabezado.

**Fondo:** color o degradé de fondo tipo Trello, con paneles grises claros encima (ver §12).

## 7. Inicio

Diseño aprobado por Matías en la maqueta.

- **Encabezado:** saludo según la hora ("Buen día / Buenas tardes / Buenas noches, Matías") y la fecha completa.
- **Selector "2 semanas / Mes"** (Matías). La vista por defecto se elige en Configuración.
  - *2 semanas:* desde el lunes de la semana actual hasta el domingo de la siguiente.
  - *Mes:* el mes actual completo.
  - Hoy queda resaltado.
  - Cada evento es un chip con borde izquierdo del color de su importancia. Los eventos que vienen de Google Calendar usan el color de su calendario de origen.
- **Panel "Lo importante":**
  - Muestra los recordatorios **Importantes** y **Generales** pendientes o en curso que tengan fecha, más cualquier recordatorio con importancia Alta o Urgente.
  - (propuesta) Orden: primero por importancia (Urgente → Baja), después por fecha más cercana. Muestra hasta 6, con un enlace "Ver todos" que lleva al tablero.
  - Cada card lleva la barrita de importancia y el chip de fecha. El chip es **rojo si vence hoy o ya venció**. También lleva íconos de campana (notifica), notas (tiene historial) y Google (sincronizado).
- **Panel "Rutina de hoy":** las rutinas que tocan hoy, ordenadas por hora, como lista para tildar. Tildar marca "hecho" solo por hoy.
- Click en una card o un evento → abre el detalle del recordatorio (diálogo).

## 8. Recordatorios

### 8.1 Tipos (Matías)

| Tipo | Ejemplo | Fecha/hora | Notifica por defecto | Importancia por defecto | Dónde vive |
|---|---|---|---|---|---|
| **Rutina** | "Sacar la basura a las 8" | Hora fija, se repite | Sí | Baja | Lista de rutinas + "Rutina de hoy" |
| **General** | "Hacer un proyecto con Claude para tener un asistente" | Opcional | No | Ninguna/Baja | Tablero |
| **Importante** | "Comprar hoy comida para el perro, casi se termina" | Sí (día; hora opcional) | Sí | Alta | Tablero + Inicio |

El tipo **solo completa valores por defecto**. Todos los campos se pueden cambiar después: por ejemplo, una rutina de importancia Alta.

### 8.2 Campos

- `Titulo` (obligatorio) y `Descripcion` (opcional).
- `Tipo`: Rutina / General / Importante.
- `Importancia` (Matías pidió un selector). (propuesta) 4 niveles: **Baja** (verde), **Media** (amarillo), **Alta** (naranja), **Urgente** (rojo).
- `Fecha` y `Hora` opcionales. Sin hora = "todo el día". `HoraFin` opcional («Hasta», mismo día, solo con hora). En el diálogo, «Todo el día» es un switch: apagado muestra **Desde** y **Hasta** ([diseño](superpowers/specs/2026-12-12-acordate-ver-editar-design.md)). Las horas se escriben con máscara: «2359» → 23:59, «930» → 09:30.
- `Repeticion` opcional:
  - (propuesta) diaria; semanal, eligiendo los días; o mensual, el mismo día del mes.
  - Las rutinas siempre tienen repetición.
  - (propuesta) Un Importante con repetición vuelve a "Pendiente" con la próxima fecha cuando se finaliza.
- `Notificar` sí/no, y `AvisoAnticipado` (propuesta): en el momento, 5 min, 15 min, 1 h o 1 día antes.
- `Estado`: Pendiente / En curso / Finalizado (tablero). En las rutinas: hecho/no hecho **por día**.
- `EnviarAGoogle` sí/no (ver §11).
- `Historial`: lista de avances (fecha + texto).
- Metadatos: `Id` (GUID), `CreadoEn`, `ActualizadoEn`, `FinalizadoEn`, `Archivado`, y datos de sincronización (`GoogleEventId`, `GoogleEtag`, `UltimaSync`).

### 8.3 Tablero (pestaña Recordatorios)

- Columnas fijas: **Pendiente → En curso → Finalizado** (Matías). Las cards se arrastran entre columnas y también se reordenan dentro de cada una.
- En el tablero van los **Generales** e **Importantes**. Las **Rutinas** no van en el tablero: tienen una sección propia en la misma pestaña, una lista para crearlas y editarlas.
- **Checklist** (tanda D): un recordatorio puede tener pasos tildables. Se arman en la sección «Checklist» del formulario y se tildan en la vista de lectura; la card muestra «☑ 1/3». No viaja a Google y tildar no cuenta como cambio para Google.
  - **«Sugerir pasos»** (tanda C2, con la IA conectada y el uso prendido): la IA propone pasos a partir del título y la descripción; se eligen con casillas y se suman a la checklist del formulario, que se guarda con «Guardar».
- **Rachas** (tanda D): cada rutina muestra «🔥 N» desde 2 ocurrencias seguidas tildadas, contando solo los días en que le toca; hoy sin tildar no corta. Su vista de lectura muestra la racha actual, la mejor y las últimas 4 semanas.
- (propuesta) La pestaña tiene un selector arriba: **Tablero | Rutinas | Archivo**.
- Cada card tiene un **historial de avances** (Matías). Ejemplo: "Se realizó la compra, la comida debería llegar el martes".
- (propuesta) Al pasar una card a "En curso" se le puede cambiar la fecha desde su detalle (por ejemplo, "martes: verificar que llegó") y vuelve a avisar en esa fecha. Soltarla en la columna no abre ningún paso extra.
- "+ Agregar" al pie de cada columna crea una card rápida (solo título). Click en una card (o en cualquier recordatorio existente, desde cualquier pestaña) → **vista de lectura**: título, importancia, descripción, cuándo, avisos, tags e historial (con «Agregar avance»). Desde ahí: **Editar** (abre el formulario y al terminar vuelve a la vista), **Borrar** (con confirmación; si está en Google, también se borra allá) y Cerrar. Uno nuevo se abre directo en el formulario.
- **Finalizado → Archivo:** las cards quedan visibles en Finalizado durante **7 días** (configurable) y después se archivan solas (Matías: "minimizarse o borrarse en algunos días"). (propuesta) Se archivan en lugar de borrarse. En el Archivo se pueden buscar, restaurar o borrar definitivamente a mano, con confirmación.

### 8.4 Notificaciones

- Un chequeo cada ~60 s busca recordatorios con `Notificar = true` cuyo momento de aviso (fecha/hora − aviso anticipado) ya pasó y que todavía no se avisaron.
- La notificación muestra el título, la hora y un ícono según la importancia. Click en la notificación → enfoca la pestaña y abre el recordatorio.
- Se guarda un registro de los avisos ya enviados por ocurrencia (id del recordatorio + fecha de la ocurrencia), para no repetir.
- **Avisos atrasados:** al abrir la app, o al volver de una pestaña dormida, se detectan los avisos vencidos que no se enviaron y se muestran juntos en un panel o snackbar "Te perdiste esto mientras no estabas". (propuesta) Para no inundar de notificaciones del sistema, se manda **una sola** notificación resumen.
- Los recordatorios sin hora (todo el día) avisan a una hora por defecto configurable. (propuesta) 9:00.

## 9. Calendario (pestaña)

- Vistas: **Mes** y **Semana** (propuesta: la de semana con franjas horarias, como la referencia de Trello), con navegación anterior/siguiente/hoy.
- Muestra los recordatorios con fecha (de todos los tipos; las rutinas, opcionalmente, con un filtro "mostrar rutinas") y los eventos traídos de Google Calendar.
- Click en un día vacío → crear recordatorio en esa fecha. Click en un evento → detalle.
- **Teclado** (tanda D): en el mes, el Tab entra a un solo día (hoy, si está a la vista); las flechas mueven el día marcado y Enter o Espacio crean un recordatorio ese día. Los chips y «+N más» se alcanzan con Tab y se abren con Enter o Espacio.
- (propuesta) Arrastrar un **recordatorio** a otro día le cambia la fecha. Solo se arrastran los que no se repiten: mover uno con repetición cambiaría toda la serie. Los eventos de otros calendarios de Google no se pueden arrastrar (solo lectura).

## 10. Notas (pestaña)

- Estilo **Notas de iPhone / Keep** (Matías): notas rápidas para cosas sueltas ("Películas: Uncharted, La La Land", "Ideas regalos").
- Grilla de tarjetas con título y cuerpo:
  - **Cuerpo con formato** (tanda B, [diseño](superpowers/specs/2026-12-11-acordate-tanda-b-design.md)): negrita, cursiva, subrayado, tachado; título, subtítulo y texto; viñetas, numeradas y **listas tildables**; enlaces. El editor es Quill 2.0.3, copiado en `wwwroot/lib/quill`.
  - Se guarda el documento de Quill en `Nota.Formato` y su texto plano en `Nota.Cuerpo` (lo que se busca). Las notas viejas, sin formato, muestran sus líneas con `-` como viñetas y se convierten al editarlas.
  - Los ítems tildables **se tildan desde la tarjeta** sin abrir la nota; tildar no la reordena.
  - **Nota → recordatorio:** las líneas que nombran un día se sugieren como «Agregar al calendario»; el botón «Crear recordatorio» de la barra usa la línea del cursor. Las dos usan el intérprete de la carga rápida y abren el diálogo de recordatorio ya cargado.
  - **«Buscar fechas con IA»** (tanda C2, uso propio): suma a esas sugerencias, marcadas con ✨, las líneas con fechas sin día explícito («la semana que viene», «el finde»). Desaparecen al cambiar el texto.
  - **«Mejorar con IA»** (tanda C1, [diseño](superpowers/specs/2026-12-12-acordate-tanda-c-design.md)): con la IA conectada y el uso prendido, un botón de la barra ofrece Corregir, Hacer más claro, Resumir o Pasar a lista sobre lo seleccionado (o toda la nota). El resultado se ve antes de aplicarlo: Reemplazar, Insertar debajo o Descartar. Entra como texto plano («Pasar a lista», como viñetas).
  - Se pueden **fijar arriba**, tienen **color** opcional y hay **búsqueda**.
  - Se guardan solas.
- Las notas son independientes de los recordatorios. El historial de avances de una card no es una nota.

## 10 bis. Etiquetas (tags)

Agrupan por tema recordatorios y notas ([diseño](superpowers/specs/2026-12-11-acordate-tags-design.md)). Ejemplo: «Facultad» en la nota «estudiar capítulo 3», en el recordatorio «examen» y en la rutina «clases».

- Un tag es un nombre (1 a 30 caracteres, sin distinguir mayúsculas ni tildes) y un color de una paleta de 8. Se crea solo la primera vez que se usa, con el color menos usado. Un ítem puede tener varios.
- **Se ponen** con «+ Etiqueta» en el diálogo de recordatorio (debajo de Importancia) y en la nota (debajo del título), o con `#facultad` en la carga rápida y en «+ Agregar» del tablero. En el campo, Enter usa el nombre exacto o la primera sugerencia; un nombre nuevo parecido a otro se crea con «Crear «…»».
- **Se ven** como chips de color en las cards y en las tarjetas de notas (hasta 3 y «+N»). Tocar uno abre la pestaña Etiquetas con ese tag.
- **Filtro** «Todas las etiquetas / un tag» en Recordatorios (tablero y rutinas) y en Notas. No se recuerda entre visitas. Con un filtro puesto, «+ Agregar» le pone ese tag a la card nueva.
- **Pestaña Etiquetas:** los tags con su cantidad (recordatorios activos y notas) y, al elegir uno, su calendario (2 semanas o mes, rutinas incluidas), sus recordatorios activos y sus notas.
- La lista vive en la Configuración (`Etiquetas`: id, nombre, color) y entra en el backup; recordatorios y notas guardan ids. Un id que ya no existe se ignora. Los eventos de Google no llevan tags.

## 11. Integraciones

### 11.1 Viabilidad analizada

| Servicio | ¿Viable? | Detalle |
|---|---|---|
| Google Calendar | ✅ | API oficial + OAuth en el navegador, sin backend |
| Calendario de Apple | ⚠️ Indirecto | iCloud CalDAV no se puede llamar desde el navegador. Se cubre agregando la cuenta de Google en el iPhone |
| Google Keep | ❌ | Su API es solo para cuentas de empresa (Workspace) |
| Notas de iPhone | ❌ | No hay API pública |

### 11.2 Sincronización con Google Calendar: en ambos sentidos (Matías)

- **Calendario propio (propuesta):** Acordate crea en Google un calendario llamado **"Acordate"** y **escribe solo ahí**. Nunca modifica el calendario principal.
- **Qué se manda (propuesta):** los recordatorios con `EnviarAGoogle = true` que tienen fecha. Las rutinas se mandan aunque no tengan fecha: la serie empieza el día en que se crearon.
  - Por defecto: **sí** en Importantes, **no** en Rutinas y no aplica a los Generales sin fecha.
  - Las repeticiones se mandan como eventos recurrentes (RRULE).
  - Los avisos de Google del evento quedan desactivados (`reminders.useDefault = false`, sin avisos propios), para no duplicar notificaciones en el celular.
  - Los eventos con hora terminan en «Hasta» si hay; si no, duran 30 minutos. Los de todo el día ocupan el día entero. Un fin cambiado en Google vuelve como «Hasta» (salvo que sea exactamente la media hora o caiga otro día).
- **Qué se trae:** los eventos de los calendarios que el usuario elija en Configuración → Integraciones. Se muestran en el Inicio y en el Calendario con el color de su calendario de origen.
- **Otros calendarios de Google = solo lectura (Matías).** Acordate solo crea, edita y borra eventos en su propio calendario "Acordate". Los eventos de los demás calendarios se ven, pero no se pueden editar ni arrastrar. Permisos OAuth: `calendar.readonly` para leer y listar los demás calendarios, y `calendar.app.created` para crear y gestionar el calendario propio.
- **Eventos traídos = modelo aparte (decisión del implementador, revisable):**
  - Se guardan en un **caché local** propio (`EventoExterno`: id de Google, calendario, título, inicio/fin, todo el día, color, ubicación, enlace al evento en Google, `updated`). Así se ven aunque no haya conexión.
  - **No son recordatorios.** No tienen importancia, no aparecen en "Lo importante" y no van al tablero.
  - **No disparan notificaciones del navegador por defecto**, porque Google ya avisa en el celular. Una opción en Configuración → Notificaciones, *"Avisar también eventos de Google"* (desactivada por defecto), las habilita con un aviso de 10 minutos antes.
  - Desde el detalle de un evento traído se puede **"Crear recordatorio a partir de este evento"**, que lo copia como recordatorio de Acordate.
- **Cambios hechos en Google sobre el calendario "Acordate":** en eventos **no recurrentes**, los cambios de título, fecha y hora se reflejan en el recordatorio. En eventos **recurrentes**, manda Acordate: ver el mapeo de repeticiones abajo.
- **Conflictos:** si el recordatorio no tiene cambios sin mandar, gana lo que vino de Google. Si cambió de los dos lados, gana el más reciente (`ActualizadoEn` contra el `updated` de Google). Así un reloj de la PC desfasado no hace perder cambios hechos en Google.
- **Mapeo de repeticiones (decisión del implementador, revisable):**
  - El modelo local es **regla + estado por ocurrencia**: las rutinas guardan "hecho" por fecha, y no se crean registros por cada ocurrencia.
  - **Rutinas** con `EnviarAGoogle`: se mandan como **una serie recurrente (RRULE)**. Si en Google se edita o borra una ocurrencia suelta, se ignora y la próxima sincronización no la pisa. Si se borra la serie entera, el recordatorio pasa a `EnviarAGoogle = false` y no se borra.
  - **Importantes o Generales con repetición:** se mandan como **un solo evento** con la fecha de la próxima ocurrencia. Al finalizar, el recordatorio avanza a la siguiente fecha y el mismo evento se mueve. Así se evita una serie en Google que no refleja el estado real.
- **Ciclo de vida del evento en Google (decisión del implementador, revisable):**
  | Acción en Acordate | Evento en Google |
  |---|---|
  | Finalizar | Se mantiene, con el título prefijado `✓ ` (queda como registro en el calendario) |
  | Archivar (automático a los 7 días) | Se mantiene sin cambios |
  | Restaurar desde el Archivo | Se quita el `✓ `; si el evento ya no existe, se vuelve a crear |
  | Borrar definitivamente | Se borra el evento |
  | Desactivar `EnviarAGoogle` | Se borra el evento |
  | Evento borrado en Google (no recurrente) | El recordatorio se archiva (no se borra) |
- **Frecuencia:** al abrir la app, cada ~5 min y después de guardar un cambio. Se usa `syncToken` para traer solo lo que cambió.
- **Sin login o sin conexión:** la app funciona 100% local y encola los cambios para la próxima sincronización.
- **Estado de la conexión:** Desconectado, Conectado, **Reconectar** (el token no se pudo renovar en silencio: hace falta un clic) o **Error** (sin red, o Google respondió mal; la sincronización periódica reintenta sola). En Reconectar y Error, el Inicio y el Calendario muestran un aviso arriba con la acción para resolverlo. Al abrir la app, si había sesión, se reconecta en silencio, sin abrir ventanas.

### 11.3 IA opcional (tanda C)

- Gemini, OpenAI o Claude con la clave propia del usuario, llamados directo desde el navegador (`Services/Ia`, detrás de `IClienteIa`; Claude con el SDK oficial `Anthropic`). Modelos sugeridos: `gemini-3.5-flash-lite`, `gpt-6-luna`, `claude-opus-5-5` (editables).
- La conexión se guarda aparte (`ConexionIa`, store `config`, clave `"ia"`): **no entra en el backup**; «Borrar todo» la borra.
- Sin una conexión probada la IA no aparece en ningún lado. Cada uso tiene su interruptor; la IA solo actúa al tocar el botón y solo se manda el texto que se mejora. Espera máxima: 30 s.
- C2 (hecha): «Entender con IA» en la carga rápida (la IA completa la vista previa y vale mientras no se edite el texto; los #tags escritos se conservan), «Sugerir pasos» en la checklist y «Buscar fechas con IA» en las notas. Los tres arrancan apagados. Lo que la IA devuelve se pide como JSON o una línea por ítem y se lee en `RespuestasIa`; lo que no se puede leer da «La IA no devolvió una respuesta válida.».

### 11.4 A futuro (fuera de v1)

- Sincronizar todos los datos vía la carpeta oculta de la app en Google Drive, para usar Acordate desde el iPhone con los mismos datos.

## 12. Estilo visual

- **Referencia: Trello** (Matías): moderno, sobrio, con poca "basura" visual. Se toma como inspiración del lenguaje visual, sin copiar su marca, logo ni nombre.
- **Modo claro y oscuro (Matías)**, más "según el sistema" (propuesta).
- Elementos:
  - **Fondo** azul/violeta, sólido o con degradé suave.
  - **Paneles y columnas** grises claros con bordes de 12 px.
  - **Cards** blancas con bordes de 8 px, borde o sombra muy sutil y **barrita de color de importancia** arriba.
  - **Metadatos** con íconos chicos (reloj + fecha, campana, notas, Google).
  - **Chip de fecha rojo** si vence hoy o ya venció.
  - "+ Agregar" al pie de cada columna.
  - **Calendario** con grilla liviana, chips en color pastel y el día de hoy resaltado en azul.
  - Tipografía sans-serif limpia.
- **Modo oscuro (propuesta):**
  - Fondo casi negro.
  - Paneles `#161a1d`.
  - Cards `#22272b`.
  - Texto `#b6c2cf`.
  - Colores de importancia algo desaturados.
- **Referencia visual:** la maqueta aprobada está en [`maqueta-inicio.html`](maqueta-inicio.html) (abrir en el navegador). Define layout, proporciones, colores y comportamiento de la barra lateral. En la maqueta, la tuerca alterna el tema solo para la demo; en la app real abre Configuración.

## 13. Configuración

Se abre con la **tuerca** de la barra lateral (Matías). Lista de categorías a la izquierda y contenido a la derecha.

| Categoría | Opciones (propuesta) |
|---|---|
| **General** | Nombre para el saludo; formato de hora (24 h por defecto); primer día de la semana (lunes); días hasta archivar lo finalizado (7); hora de aviso de los recordatorios "todo el día" (9:00) |
| **Pestañas** | Vista por defecto del Inicio (2 semanas / Mes). *(Mostrar/ocultar y reordenar pestañas: después de la v1)* |
| **Diseño** | Tema: claro / oscuro / según el sistema. **Fondo** (tanda D): uno de la paleta para cada modo (lisos y degradés); se muestra solo la paleta del modo que se está viendo. O una imagen propia, que se achica a 1920 px y entra en el backup (con imagen, las muestras quedan atenuadas). Barra lateral. |
| **Etiquetas** | Lista de tags con su color y cuántos ítems los usan: cambiar el color, renombrar (no se acepta un nombre que ya existe) y borrar (con confirmación; se saca de todos los recordatorios y notas) |
| **Notificaciones** | Estado del permiso + botón para pedirlo; "Probar notificación"; aviso anticipado por defecto; guía para configurar "Nunca suspender este sitio" en Edge |
| **Integraciones** | Google Calendar: conectar/desconectar, elegir calendarios a traer, "Sincronizar ahora", estado de la última sincronización, cantidad de cambios que faltan mandar |
| **IA** | Proveedor (Gemini, OpenAI o Claude), clave, modelo y «Probar conexión», con el aviso de privacidad. Conectada: los usos con su interruptor y «Desconectar» |
| **Datos** | Exportar/importar JSON (backup completo de recordatorios, notas y configuración; al importar se olvidan los datos de sincronización con Google y la próxima sincronización vuelve a enlazar los eventos); ir al Archivo; borrar todo (con confirmación) |

## 14. Fases de construcción (propuesta)

Estado al 2026-12-11: fases 1 a 6 hechas (la 6 se hizo en dos partes: 6a leer, 6b escribir). De la 7 ya están el manifest, los íconos, el Service Worker y un README; falta el deploy a GitHub Pages y las capturas.

1. **Base:** proyecto Blazor WASM, layout con barra lateral, ruteo, temas claro/oscuro, capa de almacenamiento IndexedDB, modelo de datos, Configuración (estructura).
2. **Recordatorios:** tipos, detalle, tablero con drag & drop, rutinas, historial, archivo, notificaciones y avisos atrasados.
3. **Inicio:** saludo, calendario de 2 semanas/mes, "Lo importante" y "Rutina de hoy".
4. **Calendario:** vistas mes y semana.
5. **Notas.**
6. **Google Calendar:** OAuth, calendario "Acordate", sincronización bidireccional.
7. **PWA + deploy** a GitHub Pages, más un README para el portfolio con capturas.

Cada fase termina con algo usable.

## 15. Lo que queda a criterio del implementador

- Estructura exacta de carpetas y nombres de clases.
- Librería de drag & drop (el `MudDropContainer` de MudBlazor o una implementación propia con eventos HTML5).
- Librería para IndexedDB (un wrapper existente o un módulo JS propio).
- Formato exacto del JSON de exportación (versionado, para poder migrar).
- Íconos (el set de MudBlazor o Tabler).
- Detalles finos de la paleta, mientras se respete el look de la maqueta.
- Pruebas: tests unitarios de la lógica pura (recurrencias, cálculo de avisos, orden de "Lo importante", resolución de conflictos de sync).

## 16. Pendiente de confirmar

Nada. Lo único que estaba abierto (si se pueden editar los otros calendarios de Google) quedó resuelto: son solo lectura (§11.2).
