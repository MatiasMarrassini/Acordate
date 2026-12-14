# Publicar en GitHub Pages — diseño corto

Paso 3 del orden de `docs/mejoras.md`.

## Por qué

Que Acordate esté online para usarla desde el celular y mostrarla como portfolio.

## Decisión de Matías

Publicar **sin verificar** la app en Google por ahora: se pasa a «producción» sin verificación (cualquiera puede entrar viendo el aviso «Google no verificó esta app», hasta 100 usuarios). Verificar queda para después (requiere un repo `MatiasMarrassini.github.io` o un dominio propio) y no obliga a rehacer nada.

## Enfoques

1. **GitHub Actions que arma y publica con cada push a `main` (elegido).** Corre los tests, publica la app en Release, la pone en `/app/` y la landing en la raíz. Nada armado queda en el repo.
2. Rama `gh-pages` con los archivos armados, subida a mano: descartado, se desactualiza y ensucia el historial.
3. Carpeta `docs/` en `main` con el sitio armado: descartado, mezcla archivos generados con el código.

## Cómo queda

- **Direcciones:** landing en `https://matiasmarrassini.github.io/Acordate/`, privacidad y condiciones al lado, app en `…/Acordate/app/`.
- **Workflow** `.github/workflows/publicar.yml`, al hacer push a `main` (y a mano): .NET 10, `dotnet test`, `dotnet publish -c Release`, armado del sitio, publicación con las acciones oficiales de Pages. Si los tests fallan, no se publica.
- **La app en `/app/`:** al armar, el `<base href="/">` pasa a `/Acordate/app/`. El service worker publicado deja de suponer la raíz: calcula su base desde su propia ubicación, así funciona en cualquier carpeta. El manifiesto ya usa rutas relativas. En local nada cambia.
- **Links directos a páginas de la app** (por ejemplo `…/app/notas`): GitHub Pages no conoce esas rutas. Un `404.html` en la raíz del sitio lleva a la app y le pasa la ruta pedida, y la app la abre. Cualquier otra dirección inexistente muestra una página «No encontramos esa página» con el estilo de la landing y un enlace al inicio.
- **Landing:** `og:image` y `og:url` con la dirección completa.
- `.nojekyll` en la raíz, para que GitHub no ignore la carpeta `_framework`.

## Lo que hace Matías (con instrucciones paso a paso)

- Autorizar que active GitHub Pages en el repo con la fuente «GitHub Actions» (lo hago con `gh` si me da el ok).
- En Google Cloud: sumar `https://matiasmarrassini.github.io` a los orígenes de JavaScript autorizados; cargar página principal, privacidad y condiciones en la pantalla de consentimiento; pasar la app a «En producción».

## Fuera de esto

Verificación de Google, dominio propio, botones de sugerencias y errores (paso 4), la extensión de Edge.

## Queda al constructor

Versiones de las acciones de GitHub, cómo se reescribe el `base href` en el armado, el formato exacto de la ruta que pasa el `404.html`.
