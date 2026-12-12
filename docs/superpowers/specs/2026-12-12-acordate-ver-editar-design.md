# Recordatorio: ver, editar y borrar; Desde/Hasta; hora con máscara — diseño

Fecha: 2026-12-12. Ideas de Matías al usar la app (captura del diálogo de «Fiesta Lula»).

## Por qué

- Un recordatorio no se puede borrar salvo desde el Archivo (hay que finalizarlo y esperar). Falta un «Borrar» directo.
- Al abrir algo ya creado, casi siempre es para **leerlo** (descripción, cuándo, historial). Editar es lo puntual; hoy se abre directo el formulario.
- «Todo el día» parece un interruptor pero solo borra la hora. Lo esperado (como Google Calendar): apagarlo habilita **Desde** y **Hasta**.
- El campo de hora no acepta «2359» (error en inglés «Not a valid time span»); hay que escribir los «:» o usar el reloj.

## Objetivos

1. **Vista de lectura** al abrir un recordatorio existente, con «Editar», «Borrar» y «Cerrar». Uno nuevo se sigue abriendo en edición.
2. **Borrar** con confirmación desde la vista de lectura.
3. **Todo el día** como switch; apagado muestra **Desde** (obligatoria) y **Hasta** (opcional).
4. **Hora con máscara**: los «:» se ponen solos y el error está en castellano.

## No-objetivos

- Eventos de varios días (del 17 al 20). Desde y Hasta son del mismo día.
- Cambiar cómo se ven las notas (siguen abriendo en edición).
- Cambiar la carga rápida para entender rangos («de 18 a 20»): queda anotado para después.

## Enfoques considerados

- **Vista de lectura como diálogo propio que abre el de edición (elegido):** el diálogo de edición queda igual; la vista es chica y se testea sola. «Editar» cierra la vista y abre el diálogo actual; al guardar, vuelve a abrir la vista con lo guardado.
- Un solo diálogo con modo lectura/edición: menos navegación, pero mezcla dos pantallas en un componente ya grande.
- Campos en solo lectura dentro del diálogo actual: no cumple «ver de un vistazo»; seguirían las secciones plegables.

Para la hora: **campo de texto propio con máscara + el reloj de MudBlazor como botón** (elegido) frente a configurar la máscara del `MudTimePicker` (no tiene una para «HH:mm» que complete sola, y su error sale en inglés).

## Diseño

### 1. Vista de lectura (`VerRecordatorio`)

```
Fiesta Lula                                   ● Alta
En Villa Martelli

Miércoles 17 dic · 18:00 – 20:00 · No se repite
1 día antes · Importante
[facultad]

Historial de avances
  (sin avances)          [escribir…] [Agregar]

[Borrar]                         [Cerrar] [Editar]
```

- Título, importancia (punto de color y nombre), descripción completa (respeta saltos de línea; vacía = no se muestra).
- Una o dos líneas de resumen con los textos que ya existen (`ResumenCuando`, `TextoRepeticion`, aviso, tipo) y los chips de tags.
- Historial abierto, del más nuevo al más viejo, con el campo para agregar un avance (igual que en el diálogo de edición).
- Rutinas: se muestra «Todos los días · 07:30» y los días de la semana como en el resumen actual. Sin «hoy hecha» (eso sigue en la lista).
- «Editar» abre `DialogoRecordatorio` con ese id. Si se guarda, la vista se vuelve a abrir con lo guardado; si se cancela, también vuelve a la vista.
- «Borrar» pide: título «Borrar recordatorio», texto «¿Borrar «Fiesta Lula»? No se puede deshacer.» (+ «También se borra de Google Calendar.» si tiene evento), botones «Borrar» / «Cancelar». Usa `BorrarDefinitivoAsync` (ya anota el evento de Google para borrarlo).
- Si el recordatorio ya no existe al abrir, se cierra sola.
- `AbrirRecordatorio.EditarAsync` pasa a abrir la vista (todos los que hoy abren un recordatorio existente usan ese método: tablero, calendario, inicio, rutinas, etiquetas, búsqueda, avisos).

### 2. Desde / Hasta

- Campo nuevo `Recordatorio.HoraFin : TimeOnly?`. Solo tiene sentido con `Hora`; si `Hora` es null, `HoraFin` se guarda null.
- En «Cuándo»: fecha (como hoy) y un switch «Todo el día». Encendido = sin hora. Apagado = «Desde» y «Hasta». Al apagarlo, «Desde» arranca vacía y con foco.
- Validación al guardar: Hasta menor o igual a Desde → error «Tiene que ser después de Desde» y la sección se abre.
- Rutinas: siguen pidiendo hora (Desde); Hasta opcional. El switch no aparece en rutinas (siempre tienen hora).
- Textos: `TextoFecha` y `ResumenCuando` muestran «18:00 – 20:00» cuando hay fin. Lo usan la card, el resumen de «Cuándo», la vista y el calendario (chip «18:00–20:00 Título» en la vista semana).
- Avisos: se calculan con Desde, sin cambios.
- Google: si hay `HoraFin`, el evento termina a esa hora; si no, dura 30 minutos como hasta ahora. Al traer un cambio de Google, si el fin no es «inicio + 30 min» se guarda como `HoraFin`; si es exactamente 30 min, queda null.
- Backup: el campo viaja solo; los backups viejos no lo tienen y queda null.

### 3. Hora con máscara (`CampoHora`)

- Campo de texto con placeholder «hh:mm» y el ícono del reloj (abre el selector de MudBlazor).
- Mientras escribís solo se aceptan dígitos y «:»; al salir del campo (o Enter) se normaliza:
  - «2359» → 23:59, «930» → 09:30, «9» → 09:00, «18» → 18:00, «7:5» → 07:05, «18:30» → 18:30.
  - Vacío → sin hora.
  - Imposible («2575», «24», «abc») → queda lo escrito, borde rojo y «Hora no válida». No cambia el valor guardado.
- Se usa para Desde y Hasta.

## Lo que queda a criterio del implementador

- Estilos de la vista (siguiendo `--ac-*`), orden exacto de las líneas de resumen.
- Cómo se reabre la vista después de editar (loop en `AbrirRecordatorio`).
