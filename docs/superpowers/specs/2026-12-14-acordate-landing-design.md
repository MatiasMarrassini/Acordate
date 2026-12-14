# Landing, bienvenida y páginas legales — diseño

Paso 2 del orden acordado en `docs/mejoras.md`: que Acordate se presente como una app de verdad.

## Por qué

Matías quiere publicar Acordate, aunque sea como portfolio, y que se vea profesional. Además, para sacar la app del «modo de prueba» de Google (sin el aviso «Google no verificó esta app»), la pantalla de consentimiento exige tres direcciones públicas: página principal, política de privacidad y condiciones del servicio. La landing y las páginas legales cumplen las dos cosas.

## Objetivos

- Una **landing pública** que le hable primero a quien usaría la app: qué resuelve, y dos formas de empezar.
- Una **bienvenida dentro de la app**, la primera vez que se abre en un dispositivo: entrar con Google (recomendado) o seguir como invitado diciendo el nombre.
- **Política de privacidad** y **condiciones del servicio** en castellano, con el mismo estilo que la landing.

## No objetivos

- Publicar en GitHub Pages y pedir la verificación a Google: es el paso 3. Este paso deja todo listo para eso.
- Botones de sugerencias y de errores: paso 4.
- Traducciones, cookies, analíticas o seguimiento de cualquier tipo.

## Anti-objetivos

- Que la landing tarde en aparecer: no carga Blazor ni nada pesado.
- Que alguien que ya usa Acordate vea la bienvenida: con datos o con cuenta, no aparece nunca.
- Que las páginas legales prometan algo que la app no hace (por ejemplo, decir que no se guarda nada y tener Drive).

## Enfoques considerados

1. **Landing estática aparte, con la app en `/app/` (elegido).** HTML y CSS livianos en la raíz del sitio; la app Blazor en una subcarpeta. Carga al instante, los buscadores y las vistas previas de links la leen, y es como lo hacen las apps reales. Costo: el estilo vive en dos lugares.
2. **Landing dentro de la app Blazor.** Un solo proyecto, pero quien llega por un link espera la carga de Blazor y los buscadores ven una página vacía. Descartado.
3. **Las dos cosas (elegido, combinado con el 1).** La landing estática para quien llega por un link, más una bienvenida chica dentro de la app para quien la abre directo o instalada.

## La landing

La versión de prueba que aprobó Matías está en `docs/superpowers/specs/landing-prueba/index.html`: es el punto de partida, no hay que rediseñarla. Lo que fija:

- **Arriba:** la marca (campana + «Acordate»), enlaces a «Funciones» y «Privacidad», y el botón «Abrir la app».
- **Título:** «Todo lo que tenés que recordar, en un solo lugar», con la segunda parte en degradé azul-violeta.
- **Bajada:** «Recordatorios, notas y calendario. Gratis, sin publicidad, y tus datos quedan en tu propio Google Drive.»
- **Botones:** «Empezar con Google» con el diseño oficial de Google (fondo blanco, borde gris, G a color) y «Probar como invitado». Debajo: «Funciona en el navegador, en la compu y en el celular.»
- **A la derecha, una vista de ejemplo de la app** hecha en HTML, no una imagen:
  - saludo según la hora real de quien mira (Buen día / Buenas tardes / Buenas noches, con los mismos cortes que `Saludo.cs`);
  - **el nombre cambia cada pocos segundos** con una transición suave, de una lista mezclada de nombres de hombre y de mujer;
  - la semana actual con el día de hoy marcado y algunos chips de ejemplo, y tres recordatorios en «Lo importante».
- **Funciones:** cuatro tarjetas (Calendario, Recordatorios, Notas, Sincronizado) con los íconos de la app, no emojis.
- **Pie:** «Hecho por Matías Marrassini», enlace al código en GitHub, Privacidad y Condiciones.
- **Fondo:** manchas de color difuminadas (azul, violeta, celeste) más una cuadrícula muy tenue que se desvanece hacia los bordes.
- Se adapta al celular (una columna) y respeta `prefers-reduced-motion` (sin animar el nombre).
- Título y descripción de la página, imagen para vistas previas de links (Open Graph) y el ícono de la app.

## Hacia dónde llevan los botones

- «Abrir la app» → la app.
- «Probar como invitado» → la app, con la bienvenida en el paso del nombre.
- Cómo viaja la elección (mi decisión): en la dirección, `app/?empezar=google` o `app/?empezar=invitado`. La app la lee al arrancar y la borra de la dirección.
- «Empezar con Google» → la app, con la bienvenida mostrando «Entrar con Google». **Hace falta un clic más ahí:** el navegador bloquea la ventana de Google si no la abre un clic dentro de la misma página.
- Si quien entra ya usa Acordate en ese dispositivo, los tres llevan a la app normal, sin bienvenida.

## La bienvenida dentro de la app

Una pantalla centrada (no un diálogo encima del Inicio), con la marca, «Bienvenido a Acordate» y «Elegí cómo querés empezar».

- **«Entrar con Google»** (botón oficial, destacado), con la ayuda «Recomendado: tus datos en todos tus dispositivos». Usa el mismo inicio único de `CuentaGoogle`. Los casos de «hay datos para juntar» u «otra cuenta» no pueden darse acá, porque la bienvenida solo aparece sin datos.
  - Si se cancela o falla, se queda en la bienvenida con el mensaje que corresponda.
  - Si `NombreUsuario` está vacío, se completa con el primer nombre de la cuenta de Google. Drive lo informa junto con el correo: hoy se pide `about?fields=user(emailAddress)` y alcanza con sumar `displayName`, con el mismo permiso `drive.appdata` (mi decisión). Si después llegan datos de Drive con un nombre, gana el de Drive.
- **Invitado:** campo «¿Cómo te llamás?» y botón «Seguir como invitado». El nombre es opcional: vacío, el saludo queda sin nombre, como hoy. Ayuda: «Se guarda solo en este navegador. Podés entrar con Google después.»
- Al terminar cualquiera de los dos, va al Inicio.

**Después de «Borrar todos los datos»** la bienvenida vuelve a aparecer (mi decisión): el dispositivo queda como nuevo, así que la marca también se borra.

**Cuándo aparece:** solo si en este dispositivo no hay sesión de Google, no hay recordatorios ni notas, el nombre está vacío y la bienvenida no se completó antes. Que se completó se anota en este dispositivo (no viaja con la cuenta).

## Páginas legales

Dos páginas estáticas con el estilo de la landing: `privacidad` y `condiciones`. En castellano rioplatense, claras, sin lenguaje de abogado.

**Privacidad** dice, como mínimo:
- Acordate no tiene servidor propio ni base de datos: todo se guarda en el navegador de cada dispositivo.
- Si entrás con Google:
  - Drive: solo la carpeta privada de la app (`drive.appdata`), con un archivo de Acordate. No ve tus otros archivos.
  - Calendar: lee los calendarios que elijas para mostrarlos y escribe solo en el calendario «Acordate» que crea.
  - El uso de esos datos cumple la Política de datos de usuario de los servicios de API de Google, incluidos los requisitos de uso limitado.
- IA (opcional): el texto que pedís mejorar va directo desde tu navegador al proveedor que elegiste, con tu clave. La clave se queda en tu dispositivo.
- Sin analíticas, sin publicidad, sin cookies de seguimiento.
- Cómo borrar todo: «Borrar todos los datos» en Configuración, y quitar el acceso desde la cuenta de Google.
- Contacto: `marrassinimatias+acordate-contacto@gmail.com` (decisión de Matías; más adelante `+acordate-bugs` y `+acordate-sugerencias` para el paso 4). Fecha de la última actualización: la de publicación.
- Proveedores de IA por nombre: Google (Gemini), OpenAI y Anthropic (Claude).

**Condiciones** dice, como mínimo: es gratis y se ofrece tal cual, sin garantías; no reemplaza un sistema crítico (no confiar solo en Acordate para algo médico o legal); cada uno es responsable de su cuenta de Google y de su clave de IA; pueden cambiar con aviso en la página; contacto (el mismo correo).

## Restricciones

- **La app todavía no está publicada en ningún lado:** no hay usuarios ni instalaciones que migrar. Moverla a `/app/` es un corte limpio. El service worker y el manifiesto de la PWA quedan con alcance `/app/`, para que nunca respondan en lugar de la landing.
- **En local** (mi decisión): la landing se sirve aparte y sus enlaces a la app apuntan a `app/`; si la página se abre desde `localhost`, apuntan a `http://localhost:5278/` para poder probar el recorrido completo.

- Todo estático, sin dependencias nuevas ni fuentes externas (la landing usa la misma tipografía del sistema que la app).
- En GitHub Pages la dirección es `matiasmarrassini.github.io/Acordate/`: la landing tiene que funcionar ahí, con la app en `…/Acordate/app/`. Usar rutas relativas.
- El desarrollo local de la app sigue igual (`localhost:5278`). La landing tiene que poder verse en local también.
- Los textos de la app y de la landing van en castellano rioplatense, como el resto.

## Lo que queda al constructor

- Dónde viven los archivos de la landing en el repo y cómo se sirven en local.
- Cómo arma el paso 3 el sitio final (landing en la raíz y app en `/app/`).
- La lista exacta de nombres, los chips de ejemplo, los íconos SVG.
- La imagen para vistas previas de links.
- Cómo se marca en la app que la bienvenida ya se completó.
