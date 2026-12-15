# Acordate en el celular

## Para qué

Matías abrió la app en Safari del iPhone: la barra lateral se come un cuarto de la pantalla, Configuración
se rompe (el texto de la sección queda en una tira de una letra), los diálogos quedan chicos y flotando, y
la semana de Inicio no entra. La app tiene que poder usarse de verdad desde el celular, con el pulgar.

- **Objetivo:** la misma app (no otra), que debajo de **700 px** de ancho cambia de forma.
- **No es objetivo:** gestos nuevos (deslizar para borrar, etc.), una app nativa, rediseñar la compu.
- **Anti-objetivo:** que algo de la compu cambie o se rompa. Por encima de 700 px todo queda igual.

## Enfoque

| Opción | Qué implica | |
|---|---|---|
| **A. CSS por ancho + una barra inferior** | Media queries en cada pantalla y un componente de barra inferior que solo se ve en celular | **Elegida** |
| B. Páginas aparte para celular | Duplicar cada página | Doble mantenimiento |
| C. Detectar el dispositivo en C# | Cambiar el markup según el navegador | Frágil, y no cubre ventanas angostas de compu |

Matías ya aprobó la dirección (barra inferior, orden: primero la carga, después esto).

## El diseño (debajo de 700 px)

### Navegación
```
┌─────────────────────────────┐
│ Recordatorios          🔍  │  ← título de la página; Buscar arriba a la derecha
│                             │
│   …contenido a lo ancho…    │
│                             │
├─────────────────────────────┤
│ 🏠    📋    (＋)   📝    ⋯  │  ← barra inferior fija
│Inicio Record.     Notas Más │
└─────────────────────────────┘
```
- La barra lateral desaparece. Abajo: **Inicio · Recordatorios · ＋ · Notas · Más**.
- **＋** abre la carga rápida (lo mismo que «Nuevo» de la barra lateral).
- **Más** abre una hoja desde abajo con: Calendario, Hoy, Etiquetas, Buscar, Configuración (respeta las
  pestañas ocultas de Configuración → Pestañas, salvo Configuración y Buscar, que siempre están).
- Si la página actual está dentro de «Más», el botón Más se ve marcado.
- La barra respeta la zona del gesto de inicio del iPhone (`safe-area-inset-bottom`, `viewport-fit=cover`).
- El contenido deja espacio abajo para que la barra no tape lo último.

### Pantallas
- **Márgenes:** el contenido usa todo el ancho con 12–16 px de margen.
- **Configuración:** primero la lista de categorías a lo ancho; al tocar una, se ve solo esa sección con
  «‹ Configuración» arriba para volver. (En la compu sigue la lista a la izquierda y la sección a la derecha.)
- **Diálogos** (nuevo recordatorio, notas, etc.): ocupan toda la pantalla, con los botones abajo a mano.
- **Inicio:** la vista Semana muestra 3 días con flechas en vez de 7; Mes, una grilla compacta con puntos
  por día en vez de títulos, y al tocar un día se ve su lista debajo.
- **Calendario:** misma grilla compacta con puntos; los controles en dos renglones.
- **Recordatorios:** las columnas del tablero una debajo de la otra.
- **Notas:** una columna.
- **Campos de texto:** letra de 16 px como mínimo, para que Safari no haga zoom al tocar un campo.
- **Pantalla de carga:** en castellano («Cargando Acordate…») y con los colores de la app, en vez del
  «Loading» azul de Blazor. Vale también para la compu.

## Lo que queda a criterio del que lo construye
- Íconos exactos y tamaños de la barra (mínimo 44 px de alto por botón, para el dedo).
- Cómo se cierra la hoja de «Más» (tocar afuera, Escape, o elegir algo).
- Ajustes menores de espacios en cada pantalla mientras se respeten los puntos de arriba.

## Cómo se prueba
- Tests de componentes (bUnit) para la barra inferior: qué ítems muestra, que ＋ abre la carga rápida,
  que «Más» lista lo que corresponde y marca la página actual, y que Configuración en celular muestra la
  lista y vuelve con «‹ Configuración».
- Revisión en el navegador a 375 px (iPhone) y a 1280 px (compu), pantalla por pantalla.
