# Tanda D: checklist, rachas, fondo y calendario con teclado

Fecha: 2026-12-12 · Pedido de Matías: «Dale, sigamos con toda la D» (propuesta aprobada con «Sí, escribilo»).

## Por qué

Cuatro mejoras independientes para el uso diario: partir una tarea en pasos, ver la constancia de las rutinas, que la app se sienta propia, y poder usar el calendario sin mouse.

## Objetivos

1. **Checklist en un recordatorio.** Ítems tildables dentro de un recordatorio (no en notas: las notas ya tienen listas tildables).
   - Se arma en el formulario, sección plegable nueva **«Checklist»**: agregar (Enter en el campo), editar el texto, subir/bajar y borrar.
   - Se tilda en la **vista de lectura**, sin entrar a editar.
   - La card muestra el progreso «☑ 1/3» cuando hay ítems.
   - Completar todo no mueve la card: la mueve el usuario.
   - La checklist no viaja a Google. Tildar o editar solo la checklist no cuenta como cambio para Google (igual que los tags).
2. **Rachas en las rutinas.**
   - Racha actual = cantidad de ocurrencias seguidas tildadas, contando hacia atrás solo los días en que la rutina ocurre (`Recurrencia.OcurreEn`). Una de lunes y jueves no se corta un martes.
   - Si hoy le toca y todavía no está tildada, hoy no corta la racha (se cuenta desde la ocurrencia anterior).
   - Mejor racha = la más larga desde que empezó la rutina (`Fecha` o, si no tiene, el día de creación).
   - Se calcula con lo que ya se guarda (`DiasCompletados`): las rutinas existentes arrancan con su racha real.
   - Se muestra «🔥 N» (con texto accesible «Racha: N seguidas») en «Rutina de hoy» del Inicio y en la lista de Rutinas, cuando N ≥ 2.
   - En la vista de lectura de una rutina: «Racha actual: N · Mejor: M» y una grilla de las últimas 4 semanas (lunes primero), cada día como hecho / no hecho / no tocaba / hoy pendiente / futuro.
3. **Fondo personalizado** (Configuración → Diseño, reemplaza el texto «Más adelante vas a poder elegir fondos…»).
   - Paleta de fondos: lisos y degradés suaves. Se elige uno para el modo claro y otro para el modo oscuro (dos filas de muestras). El default es el fondo actual.
   - **Imagen propia:** se elige de la compu, se achica sola a 1920 px como máximo (JPEG) y se guarda en el navegador. Si hay imagen, gana sobre el color en los dos modos. Botón «Quitar imagen».
   - Paneles y cards no cambian: siguen legibles encima.
   - La imagen va en la configuración, así que entra en el backup (unos cientos de KB más). Si después de achicarla pasa de 1,5 MB, no se guarda y se avisa «La imagen es muy pesada».
4. **Calendario con teclado.**
   - Mes: Tab entra a la grilla en un solo día (hoy si está a la vista, si no el primero); las flechas mueven el día marcado (±1, ±7) dentro de la grilla visible; Enter o Espacio sobre el día crea un recordatorio (si la vista permite crear).
   - Chips (mes y semana) y «+N más»: se alcanzan con Tab; Enter o Espacio abren el recordatorio o el evento.
   - Lo que tiene foco muestra un borde claro (`:focus-visible`).

## No objetivos

- Checklist en notas; checklist en Google.
- Notificaciones por racha, metas o premios.
- Fondos distintos por pestaña; cambiar colores de paneles o cards.
- Navegar la vista semana por franjas con flechas (solo chips con Tab).

## Anti-objetivos

- Que tildar un ítem o una rutina pise algo de Google.
- Que una imagen pesada rompa o trabe la app o el backup.
- Que el teclado del calendario robe atajos globales (N, /, 1–5) cuando el foco no está en la grilla.

## Enfoques

- **Checklist:** campo propio en `Recordatorio` (elegido) vs reutilizar el editor de notas (Quill): el editor es pesado para una lista corta y complicaría el resumen «1/3».
- **Rachas:** calcularlas al vuelo desde `DiasCompletados` (elegido) vs guardar un contador: el contador se desincroniza al destildar días viejos.
- **Imagen:** `IBrowserFile.RequestImageFileAsync` de Blazor, que achica en el navegador (elegido) vs JS propio con canvas: lo de Blazor ya hace lo mismo sin código JS.
- **Teclado en la grilla:** un solo día con `tabindex=0` y flechas (elegido, patrón de grilla accesible) vs todos los días con Tab: serían 42 tabs para cruzar el mes.

## Decisiones del builder (mías)

- Reordenar ítems con botones subir/bajar, no arrastrando: funciona con teclado y en el celular.
- La racha se muestra desde 2 para no llenar todo de «🔥 1».
- Los fondos de la paleta tienen claves estables (`azul`, `violeta`, `verde`, `naranja`, `gris`, `noche`, y degradés `azul-violeta`, `verde-azul`, `atardecer`); una clave desconocida (backup viejo o editado) cae al default.
