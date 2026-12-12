# Acordate — Tanda A: uso diario (diseño)

> Fecha: 2026-12-11. Parte de [`docs/mejoras.md`](../../mejoras.md). Complementa [`docs/diseno.md`](../../diseno.md), que sigue siendo la referencia general.
> Matías pidió seguir con la propuesta de Claude sin más preguntas («Sigamos»), así que todo lo que no está marcado **(Matías)** es decisión de Claude y se puede corregir al revisar.

## Para qué

Que el uso diario de Acordate sea más rápido **(Matías: «uso diario»)**: cargar algo escribiéndolo como se dice, posponer un aviso en vez de solo descartarlo, manejar la app con el teclado y encontrar cualquier cosa desde un solo lugar. La pestaña está siempre abierta en Edge, así que el teclado es el camino natural.

## Objetivos, no-objetivos y anti-objetivos

**Objetivos**
1. **Carga rápida:** «mañana 9 pagar la tarjeta» crea un recordatorio con fecha, hora, tipo e importancia, **sin IA**.
2. **Posponer:** desde el panel de avisos, 10 minutos, 1 hora o mañana.
3. **Atajos de teclado:** crear, buscar, cambiar de pestaña y ver la ayuda.
4. **Búsqueda global:** recordatorios activos, notas y archivo en un solo buscador.

**No-objetivos (esta tanda)**
- IA (tanda C).
- Botones en la notificación de Windows (requiere pasar las notificaciones al Service Worker). El click en la notificación sigue abriendo la app, donde el panel ofrece posponer.
- Entender cualquier frase: lo que el intérprete no reconoce queda en el título, sin adivinar.

**Anti-objetivos**
- Que la carga rápida invente datos: ante la duda, el texto queda en el título y la vista previa muestra lo que se entendió antes de crear.
- Que un atajo se dispare mientras se escribe.
- Que posponer cambie la fecha del recordatorio: solo vuelve a avisar.
- Recargar la interfaz: dos entradas nuevas en la barra lateral (Buscar y Nuevo) y nada más a la vista.

## Enfoques

| Enfoque | A favor | En contra |
|---|---|---|
| **Intérprete propio en C#, con reglas explícitas** ✅ | Sin dependencias, funciona sin conexión, se prueba con tests de tabla, se puede extender | Hay que escribir las reglas del castellano rioplatense |
| Librería de fechas en lenguaje natural (p. ej. Chrono en JS) | Cubre muchas frases | Está pensada para inglés; el castellano es parcial; agrega JS que no se testea con xUnit |
| Delegar en la IA | Entiende frases libres | Requiere clave y conexión; es la tanda C, como mejora opcional del intérprete |

Para la búsqueda se evaluó un índice (Lunr o similar): para cientos de elementos alcanza con filtrar en memoria, así que no se usa.
Para los atajos, un listener de teclado en JS que llama a .NET (igual que `TemaJs`); hacerlo con `@onkeydown` de Blazor obligaría a tener el foco en un elemento.

## Diseño

### 1. Carga rápida

- **Dónde:** un ítem **«Nuevo»** en la barra lateral y el atajo `N` abren el diálogo **Carga rápida**: un solo campo de texto y, debajo, una vista previa de lo que se entendió (tipo, fecha, hora, repetición, importancia). `Enter` crea; **«Más opciones»** abre el diálogo completo de siempre con todo precargado; `Esc` cierra.
- **«+ Agregar» del tablero** usa el mismo intérprete: «viernes 18 llamar al banco» crea la card en esa columna con fecha y hora.
- **Qué entiende** (sin distinguir mayúsculas ni tildes):
  - **Días:** `hoy`, `mañana`, `pasado mañana`; `lunes` … `domingo` (con `el`, `este` o `próximo` delante; siempre el próximo a partir de mañana); `en 3 días`, `en 2 semanas`; `el 15` (este mes si no pasó, si no el que viene); `15/1`, `15/01/2027`; `15 de enero` (este año si no pasó, si no el que viene).
  - **Horas:** `a las 9`, `a la 1`, `9:30`, `9.30`, `9hs`, `9 hs`, `21h`; un número solo (1 a 23) justo después de un día (`mañana 9`); `mediodía` = 12:00; `de la tarde` / `de la noche` suman 12 a las horas menores a 12. `a la mañana` / `de la mañana` no son una fecha.
  - **Repetición:** `todos los días`, `cada día`, `diariamente` → diaria; `todos los lunes`, `cada lunes`, `los lunes y jueves`, `todos los lunes, miércoles y viernes` → semanal con esos días; `todos los meses`, `cada mes` (con `el 5` opcional) → mensual.
  - **Importancia:** `urgente` → Urgente; `importante` → Alta.
- **Hora sin día** («ir al banco a las 15hs»): es para hoy, o para mañana si esa hora ya pasó. Si no, quedaría un General sin fecha que nunca avisa (decidido en la revisión final).
- **Montos y porcentajes no son horas ni fechas:** «12.000», «$1.200,50», «el 10%» quedan en el título. Se entienden «9 y media», «9 y cuarto», «9 y 30» y «9 menos cuarto».
- **Tipo resultante:** con repetición → Rutina; si no, con fecha o con importancia Alta/Urgente → Importante; si no → General. Los valores por defecto de cada tipo (diseño §8.1) se respetan y lo entendido los pisa.
- **Título:** el texto sin las partes entendidas, con espacios normalizados y la primera letra en mayúscula. Si queda vacío, no se crea nada y la vista previa lo dice.
- Un número que no está en esas posiciones queda en el título: «pagar 2 facturas» no tiene hora.

### 2. Posponer avisos

- Cada aviso del panel suma un botón **«Posponer»** con tres opciones: **10 minutos**, **1 hora**, **Mañana** (a la hora de aviso de los recordatorios de todo el día, 9:00 por defecto).
- Posponer saca el aviso del panel y lo vuelve a avisar en ese momento, con notificación del sistema y en el panel. **No cambia la fecha del recordatorio.**
- Los pospuestos se guardan con el estado de los avisos (sobreviven a recargar). Un pospuesto que vence con la app cerrada entra en el resumen «Te perdiste esto».
- Si al vencer el recordatorio ya no existe, está finalizado o archivado, el pospuesto se descarta sin avisar.
- Cada pospuesto vuelve a avisar con una clave propia, así no choca con la regla de «un aviso por ocurrencia».
- También se pueden posponer los avisos de eventos de Google.

### 3. Atajos de teclado

| Tecla | Acción |
|---|---|
| `N` | Carga rápida |
| `/` | Búsqueda global |
| `1` `2` `3` `4` | Inicio, Calendario, Recordatorios, Notas |
| `?` | Ayuda con la lista de atajos |
| `Esc` | Cierra el diálogo abierto (ya existe) |

- No se disparan si hay un campo de texto con foco, si hay un diálogo abierto, ni con Ctrl, Alt o Win apretados.
- La barra lateral muestra la tecla en el tooltip de cada ítem («Buscar (/)»).

### 4. Búsqueda global

- Un ítem **«Buscar»** en la barra lateral y el atajo `/` abren el diálogo **Buscar**: un campo con foco y los resultados mientras se escribe.
- **Grupos:** Recordatorios (tablero y rutinas, no archivados), Notas, Archivo. Hasta 5 por grupo, con «y N más» si hay más.
- **Dónde busca:** en recordatorios, título, descripción e historial; en notas, título y cuerpo. Sin distinguir mayúsculas ni tildes, igual que el buscador de Notas.
- **Teclado:** `↑` `↓` para moverse, `Enter` abre, `Esc` cierra. El primer resultado queda marcado.
- **Abrir:** un recordatorio abre su detalle; una nota abre su editor; un archivado lleva a Recordatorios → Archivo con la búsqueda ya escrita (el Archivo no tiene detalle propio).
- Sin texto, el diálogo muestra la ayuda «Escribí para buscar en recordatorios, notas y archivo».

## Restricciones

- Las del diseño general: sin backend, Edge en Windows, todo en el navegador.
- Las del proyecto: .NET 10, Blazor WASM, MudBlazor 9, `TimeProvider` en todo lo que use la hora, tests con xUnit y bUnit primero.
- El intérprete y la búsqueda son lógica pura en C#, sin JS.

## Lo que queda a criterio del implementador

- Nombres internos, estructura de los tests de tabla y el estilo exacto de la vista previa (chips como las cards).
- Cómo se resaltan los resultados de búsqueda y el ítem marcado, respetando el look de la maqueta.
