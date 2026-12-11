# Diferencias entre el diseño y el código — 2026-12-11

Compara [`diseno.md`](diseno.md) con el código de `main` (7008cdf), después de las fases 1 a 6b.
Los planes de `docs/superpowers/plans/` no entran: son el registro de cada fase, no documentos vivos.

Por cada diferencia se propone qué cambiar: **doc** (el código está bien, actualizar el diseño), **código** (el diseño está bien, falta implementarlo) o **decidir** (las dos opciones son razonables).

Resumen: el diseño se cumple en lo esencial. Hay 6 lugares donde el código decidió algo que el diseño dejaba abierto o dijo distinto, 3 cosas del diseño que no están hechas y 2 secciones viejas.

## 1. El código decidió distinto o más preciso — actualizar el diseño

**Resuelto el 2026-12-11:** `diseno.md` ya refleja 1.1 a 1.6, 4.1 y 4.2. Quedan abiertas las secciones 2 y 3.

| # | Sección | El diseño dice | El código hace | Propuesta |
|---|---|---|---|---|
| 1.1 | §11.2 Conflictos | Gana el más reciente (`ActualizadoEn` contra `updated` de Google). | Solo compara horas si el recordatorio también tiene cambios sin mandar. Si no, gana siempre Google (así un reloj desfasado no pierde cambios). `ConciliadorGoogle.cs`. | **doc** |
| 1.2 | §11.2 Permisos | `calendar.readonly`, `calendar.app.created` y `calendar.calendarlist.readonly`. | Solo los dos primeros: `calendar.readonly` ya alcanza para listar calendarios. `ClienteGoogle.Permisos`. | **doc** |
| 1.3 | §11.2 Avisos de Google | Desactivados «a confirmar en la implementación». | Confirmado: cada evento va con `reminders.useDefault = false` y sin avisos propios. | **doc** (sacar «a confirmar») |
| 1.4 | §11.2 Qué se manda | No dice cuánto dura un evento con hora. | Duran 30 minutos (`MapeoRecordatorio.DuracionConHora`). | **doc** |
| 1.5 | §9 Arrastrar | Arrastrar un recordatorio a otro día le cambia la fecha. | Solo los que no se repiten: mover uno con repetición cambiaría toda la serie. `GrillaMes.Arrastrable`. | **doc** |
| 1.6 | §5 Capas | Carpeta `Sync` con `ISyncProvider`; `Storage` con `IRepository`/`IStore`. | No hay `ISyncProvider`: Google vive en `Services/Google` detrás de `IClienteGoogle`. El almacenamiento es `IRepositorio<T>`, `IAlmacenConfiguracion` e `IAlmacenEstadoAvisos`. | **doc**, o **decidir** si se quiere el `ISyncProvider` para la sincronización futura vía Drive (§11.3) |

## 2. El diseño lo pide y no está hecho

| # | Sección | Falta | Propuesta |
|---|---|---|---|
| 2.1 | §13 General | La opción **formato de hora** (24 h por defecto). El campo `Configuracion.Formato24h` existe, pero no aparece en Configuración y nada lo usa: todo se muestra en 24 h. | **decidir**: implementarlo o sacarlo del diseño (24 h fijo). |
| 2.2 | §13 Pestañas | **Mostrar, ocultar y reordenar pestañas.** La sección solo tiene la vista por defecto del Inicio y un texto «va a estar disponible en una próxima versión». | **decidir**: implementarlo o pasarlo a «después de la v1». |
| 2.3 | §8.3 Tablero | Al mover una card a «En curso», poder cambiarle la fecha en ese momento. Hoy se mueve y la fecha se cambia aparte, desde el detalle. | **decidir**: es una (propuesta); con el detalle alcanza. |

## 3. Contradicción dentro del código

| # | Dónde | Qué pasa | Propuesta |
|---|---|---|---|
| 3.1 | §11.2 «Qué se manda» y el diálogo | El diseño y la ayuda del diálogo dicen «solo los que tienen fecha», pero una rutina sin fecha se manda igual, empezando el día en que se creó (`MapeoRecordatorio.Inicio`). | **decidir**: o el texto dice «las rutinas se mandan siempre», o las rutinas sin fecha no se mandan. Ya figura como problema menor de la fase 6b. |

## 4. Secciones desactualizadas

| # | Sección | Qué está viejo | Propuesta |
|---|---|---|---|
| 4.1 | Encabezado | «Última actualización: 2026-12-09». | **doc**: actualizar la fecha al corregir lo de arriba. |
| 4.2 | §14 Fases | No marca qué fases están hechas. La 6 quedó partida en 6a (leer) y 6b (escribir). Ya hay manifest, íconos y Service Worker (de la plantilla) y un `README.md`: la fase 7 está empezada, no hecha. | **doc**: marcar 1–6 como hechas y aclarar qué falta de la 7 (deploy a GitHub Pages y capturas). |

## 5. Comprobado y sin diferencias

- §7 Inicio: saludo, «2 semanas / Mes», «Lo importante» (filtro, orden de Urgente a Baja y después fecha, hasta 6, «Ver todos») y «Rutina de hoy» ordenada por hora.
- §8.1 y §8.2: valores por defecto de cada tipo (incluido «Enviar a Google» activado solo en Importantes), 4 niveles de importancia y las 5 opciones de aviso anticipado.
- §8.3: tres columnas, reordenar dentro de cada una, la vista «Tablero | Rutinas | Archivo», 7 días hasta archivar.
- §8.4: el click en la notificación enfoca la pestaña, «Te perdiste esto», la hora por defecto 9:00 para los de todo el día.
- §9: vistas Mes y Semana (con franjas), anterior / hoy / siguiente, «Mostrar rutinas», eventos de Google sin arrastre.
- §10 Notas: fijar, color, búsqueda, viñetas con `-`, guardado automático.
- §11.2: calendario propio «Acordate», `EventoExterno` (con dos campos más: ubicación y enlace), «Avisar también eventos de Google» a 10 min, «Crear recordatorio a partir de este evento», series con RRULE, la tabla del ciclo de vida, `syncToken`, sincronizar al abrir, cada 5 min y tras guardar.
- §12: colores del modo oscuro (`#161a1d`, `#22272b`, `#b6c2cf`).
- §13: Diseño, Notificaciones (permiso, «Probar notificación», guía de Edge), Integraciones y Datos.

## Cómo se hizo

Lectura manual del diseño y búsquedas en `src/Acordate`, sin correr la app. No es la revisión de EGM con revisores independientes: el plugin todavía no estaba cargado en esta sesión.

---

# Informe EGM (`/egm:egm-drift-report docs/`) — 2026-12-11

Segunda pasada, con el skill de EGM, sobre `main` en 76d1dc0 (con `diseno.md` ya actualizado). Solo lista diferencias, cada una con la línea del diseño y la evidencia en el código.

Alcance: `docs/diseno.md` y `docs/maqueta-inicio.html`. No entran este mismo informe ni los 7 planes de `docs/superpowers/plans/`: son el registro de cómo se ejecutó cada fase, y sus desvíos quedaron decididos durante la ejecución. Si querés compararlos también, corré el informe sobre `docs/superpowers/plans/`.

## diseno.md

**Resuelto el 2026-12-11:** `diseno.md` ya refleja los 7 puntos con «Design correction». Quedan abiertos los 3 «Code change» (formato de hora, sincronización tras guardar durante otra, click en la notificación de Google) y la decisión sobre «Borrar todo». La ayuda del diálogo sobre rutinas sin fecha ya está corregida.

*   **[Medium] Intentional deviation**: las rutinas sin fecha se mandan a Google, empezando el día en que se crearon. El diseño y la ayuda del diálogo dicen que solo se mandan los que tienen fecha.
    *   Design: `docs/diseno.md:189` — «Qué se manda: los recordatorios con fecha y `EnviarAGoogle = true`».
    *   Code: `src/Acordate/Services/Google/MapeoRecordatorio.cs:48` (`r.Fecha ?? DateOnly.FromDateTime(r.CreadoEn)`); la ayuda contradice al código en `src/Acordate/Components/Recordatorios/DialogoRecordatorio.razor:123` («Solo se mandan los que tienen fecha»).
    *   Record: `docs/superpowers/plans/2026-12-09-acordate-fase6b-google-escritura.md:93` (el día de inicio de una rutina es `r.Fecha ?? fecha de CreadoEn`).
    *   Priority: el usuario lee en el diálogo que una rutina sin fecha no va a Google, y aparece igual en su calendario.
    *   Proposed action: Design correction (y alinear la ayuda del diálogo con la misma regla).

*   **[Medium] Missing implementation**: no existe la opción de formato de hora. Todo se muestra en 24 h.
    *   Design: `docs/diseno.md:250` — General: «formato de hora (24 h por defecto)».
    *   Code: el campo existe en `src/Acordate/Models/Configuracion.cs:15` (`Formato24h`), pero buscar `Formato24h` en `src/Acordate` solo lo encuentra ahí: ni `SeccionGeneral.razor` lo muestra ni ningún formato de hora lo lee.
    *   Priority: el diseño y el modelo prometen una opción que la pantalla no ofrece, y el campo guardado no hace nada.
    *   Proposed action: Code change

*   **[Low] Intentional deviation**: mostrar, ocultar y reordenar pestañas se pospuso.
    *   Design: `docs/diseno.md:251` — Pestañas: «Mostrar/ocultar y reordenar pestañas».
    *   Code: `src/Acordate/Components/Configuracion/SeccionPestanas.razor:17` solo muestra un aviso.
    *   Record: ese mismo texto de la app: «va a estar disponible en una próxima versión».
    *   Priority: la app ya avisa que falta; solo engaña a quien lea el diseño como v1.
    *   Proposed action: Design correction (pasarlo a «después de la v1»).

*   **[Low] Missing implementation**: al mover una card a «En curso» no se ofrece cambiarle la fecha.
    *   Design: `docs/diseno.md:147` — «Al mover una card a "En curso", se puede cambiarle la fecha».
    *   Code: `src/Acordate/Components/Recordatorios/Tablero.razor:90` llama a `MoverAsync(id, columna, indice)` (`src/Acordate/Services/RecordatoriosService.cs:117`), que solo cambia columna y orden; no hay ningún diálogo de fecha al soltar.
    *   Priority: es una (propuesta) y la fecha se puede cambiar desde el detalle de la card.
    *   Proposed action: Design correction

*   **[Low] Unexplained deviation**: un cambio guardado mientras corre una sincronización no dispara otra; espera al chequeo de 5 minutos.
    *   Design: `docs/diseno.md:216` — «Frecuencia: … después de guardar un cambio».
    *   Code: `src/Acordate/Services/Google/GoogleCalendarService.cs:146` sale si `_sincronizando` es verdadero, sin anotar que llegó un pedido.
    *   Priority: el cambio llega igual, con hasta 5 minutos de demora.
    *   Proposed action: Code change

*   **[Low] Unexplained deviation**: al tocar la notificación de un evento de Google se abre el tablero de Recordatorios, no el evento.
    *   Design: `docs/diseno.md:154` (el click en la notificación abre lo avisado) y `docs/diseno.md:199` (avisos de eventos de Google).
    *   Code: `src/Acordate/Services/NotificacionesService.cs:74` manda `null` como id cuando el aviso es de Google, y `src/Acordate/wwwroot/js/acordate-notif.js:17` navega entonces a `recordatorios`.
    *   Priority: el click lleva a una pantalla donde ese evento no aparece.
    *   Proposed action: Code change (abrir el Calendario en ese día o el detalle del evento).

*   **[Low] Unexplained deviation**: los estados de la conexión con Google no están en el diseño: «Reconectar» (el token no se pudo renovar en silencio), «Error» (sin red o Google respondió mal), el aviso arriba del Inicio y del Calendario, y la reconexión silenciosa al abrir.
    *   Design: `docs/diseno.md:52` dice solo que la renovación «puede requerir un clic del usuario»; §11.2 (`docs/diseno.md:186-217`) no describe estados ni avisos.
    *   Code: `src/Acordate/Services/Google/GoogleCalendarService.cs:8` y `:51`; `<AvisoGoogle />` en `src/Acordate/Pages/Inicio.razor:29` y `src/Acordate/Pages/Calendario.razor:33`.
    *   Priority: quien lea el diseño no sabe que existen esos estados ni ese aviso.
    *   Proposed action: Design correction

*   **[Low] Unexplained deviation**: Integraciones muestra cuántos cambios faltan mandar a Google.
    *   Design: `docs/diseno.md:254` — Integraciones: conectar/desconectar, calendarios, «Sincronizar ahora», última sincronización.
    *   Code: `src/Acordate/Components/Configuracion/SeccionIntegraciones.razor:48` («N cambios sin mandar todavía»).
    *   Priority: es un agregado útil; solo falta en el diseño.
    *   Proposed action: Design correction

*   **[Low] Unexplained deviation**: importar un backup olvida los datos de sincronización con Google (ids de eventos, calendario y token), y la próxima sincronización vuelve a enlazar todo.
    *   Design: `docs/diseno.md:255` — Datos: «Exportar/importar JSON (backup completo)».
    *   Code: `src/Acordate/Services/BackupService.cs:59`.
    *   Priority: «backup completo» hace pensar que se restaura todo tal cual, y lo de Google se rearma.
    *   Proposed action: Design correction

*   **[Low] Unexplained deviation**: «Borrar todo» no desconecta Google ni borra los eventos del calendario «Acordate».
    *   Design: `docs/diseno.md:255` — «borrar todo (con confirmación)»; el diseño no dice qué pasa con Google.
    *   Code: `src/Acordate/Components/Configuracion/SeccionDatos.razor:120-122` vacía recordatorios, notas y configuración, y no llama a Google.
    *   Priority: después de borrar todo, los eventos viejos siguen en el calendario «Acordate» de Google.
    *   Proposed action: Accept deviation (decidir y anotar en §13 qué hace «Borrar todo» con Google).

*   **[Low] Unexplained deviation**: `EventoExterno` tiene dos campos que el diseño no lista: ubicación y enlace.
    *   Design: `docs/diseno.md:197` — campos: id de Google, calendario, título, inicio/fin, todo el día, color, `updated`.
    *   Code: `src/Acordate/Models/EventoExterno.cs:18-19` (`Ubicacion`, `Enlace`), que muestra `DetalleEventoGoogle.razor`.
    *   Priority: solo agrega información; nada se rompe.
    *   Proposed action: Design correction

## maqueta-inicio.html

No drift detected.
