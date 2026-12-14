# Un solo inicio de sesión con Google — diseño corto

Fecha: 2026-12-14. Primer paso del orden decidido en `docs/mejoras.md` (inicio único → landing y bienvenida → publicar → sugerencias y bugs → extensión).

## Para qué

Hoy Drive y Calendar se conectan por separado, cada uno con su ventana de Google y en secciones distintas de Configuración. Matías quiere entrar **una sola vez** y elegir en un mismo lugar qué se usa, pensando en que Acordate sea una app «de verdad» que algún día use más gente. Una preferencia tiene que valer para toda la cuenta, no para cada dispositivo: es lo que espera cualquiera que use una app con cuenta.

**Objetivos**
- Un solo «Entrar con Google» que pide Drive y Calendar en la misma pantalla de Google.
- Todo lo de Google en **Configuración → Cuenta y sincronización**.
- La preferencia de Calendar viaja con la cuenta.

**No objetivos**
- La landing, la bienvenida y el nombre que viene de Google: van en el paso 2.
- Cambiar cómo se sincroniza Drive o Calendar por dentro: el diseño de Drive (`2026-12-13-acordate-drive-design.md`) y el de Google Calendar siguen valiendo.

**Lo que lo haría un fracaso**
- Tener que volver a entrar cada vez que se prende o se apaga algo.
- Que un dispositivo prenda Calendar sin permiso y quede en un error que no se entiende.
- Que Matías, que ya tiene Drive y Calendar conectados, tenga que volver a entrar o pierda algo al actualizar.

## Enfoques considerados

1. **Drive sin interruptor, Calendar con interruptor que viaja (elegido por Matías).** Entrar con Google es sincronizar los datos con Drive; Calendar es opcional. Para dejar Drive, «Salir».
2. **Dos interruptores que viajan.** Descartado: la preferencia viaja *por Drive*, así que un dispositivo con Drive apagado nunca se entera de que lo volvieron a prender. Arreglarlo obliga a que los dispositivos «apagados» sigan consultando Drive.
3. **Interruptor de Calendar por dispositivo (como hoy).** Descartado por Matías: confunde a quien no piensa en dispositivos.

## Cómo funciona

### Sesión
- Una sola sesión de Google por dispositivo, con un solo token. «Entrar con Google» lo pide con los tres permisos juntos:
  - `drive.appdata`
  - `calendar.readonly`
  - `calendar.app.created`
- Google deja destildar permisos en su pantalla. La sesión recuerda en este dispositivo **qué permisos se dieron**. Al renovar el token en silencio pide solo esos, porque pedir uno no dado en silencio falla.
- **Estar dentro = Drive sincronizando**, que es el `Activa` del estado de sincronización de hoy. Si se destildó Drive, no se entra: se avisa «Acordate necesita permiso para guardar en tu Drive» y se queda afuera, como si se hubiera cancelado.
- **«Salir»** revoca el token (todo el permiso), deja de sincronizar Drive y apaga Calendar en este dispositivo. No borra nada ni cambia la preferencia de Calendar de la cuenta.

### Calendar
- **Preferencia que viaja:** el campo nuevo `UsarCalendarGoogle` va en la parte de la configuración que viaja a Drive.
- **Funciona en un dispositivo** cuando la sesión está activa, `UsarCalendarGoogle` está prendida y el dispositivo tiene los permisos de Calendar. `GoogleConectado` sigue existiendo y queda solo en el dispositivo, con un significado nuevo: «Calendar está andando acá».
- **Prender el interruptor:**
  - Si faltan los permisos de Calendar, se piden en ese momento (solo esos, con la ventana de Google).
  - Si se cancela, el interruptor vuelve a apagado.
  - Si se dan, se guarda la preferencia y Calendar arranca, como el «Conectar» de hoy.
- **Apagar el interruptor:**
  - Guarda la preferencia, frena Calendar y borra los eventos de Google guardados en el dispositivo.
  - No revoca nada, porque la sesión sigue para Drive.
  - Conserva el id del calendario «Acordate»: al volver a prender, se usa el mismo calendario.
- **Cambio desde otro dispositivo:** cuando la preferencia llega por Drive, el dispositivo arranca o frena Calendar solo.
  - Si llega prendida y acá faltan los permisos, Calendar queda en «Falta permiso», con el botón «Dar permiso».

### Pantalla: Cuenta y sincronización
```
Cuenta y sincronización
  Sin entrar:  texto de para qué sirve + [Entrar con Google]

  Dentro:      Entraste como mail@…                     [Salir]
               Sincronizado · 22:41      [Sincronizar ahora]

               [●] Sincronizar con Google Calendar
                   (prendido) tus recordatorios van al calendario «Acordate»;
                   elegí qué calendarios ver · última sincronización · pendientes
                   (falta permiso) «Falta permiso para Calendar» [Dar permiso]
```
- **Lo que viene de Integraciones:** todo el bloque de Calendar (elegir calendarios, pendientes, «Sincronizar», errores) pasa debajo del interruptor. La sección **Integraciones desaparece**, porque ya no le queda nada.
- **Lo que no cambia:** los avisos de entrar («juntar datos», «otra cuenta») quedan igual que hoy.

### Quien ya está conectado
- **Al abrir la versión nueva:** si `GoogleConectado` estaba prendido y la sesión de Drive está activa, se prende `UsarCalendarGoogle` y se dan por concedidos los tres permisos. Matías no tiene que hacer nada.
- **Calendar sin Drive** (solo pasaba antes de Drive): Calendar queda apagado y la sección muestra «Entrar con Google», que vuelve a pedir todo.

### Errores y casos raros
- **Sin red al entrar:** se muestra igual que hoy, con el error de Drive.
- **Token vencido y sin poder renovarlo en silencio:** Drive pasa a «Reconectar», como hoy. «Volver a entrar» pide los permisos que ya se habían dado.
- **«Borrar todos los datos»:** igual que hoy. Este dispositivo sale de la sesión y la olvida.

## Lo que queda para quien construye
- Los nombres internos de la sesión y de cómo los clientes de Drive y Calendar le piden el token.
- Cómo se avisa a Calendar que la preferencia llegó por Drive (por ejemplo, el evento de cambio de la configuración).
- Los textos exactos de ayuda, siguiendo los que ya hay en las secciones.
