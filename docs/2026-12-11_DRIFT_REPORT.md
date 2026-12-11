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
