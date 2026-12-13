# Entrar con Google y sincronizar con Drive — diseño

Fecha: 2026-12-13. Es el punto 26 de `docs/mejoras.md` («usar Acordate desde el celular con los mismos datos»).

## Para qué

Matías quiere abrir Acordate en la compu y en el celular (o en otra compu) y encontrar lo mismo: recordatorios, notas y su configuración. Sin servidor propio y gratis: los datos van a **su propio Google Drive**, en la carpeta privada de la app.

## Decisiones de Matías

- **Entrar con Google es opcional.** Acordate sigue funcionando sin cuenta, como hoy, guardando en el navegador. La sincronización se activa en Configuración.
- **Un solo archivo con todo** en Drive (enfoque 1, abajo). Si con el tiempo las fotos lo hacen pesado, se pasa al enfoque 3 sin tirar nada.
- La extensión de Edge y la publicación en la tienda van al final, no en este trabajo.

## Objetivos

- Entrar con Google desde Configuración y, a partir de ahí, que todo lo que cambia en un dispositivo aparezca en los otros sin hacer nada.
- Seguir funcionando sin conexión: cada dispositivo conserva su copia local (IndexedDB) y sincroniza cuando puede.
- Juntar sin perder nada cuando se cambió en dos dispositivos: ítem por ítem, gana el cambio más reciente; los borrados se respetan.
- Que al entrar por primera vez en un dispositivo que ya tenía datos, esos datos se sumen a los de Drive (no se pisen).

## No objetivos

- Sincronización en vivo (al instante). Alcanza con: al abrir, al volver a la app y unos segundos después de cada cambio.
- Compartir datos entre personas distintas o cuentas distintas.
- Avisos en el celular con la app cerrada (necesitaría un servidor; queda afuera).
- Historial de versiones o deshacer a nivel Drive (Drive guarda revisiones por su cuenta, pero Acordate no las usa).
- Cifrado propio de los datos: quedan en el Drive del usuario, protegidos por su cuenta de Google.

## Anti-objetivos (sería un fracaso aunque «funcione»)

- Que algo se pierda en silencio: un recordatorio o una nota que desaparece porque el otro dispositivo subió una copia vieja.
- Que algo borrado vuelva a aparecer desde otro dispositivo.
- Que la app quede trabada o vacía si Google falla, no hay red o el permiso venció.
- Que la clave de la IA viaje a Drive.
- Duplicar eventos en Google Calendar porque dos dispositivos crearon el mismo recordatorio allá.

## Restricciones

- Blazor WebAssembly estático, sin servidor. La app se publica en GitHub Pages (fase 7); para usarla en el celular tiene que estar publicada.
- Google Identity Services (GIS) con el cliente de token que ya usa Calendar (`wwwroot/js/acordate-google.js`, `Services/Google/ClienteGoogle.cs`): token de acceso de ~1 h, se renueva en silencio mientras la sesión de Google siga abierta; si no se puede, queda en «Reconectar» (igual que Calendar, nunca abre ventanas sola).
- Permiso de Drive: `https://www.googleapis.com/auth/drive.appdata` (solo la carpeta privada de la app; no ve los demás archivos).
- Sin Client ID creado todavía; mientras la app esté «en prueba» en Google Cloud, Google muestra el aviso de app no verificada. Para uso personal es aceptable.
- Los relojes de dos dispositivos pueden diferir un poco; se acepta «gana el más reciente» por reloj de cada dispositivo.

## Enfoques considerados

1. **Un solo archivo con todo (elegido).** Un JSON como el backup, más la lista de borrados, en `appDataFolder`. Al sincronizar: bajar, juntar con lo local ítem por ítem, subir. Antes de subir se comprueba que nadie lo cambió en el medio (Drive da una versión del archivo); si cambió, se vuelve a bajar y juntar. Simple y con pocas llamadas. En contra: cada cambio sube el archivo entero, y las fotos de las notas pesan.
2. **Un archivo por recordatorio y por nota**, con la lista de cambios de Drive. Rinde bien con miles de ítems, pero es mucho más código, la primera sincronización es lenta y hay más formas de quedar a medias. Descartado por ahora.
3. **Como el 1, pero con las imágenes aparte**, cada una como archivo propio que se sube una sola vez. Es la salida si el archivo crece por las fotos. Queda para después.

## Cómo funciona (lo decidido)

### La cuenta de Google

- Una sola «Cuenta de Google» en Configuración, para Drive y para Calendar. Al entrar se piden el permiso de Drive y, si Calendar está activado, también los de Calendar (los dos que ya existen). Calendar sigue siendo una opción aparte dentro de esa cuenta: se puede sincronizar con Drive sin traer ni mandar nada a Calendar.
- Configuración → (sección de la cuenta; nombre a elección del constructor, por ejemplo «Cuenta y sincronización»):
  - Sin cuenta: botón «Entrar con Google» y un texto corto de qué hace.
  - Con cuenta: el correo o nombre de la cuenta, «Última sincronización: hace 2 min», «Sincronizar ahora», «Salir».
  - Estados como los de Calendar: Sincronizado, Sincronizando…, Sin conexión (reintenta solo), Reconectar (botón), Error (mensaje en castellano).
- «Salir» deja de sincronizar y olvida el token. **Los datos locales quedan** (no se borra nada del dispositivo ni de Drive).

### El archivo en Drive

- Un archivo `acordate.json` en `appDataFolder`.
- Contenido: lo mismo que el backup (`Models/Backup.cs`) más:
  - la lista de borrados: id de cada recordatorio o nota borrada definitivamente y cuándo se borró;
  - cuándo cambió por última vez la configuración que viaja (ver abajo).
- Lleva su propio número de versión de formato, como el backup. Un dispositivo con una Acordate vieja que encuentra una versión más nueva **no sube nada** y muestra «Actualizá Acordate en este dispositivo para seguir sincronizando».

### Qué viaja y qué no

- **Viaja:** recordatorios, notas, etiquetas, plantillas y las preferencias (tema, fondos e imagen de fondo, formato de hora, pestañas, primer día de la semana, avisos por defecto, etc.).
- **No viaja (queda en cada dispositivo):**
  - la conexión con la IA (proveedor, clave, modelo y usos);
  - el estado de la conexión con Google (token, «había sesión»);
  - el estado de los avisos ya dados y los pospuestos (cada dispositivo avisa por su cuenta);
  - la caché de eventos traídos de Google Calendar (cada dispositivo la trae).
- Regla para el constructor: si un campo de `Configuracion` describe a la persona (una preferencia), viaja; si describe a este dispositivo o a una sesión, no. Los campos de Calendar del calendario «Acordate» (`CalendarioAcordateId`, `CalendariosGoogle`) viajan, para que el segundo dispositivo no cree otro calendario «Acordate»; los de estado de sincronización (`SyncTokenAcordate`, `GoogleConectado`) no.

### Cuándo sincroniza

- Al abrir la app (si había cuenta), al volver a la pestaña o ventana, y unos 3 segundos después del último cambio (varios cambios seguidos salen juntos), igual que Calendar.
- Además, cada 5 minutos mientras está abierta.
- «Sincronizar ahora» a mano.
- Nunca dos sincronizaciones a la vez; si llega un pedido durante una, se hace otra al terminar.

### Cómo se junta

- **Recordatorios y notas:** por id. Si existe en un solo lado, se queda (salvo que esté en la lista de borrados del otro lado con fecha posterior a su último cambio). Si existe en los dos, gana el que cambió más recientemente.
- **Marca de cambio:** hoy `ActualizadoEn` no se toca en algunos cambios a propósito (tildar la checklist o cambiar etiquetas no cuentan como cambio para Google). Para Drive hace falta una marca que se actualice con **cualquier** cambio guardado; el constructor agrega un campo nuevo para eso (por ejemplo `ModificadoEn`) y lo actualiza en todos los caminos de guardado de recordatorios y notas. `ActualizadoEn` sigue con su significado actual para Google.
- **Lo que no cuenta como cambio:** lo que escribe la sincronización con Google Calendar sobre un recordatorio (`GoogleEventId`, `GoogleEtag`, `UltimaSync`) **no** actualiza la marca de cambio; si no, un dispositivo con una copia vieja la «rejuvenecería» al sincronizar con Calendar y pisaría lo nuevo del otro. Esos tres campos se juntan aparte: gana el lado con la `UltimaSync` más nueva (y un `GoogleEventId` nunca se reemplaza por vacío). Lo que llega **desde** Google (un cambio de título u hora hecho en Google) sí es un cambio y actualiza la marca. *(Decisión del constructor del diseño.)*
- **Orden:** en cada ronda se sincroniza primero con Drive y después con Calendar, así Calendar trabaja sobre lo ya juntado. *(Decisión del diseño.)*
- **Borrados:** borrar definitivamente un recordatorio o una nota anota su id y la hora en la lista de borrados (local y luego en Drive). Una nota que se borra sola al vaciarla también cuenta. La lista se limpia de borrados de más de 90 días. «Deshacer» un borrado lo saca de la lista.
- **Configuración que viaja:** como un solo bloque, gana la más reciente (por su marca de cambio). Excepción: las **etiquetas** y las **plantillas** se juntan por id como los recordatorios (una etiqueta creada en el celular no debe perderse porque en la compu se cambió el tema). Para eso `Etiqueta` y `Plantilla` también llevan su marca de cambio, y **borrar una etiqueta o una plantilla también se anota en la lista de borrados** (si no, volvería desde el otro dispositivo). *(Decisión del diseño.)*
- **Archivados y finalizados** son recordatorios como cualquier otro: viajan y se juntan igual.

### Quien ya tiene Calendar conectado

- Al actualizar, sigue con Calendar como hasta ahora y **sin** sincronización con Drive hasta que toque «Activar la sincronización con Drive» en la sección de la cuenta (eso pide el permiso de Drive). No aparece «Reconectar» por la actualización. *(Decisión del diseño.)*

### Otra cuenta de Google

- Se guarda (local) qué cuenta sincronizó por última vez. Si en ese dispositivo se entra con **otra** cuenta, antes de tocar nada se pregunta: «Este dispositivo tiene datos de otra cuenta de Google. ¿Querés sumarlos a esta cuenta o empezar solo con lo de esta cuenta?». «Empezar solo con lo de esta cuenta» reemplaza lo local con lo de Drive (después de ofrecer exportar un backup). *(Decisión del diseño.)*

### Primera vez en un dispositivo

- Si Drive no tiene archivo: se sube lo local.
- Si Drive tiene archivo y el dispositivo tiene datos: se juntan con las reglas de arriba (nada se pisa) y se sube el resultado. Antes, un aviso: «Vamos a juntar lo que tenés en este dispositivo con lo de tu Drive».
- Si Drive tiene archivo y el dispositivo está vacío: se baja.

### Google Calendar con varios dispositivos

- **Calendar se activa por dispositivo.** Cada dispositivo decide si trae y manda a Calendar (pide esos permisos solo si se activa ahí). No viaja como preferencia: el celular puede sincronizar con Drive sin pedir permisos de Calendar. *(Decisión del diseño.)*
- El id de cada recordatorio en Google (`GoogleEventId`) viaja con el recordatorio, así el otro dispositivo no lo vuelve a crear.
- Para cubrir el caso en que dos dispositivos lo mandan a Google antes de juntarse, **el id del evento en Google se deriva del id del recordatorio** (Google permite elegir el id del evento; con letras `a-v` y números). Si al crear Google responde que ya existe, se **actualiza** ese evento con el contenido actual y se marca como confirmado (cubre también el caso de un recordatorio que vuelve con «Deshacer» o desde otro dispositivo después de que su evento se borró: el evento cancelado se reactiva). *(Decisión del diseño.)*
- **Borrados que llegan de otro dispositivo:** si un dispositivo con Calendar activado recibe por Drive el borrado de un recordatorio que tenía `GoogleEventId`, anota ese evento en su lista local de eventos a borrar en Google y lo borra en la próxima ronda. La lista `EventosGoogleABorrar` no viaja (es de cada dispositivo). *(Decisión del diseño.)*

### Importar, exportar y borrar todo

- Exportar backup: igual que hoy (incluye todo lo local).
- Importar un backup con cuenta activa: reemplaza lo local como hoy y **reemplaza el archivo de Drive** con lo importado (sin juntar). Los otros dispositivos, al sincronizar, **juntan** su copia con la nueva de Drive: lo que tengan y el backup no, vuelve a sumarse. Así no se pierde nada que estaba sin subir en otro dispositivo. Se avisa antes: «Esto reemplaza tus datos en este dispositivo y en Drive. Lo que tus otros dispositivos tengan de más se va a volver a sumar». *(Decisión del diseño: un «reemplazar también en los otros dispositivos» obligaría a tirar cambios sin subir.)*
- «Borrar todos los datos» con cuenta activa pregunta si borrar **solo este dispositivo** (y salir de la cuenta) o **también Drive** (borra el archivo; los otros dispositivos se quedan con su copia local hasta que vuelvan a sincronizar, y ahí la suben de nuevo). El constructor decide el texto exacto.

### Errores

- Sin red: queda «Sin conexión», reintenta solo; los cambios esperan.
- Token vencido que no se renueva en silencio: «Reconectar».
- Cuota de Drive llena o error de Google: mensaje en castellano y no se borra nada local.
- Archivo de Drive dañado (no se puede leer): no se sube nada encima; se muestra un error con la opción de «Reemplazar con lo de este dispositivo».

## Pruebas

- La lógica de juntar va aparte de Drive y se prueba sin red (casos: solo local, solo remoto, los dos con distinto cambio, borrado contra cambio más nuevo, etiquetas creadas en los dos lados, config más nueva de un lado).
- Un Drive simulado para el ciclo completo (bajar, juntar, subir, versión cambiada en el medio).
- La prueba con una cuenta real de Google queda para cuando exista el Client ID.

## Lo que queda al constructor

- Nombres de clases, del campo nuevo de marca de cambio y del archivo.
- Cómo se ve la sección de la cuenta en Configuración, siguiendo el estilo de las demás.
- Cómo comprobar «nadie lo cambió en el medio» con la API de Drive (versión o etag del archivo).
- Si la sincronización con Drive y la de Calendar comparten un mismo «motor» de horarios o van separadas.
- Cómo se parte en tareas.
