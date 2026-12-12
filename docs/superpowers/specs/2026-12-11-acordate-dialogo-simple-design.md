# Diálogo de recordatorio más simple — diseño corto

> Fecha: 2026-12-11. Idea de Matías (anotada en [`docs/mejoras.md`](../../mejoras.md)). Complementa el diseño general, §8.

## Por qué

El diálogo de recordatorio muestra todo de golpe: tipo, importancia, fecha, hora, repetición, aviso, Google e historial. Para lo de todos los días alcanza con **título, descripción e importancia**; el resto molesta más de lo que ayuda. Con la carga rápida, lo común ya se resuelve escribiendo, y el diálogo completo queda para retocar.

## Qué cambia

- **Siempre a la vista:** Título, Descripción e Importancia, en ese orden.
- **Secciones plegables, cerradas al abrir el diálogo** (nuevo o edición), en este orden:
  1. **Cuándo:** fecha y hora. Resumen: «Mañana · 09:00», «Sin fecha».
  2. **Repetición:** sin repetir / diaria / semanal (con días) / mensual. Resumen: «No se repite», «Todos los días», «Los lunes, jueves», «Todos los meses, el 5».
  3. **Avisos:** Avisarme + cuándo, y «Enviar a Google Calendar» si Google está conectado. Resumen: «En el momento», «1 hora antes», «Sin aviso» (más «· Google» si se manda).
  4. **Tipo:** Rutina / General / Importante. Resumen: el tipo.
  5. **Historial de avances** (solo al editar). Resumen: «3 avances», «Sin avances».
- **Cada encabezado** es un botón con el título de la sección, su resumen a la derecha y una flecha; `aria-expanded` dice si está abierta. Se abren y cierran de a una o varias a la vez (no es un acordeón: abrir una no cierra otra).
- **Errores:** si al guardar falla algo de una sección cerrada (una rutina sin hora, una repetición semanal sin días), esa sección se abre sola y muestra el error.

## Enfoques

- **Secciones propias** (elegido): un componente chico `SeccionPlegable` con encabezado-botón y el contenido siempre renderizado, oculto con CSS cuando está cerrada. Se ve igual que el resto de la app, el estado del formulario no se pierde al plegar y los tests existentes del diálogo siguen encontrando los campos.
- **`MudExpansionPanels` de MudBlazor:** viene hecho, pero trae su propio estilo (sombras, bordes) que hay que pelear para que combine, y por defecto no renderiza el contenido cerrado, lo que rompe los tests y complica los pickers.
- **Dos niveles («Básico / Más opciones»):** más simple, pero vuelve a mostrar todo junto al abrir «Más opciones», que es justo lo que molesta.

## Fuera de alcance

- Deducir el tipo de lo que se carga (por ejemplo, Rutina si hay repetición): queda como está, el tipo se elige.
- Recordar qué secciones dejó abiertas el usuario.
- El editor de notas y la carga rápida no cambian.

## Lo que decide quien construye

Íconos, el texto exacto de los resúmenes que no están arriba, y el estilo del encabezado (siguiendo `.etiqueta`/`.opcion` y las variables `--ac-*`).
