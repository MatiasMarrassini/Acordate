# Acordate — Constancia de rutinas — Diseño

> Estado: **borrador**, pendiente de aprobación de Matías (2026-12-16).
> Convención: **(Matías)** lo decidió él; **(propuesta)** lo propuso Claude y Matías lo puede ajustar. Lo que no está marcado es consecuencia directa de esas decisiones.

## 1. Qué es y por qué

Una pestaña nueva, **«Constancia»**, que muestra cuánto venís cumpliendo cada rutina: el año en puntitos, al estilo del gráfico de contribuciones de GitHub, y números de constancia. Se suma un cuadro **«Rachas»** en el Inicio. **(Matías)**

- **Para qué:** motivar a seguir con hábitos como «Ir al gimnasio», «Hacer flexiones en casa» o «Leer 30 min». **(Matías)**
- **Por qué ahora:** idea de Matías del 2026-12-16. Los datos ya existen: `Recordatorio.DiasCompletados` guarda cada día tildado y nunca se recorta.

En la misma tanda, Configuración → Cuenta muestra **cuánto pesa el archivo de guardado en Drive**. **(Matías)**

## 2. Objetivos, no-objetivos y anti-objetivos

**Objetivos**
1. Pestaña «Constancia» con una tarjeta por rutina activa y el detalle de cada una al tocarla.
2. Cuadro «Rachas» en el Inicio, con las rutinas que lo pidan desde su tarjeta.
3. Que la historia quede fija: cambiar la repetición de una rutina vale de hoy en adelante y no reescribe el pasado. **(Matías)**
4. El peso del archivo de Drive en Configuración → Cuenta.

**No-objetivos**
- Rutinas archivadas o borradas en Constancia **(propuesta: mantenerlo simple; se suman si se extrañan)**.
- Metas, recompensas, logros o notificaciones de racha.
- Recordatorios que no son rutinas.
- Editar días pasados desde Constancia. Se siguen tildando como hoy, desde la lista de rutinas.

**Anti-objetivos** (cosas que la harían fracasar aunque funcione)
- **Que sea pesada o lenta sin sentido.** **(Matías)** Nada de guardar datos derivados que se pueden calcular, ni de abrir otra tabla o sincronización.
- Que se vea recargada: tiene que seguir el estilo sobrio de la app.
- Que cambiar la repetición haga aparecer «fallas» que no fueron.

## 3. Cómo se ve

### 3.1 Pestaña «Constancia»

- Va en la barra lateral, después de «Hoy» **(propuesta)**, con un ícono de Material (por ejemplo `Insights` o `LocalFireDepartment`).
- En el celular aparece dentro de «Más», y se puede ocultar u ordenar desde Configuración → Pestañas como las demás.
- Arriba hay botoncitos: **«Últimos 12 meses»** (elegido de entrada) y uno por cada año calendario anterior que tenga datos, por ejemplo «2026 · 2025». **(Matías: los últimos 12 meses; los años anteriores son propuesta)**
- **Una tarjeta por rutina activa (forma A, Matías)**:

```
Gimnasio          🔥 12   Mejor: 30   82 %
▪▪▫▪▪▪▫▪▪▪▪▫▪▪▪▪▪▫▪▪ …
```

- **Contenido de cada tarjeta:**
  - el título;
  - la racha actual con el fueguito;
  - la mejor racha;
  - el porcentaje cumplido en el período elegido;
  - la grilla del período.
- **La grilla en la compu:** como la de GitHub, una columna por semana y siete filas (lunes a domingo, o según el primer día de la semana configurado). Los nombres de los meses van arriba.
- **La grilla en el celular** (por debajo de 700 px): 12 mini-meses en cuadrícula, porque 53 columnas no entran. **(propuesta)**
- **Colores de cada día:**
  - **hecho**: el color de acento, verde;
  - **no hecho**: gris marcado;
  - **no tocaba**: casi invisible;
  - **antes de que existiera la rutina o en el futuro**: vacío.
- **Al pasar el mouse o enfocar un día:** dice la fecha y el estado, por ejemplo «lunes 14 de diciembre · hecha». El texto sirve también como nombre accesible.
- **Sin rutinas:** un texto que invita a crear la primera, con un botón que lleva a Recordatorios.

### 3.2 Detalle de una rutina

Al tocar una tarjeta se abre un diálogo (a pantalla completa en el celular, como los demás) con:

- la grilla del período, más grande;
- la **racha actual** y la **mejor racha** (de toda la historia);
- el **porcentaje cumplido** del período;
- las **veces hecha** (en el período y en total);
- el **mejor mes**: el mes con más porcentaje cumplido, con al menos 4 días que tocaban, y ante empate el más reciente;
- el **promedio por semana**: veces hecha dividido por semanas del período;
- el **porcentaje por día de la semana**: siete barritas, por ejemplo «los lunes, 60 %»;
- **desde cuándo** existe la rutina.

Los números se calculan al abrirlo, desde `DiasCompletados` y la historia de reglas. No se guarda nada nuevo. **(propuesta)**

### 3.3 Cuadro «Rachas» en el Inicio

```
Rachas
🔥 12  Gimnasio       ▪▪▫▪▪▪▪
🔥 4   Leer 30 min    ▪▫▪▪▫▪▪
```

- Muestra las rutinas que tengan tildado **«Mostrar racha en el Inicio»**: una opción nueva en el diálogo de la rutina, apagada de entrada. **(Matías)**
- **Cada fila:** la racha actual, el título y los últimos 7 días con los mismos colores de la grilla.
  - Tocar la fila abre el detalle de 3.2.
  - Tocar «Rachas» lleva a la pestaña Constancia.
- **Si ninguna rutina lo tiene tildado,** el cuadro no aparece.
- **Lugar:** junto a «Rutina de hoy», después de «Lo importante». **(propuesta)**

### 3.4 Peso del guardado en Drive

- En Configuración → Cuenta, debajo de «Última sincronización»: **«Tu archivo en Drive pesa 48 KB.»** **(Matías)**
- Es el tamaño en bytes (UTF-8) del JSON que se subió o bajó en la última sincronización, con formato legible: bytes, KB con un decimal si hace falta, o MB.
- Antes de la primera sincronización de la sesión, la línea no aparece.
- No se pide nada extra a Google: la app ya tiene ese texto en la mano al sincronizar.

## 4. La historia de las reglas (enfoque 1, Matías)

### 4.1 El problema

Hoy los días «no hechos» no se guardan: se deducen de la repetición actual (`Recurrencia.OcurreEn`). Si una rutina pasa de «lunes a viernes» a «todos los días», el pasado se recalcula y los fines de semana viejos aparecen como fallados.

### 4.2 Enfoques considerados

1. **Guardar las reglas viejas dentro de la rutina (elegido).** Una lista corta de tramos, cada uno con su regla y hasta qué día valió. Pesa unos 100 bytes por cambio, viaja con la rutina a Drive y al backup, y las rachas que ya existen pasan a usarla solas.
2. **Guardar los días que tocaban.** Es más simple de leer, pero son cientos de fechas por cambio y hay que decidir hasta dónde ir para atrás.
3. **Una tabla aparte con el historial.** Necesita su propia sincronización y hay que juntarla con la rutina al calcular: más código y más lugares donde se puede desincronizar.

Matías eligió la 1: «no quiero que sea súper pesado y lento sin sentido».

### 4.3 Cómo funciona

- **Campo nuevo en `Recordatorio`:** `List<TramoRepeticion> ReglasAnteriores`, vacío de entrada.
  - Cada tramo tiene la `Repeticion` que valía, la `Fecha` ancla que tenía la rutina (de ella sale el día de la semana o del mes cuando la regla no los fija) y `Hasta`, el último día en que valió.
- **Al guardar una rutina** cuya `Repeticion` o `Fecha` cambió respecto de lo guardado, se agrega un tramo con lo viejo y `Hasta = ayer`.
  - Si ya hay un tramo que termina ayer o después (dos cambios el mismo día), no se agrega otro: el primer cambio del día ya fijó el pasado.
  - Si la regla vieja era «sin repetición», no se agrega tramo.
- **`Recurrencia.OcurreEn(r, dia)`** busca el primer tramo con `dia <= Hasta`. Si lo encuentra, evalúa con esa regla y esa ancla; si no, usa la regla actual, como hoy.
  - **Fechas de inicio (decisión de Claude, después de la revisión):**
    - **Hoy y en adelante** manda la regla actual con su `Fecha`, igual que ahora. Si alguien corre el inicio al mes que viene, la rutina desaparece de «Rutina de hoy», de los avisos y del calendario hasta entonces. Esto importa porque `AgendaInicio`, `AgendaHoy` y `CalculadorAvisos` también usan `OcurreEn`.
    - **En el pasado,** cada día se evalúa con el tramo que lo cubre, con su ancla. Los días anteriores a la ancla de su tramo no tocaban. Poner un inicio más viejo que el original no agrega días hacia atrás.
    - Pasar de «sin fecha» a una fecha, o al revés, cuenta como cambio de inicio. Para estas cuentas, la ancla de una rutina sin `Fecha` es `CreadoEn`.
  - **Inicio efectivo:** un helper compartido, `Recurrencia.InicioHistorico(r)`, devuelve la ancla más vieja entre los tramos y la actual.
    - `Rachas.Calcular`, `Resumen`, `UltimasSemanas` y Constancia recorren desde ahí. Hoy cada una usa su propio `Inicio(r)` y hay que cambiarlas.
    - Con esto, correr el inicio hacia adelante no corta rachas ni porcentajes que ya existían.
- Las rachas, el resumen, la grillita de 4 semanas, el panel del Inicio y Constancia ganan la historia fija porque todos pasan por `OcurreEn` y por el inicio efectivo.
- **Rutinas existentes:** sin tramos, se comportan exactamente como hoy.
- **Drive:** el campo es parte de la rutina, y el combinador por ítem no cambia.
  - **Sube `ArchivoSync.VersionActual` de 1 a 2 (decisión de Claude, después de la revisión).** Una app vieja, por ejemplo la PWA de un celular que todavía no se actualizó, descartaría los campos nuevos al leer el archivo y lo volvería a subir sin ellos. Se perdería la historia de reglas sin que nadie se entere.
  - Con la versión 2, la app vieja muestra «Actualizá Acordate en este dispositivo para seguir sincronizando» (el estado `VersionNueva`, que ya existe) hasta que se recarga.
  - Las apps nuevas leen la versión 1 sin problema.
- **Backup:** un backup viejo, sin el campo, se importa con la lista vacía. La versión del backup no sube: si una app vieja importa un backup nuevo, solo pierde la historia en ese dispositivo, y ese dispositivo igual queda frenado por la versión de Drive.
- **Google Calendar:** las rutinas que se mandan a Google siguen mandando solo la regla actual. Los tramos son solo locales.
- **Campos nuevos:** los tramos y «Mostrar racha en el Inicio» quedan fuera de la detección de cambios que van a Google (`SoloCambioLoLocal`), igual que los otros campos locales. Los tramos solo se agregan al guardar rutinas (`Tipo == Rutina`).

## 5. Restricciones

- Blazor WebAssembly .NET 10, MudBlazor 9, el estilo y los componentes de la app. Los textos van en castellano rioplatense.
- **Rendimiento:**
  - Calcular un año de una rutina es recorrer 365 días: barato.
  - Con 20 rutinas son unos 7.300 elementos en pantalla. **(propuesta)** La grilla se dibuja con un solo SVG por tarjeta, no con un componente por día.
  - Las estadísticas se calculan una vez al renderizar la tarjeta, no por día.
- **Accesibilidad:**
  - La grilla tiene un nombre que la resume, por ejemplo «Gimnasio: hecha 230 de 280 veces en los últimos 12 meses».
  - Los días tienen título con fecha y estado.
  - Las tarjetas y las filas del cuadro se pueden abrir con el teclado.
- **El breakpoint del celular** es el de la tanda anterior: `Pantalla.AnchoCelular = 700`, `IPantalla.EsCelular`.
- **Tests:** TDD con xUnit y bUnit, como el resto. La lógica nueva va en servicios puros:
  - los tramos en `Recurrencia`;
  - las estadísticas en `Rachas` o un `Constancia` nuevo.

## 6. Lo que queda para el builder

- El nombre exacto de las clases y archivos.
- El ícono de la pestaña.
- Los colores exactos de la grilla en claro y en oscuro, dentro de las variables `--ac-*`.
- El tamaño de los puntitos.
- Cómo se ve el porcentaje por día de la semana.
- La redacción final de los textos vacíos y de ayuda.
