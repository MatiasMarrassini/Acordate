# Tanda E — la lista de mejoras (1 a 25)

**Fecha:** 2026-12-12 · **Pedido:** Matías eligió de la lista de `docs/mejoras.md` todas menos la 26 (celular con los mismos datos).

## Intención

Que Acordate se sienta terminado en el uso diario: sin errores molestos, coherente en modo oscuro, con la carga rápida y la IA entendiendo más, y con las funciones que faltaban para usarlo todos los días (varias etiquetas, pestañas a gusto, posponer desde Windows, eventos de varios días, deshacer, vista Hoy, plantillas, notas más ricas, exportar).

**Anti-objetivos:** nada que haga perder datos sin confirmar; nada que mande información a terceros sin que se toque un botón; no cambiar la versión del backup (los campos nuevos son opcionales y un backup viejo se sigue importando).

## Cómo se divide

Cuatro partes, cada una con su plan, su rama y su revisión final, en este orden:

| Parte | Puntos |
|---|---|
| **E1 — Arreglos** | 1–8, 11–15 |
| **E2 — Etiquetas, hora y pestañas** | 9, 10, 16, 17 |
| **E3 — Avisos y calendario** | 18–22 |
| **E4 — Contenido** | 23–25 |

## Decisiones por punto

### E1 — Arreglos
1. **Cambiar el tipo de un recordatorio nuevo** conserva lo escrito: título, descripción, importancia, checklist, etiquetas, fecha, Desde/Hasta. Solo cambian los valores propios del tipo (repetición de la rutina, avisos por defecto).
2. **Rutina sin hora desde la carga rápida:** toma 09:00 y la vista previa lo muestra («Todos los días · 09:00»), así siempre se puede volver a guardar.
3. **Duplicados:** «Crear» de la carga rápida no hace nada mientras está creando (doble Enter = un recordatorio). Los atajos ignoran la tecla mantenida (`repeat`) y no actúan con un menú desplegable abierto.
4. **Notificación de un evento de Google:** abre el Calendario en la fecha del evento (`/calendario?fecha=AAAA-MM-DD`), que muestra ese mes.
5. **Guardar durante una sincronización:** queda anotado y, al terminar la que corre, se sincroniza de nuevo a los 3 s.
6. **«Borrar todos los datos»:** también borra los avisos pospuestos y desconecta Google y la IA en este navegador. El calendario «Acordate» en Google no se toca; la confirmación lo dice.
7. **Botones elegidos** de «2 semanas / Mes» y «Mes / Semana»: mismo estilo que «Tablero / Rutinas / Archivo» (borde azul, sin fondo blanco), en los dos modos.
8. **Resúmenes del diálogo:** «Todos los meses, el 15» (día de la fecha si no se eligió otro); «· Google» solo si de verdad se manda; una rutina sin hora dice «Sin hora».
11. **Accesibilidad:** cada casilla de la checklist se anuncia con su texto («Hecho: Comprar la torta»); cada día de la grilla de racha tiene su fecha y estado como texto; los colores (fondo, nota, etiqueta) se recorren con flechas dentro de su grupo; las secciones plegables dicen qué controlan.
12. **Intérprete:** «el lunes a la mañana dentista» → lunes 09:00 «Dentista»; «a la tarde» 16:00, «a la noche» 20:00; «a las 12 de la noche» → 00:00; «8 pm», «8pm», «8 p. m.» → 20:00; «a las 2 primas» no es hora (una hora necesita «a las N» seguido de fin, «hs», «:mm», «de la mañana/tarde/noche», o un número suelto ≤ 23 que no va seguido de un sustantivo); «29 de febrero» inexistente → sin fecha (queda en el título); el título no pierde palabras que coinciden con meses o días dentro de nombres («La Plata»: solo se saca «la» cuando acompaña a una fecha) y no queda con «:» o «-» sueltos al principio o al final.
13. **Rangos:** «de 18 a 20», «18 a 20hs», «de 9:30 a 11» → Desde y Hasta (`CargaRapida.HoraFin`).
14. **«Entender con IA»:** si el intérprete propio encontró una repetición, se conserva (sigue siendo Rutina) y la IA aporta título y hora. Se le pide a la IA que no incluya `#palabras` y se sacan del título si vienen.
15. **Lectura de respuestas de la IA:** prueba cada `{`/`[` hasta encontrar JSON válido; acepta comas finales; horas con segundos; pasos sin líneas de ``` ni introducciones que terminan en «:», sin `**`, y «3.5 kg» queda entero (solo se saca «N.» o «N)» seguido de espacio); fechas sin repetir y como mucho 10.

### E2 — Etiquetas, hora y pestañas
9. **Varias etiquetas a la vista:** después de agregar una, el campo sigue abierto para sumar otra (Escape lo cierra); con alguna puesta, el botón dice «+ Otra».
10. **Formato de hora** en Configuración → General: «24 h» o «12 h». Cambia cómo se *muestran* las horas en toda la app (cards, calendario, vista de lectura, avisos, notificaciones, vistas previas). Los campos para escribir la hora siguen en 24 h con la máscara.
16. **Filtro por varias etiquetas** en Recordatorios, Notas y la pestaña Etiquetas: se tildan varias y se elige «cualquiera» (por defecto) o «todas». Crear con el filtro puesto le pone todas las elegidas.
17. **Pestañas configurables** en Configuración → Pestañas: mostrar u ocultar y subir/bajar. Inicio y Configuración no se pueden ocultar. Los atajos `1`…`N` siguen el orden visible.

### E3 — Avisos y calendario
18. **Posponer desde la notificación de Windows:** las notificaciones de recordatorios se muestran por el service worker con dos botones, «10 min» y «1 hora». Tocar uno abre o enfoca Acordate con el pedido, y la app lo pospone como desde el panel.
19. **Eventos de varios días:** con «Todo el día», aparece «Hasta el» (fecha). Solo para recordatorios que no se repiten. Se ven en cada día del rango (calendario e Inicio), avisan el primer día y a Google van como un evento de todo el día de varios días.
20. **Deshacer:** al borrar o archivar aparece abajo «Borrado · Deshacer» (6 s). Deshacer lo devuelve tal cual estaba; si estaba en Google, se vuelve a mandar.
21. **Pestaña «Hoy»:** una columna angosta con lo atrasado, lo de hoy por hora, lo de todo el día, las rutinas de hoy (tildables) y los eventos de Google de hoy. Va después de Etiquetas (tecla `6`) y se puede ocultar (punto 17).
22. **Resumen de rutinas:** en Rutinas, cada una muestra «Esta semana 4/5 · Último mes 80 %»; en su vista de lectura, además, el mes.

### E4 — Contenido
23. **Plantillas:** en la vista de lectura, «Guardar como plantilla» (título, descripción, importancia, tipo, repetición, avisos, checklist sin tildar, etiquetas; sin fechas). En «Más opciones» de la carga rápida y en «+ Nuevo recordatorio», «Desde plantilla…». Se renombran y borran en Configuración → Plantillas. Van en el backup.
24. **Notas e imágenes:** imágenes pegadas o con un botón, achicadas a 1280 px como JPEG (si quedan de más de 400 KB, no se agregan y se avisa); color de texto con una paleta de 6. La **descripción de los recordatorios** usa el mismo editor con formato (sin imágenes); se guarda el formato y el texto plano, y a Google, la búsqueda y las tarjetas va el texto plano.
25. **Exportar e imprimir:** Configuración → Datos → «Exportar calendario (.ics)» con los recordatorios con fecha (las rutinas y repeticiones como `RRULE`; sin los eventos traídos de Google). En el Calendario, «Imprimir» imprime la vista actual (mes o semana) en blanco y negro legible.

## Lo que queda al implementador
Estilos exactos de los botones, textos de ayuda menores, nombres internos. Cada parte termina con la suite en verde, una revisión independiente y una prueba en el navegador.
