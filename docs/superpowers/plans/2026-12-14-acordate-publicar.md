# Publicar en GitHub Pages — plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (elegido por Matías en los planes anteriores) to implement this plan task-by-task.

**Goal:** Que cada push a `main` publique la landing en `https://matiasmarrassini.github.io/Acordate/` y la app en `…/Acordate/app/`.

**Architecture:** Un script de armado (`scripts/armar-sitio.sh`) junta la landing y la app publicada en una carpeta, reescribiendo el `base href`; un workflow de GitHub Actions corre tests, publica y sube esa carpeta a Pages. Un `404.html` de la landing reenvía los links directos de la app con `?ruta=`, y la app los abre.

**Tech Stack:** GitHub Actions (acciones oficiales de Pages), bash, .NET 10, Blazor WASM.

**Spec:** `docs/superpowers/specs/2026-12-14-acordate-publicar-design.md`

## Global Constraints

- Base de la app publicada: `/Acordate/app/`. Sitio: `https://matiasmarrassini.github.io/Acordate/`.
- En local nada cambia (`<base href="/">` en el repo, `localhost:5278`).
- Si los tests fallan, no se publica.
- Sin dependencias nuevas en la app.

## Review Focus

1. Un link directo a una página de la app (`…/app/notas?vista=semana`) abre esa página, con su query.
2. `?ruta=` no puede mandar a otro sitio (`//evil.com`, `https://…`, `javascript:`): se ignora y queda en el Inicio.
3. Una actualización publicada llega a quien ya tenía la app instalada (el service worker cachea por carpeta y se renueva).
4. El armado falla en voz alta si no encuentra el `<base href="/" />` que tiene que reemplazar.
5. Una dirección inexistente fuera de `/app/` muestra «No encontramos esa página».

---

### Task 1: Service worker en cualquier carpeta

**Files:** Modify `src/Acordate/wwwroot/service-worker.published.js`.

- [ ] Reemplazar `const base = "/"; const baseUrl = new URL(base, self.origin);` por `const baseUrl = new URL('./', self.location);` (la carpeta donde está el propio service worker).
- [ ] Verificar en la Task 3 con el sitio armado servido en `/Acordate/`: el service worker se registra con alcance `/Acordate/app/` y sin errores en consola.
- [ ] Commit — `fix(pwa): el service worker funciona en cualquier carpeta`.

### Task 2: Links directos por 404

**Files:**
- Create: `landing/404.html`
- Create: `src/Acordate/Services/RutaInicial.cs`
- Modify: `src/Acordate/Layout/MainLayout.razor`
- Test: `tests/Acordate.Tests/Services/RutaInicialTests.cs`

**Interfaces:**
- Produces: `public static class RutaInicial { public static string? Limpiar(string? ruta); }` — devuelve la ruta relativa a abrir dentro de la app, o `null` si no es segura.

- [ ] **Tests que fallan** (`RutaInicialTests`, un `[Theory]`):
  - `"notas"` → `"notas"`; `"calendario?vista=semana&dia=2026-12-18"` → igual; `"/notas"` → `"notas"`;
  - `null`, `""`, `"//evil.com"`, `"https://evil.com"`, `"javascript:alert(1)"`, `"\\\\evil.com"`, `"/\\evil.com"` → `null`.
- [ ] Correr `.superpowers/sdd/t.sh RutaInicial` → no compila.
- [ ] **Implementar `Limpiar`:** recortar una `/` inicial; rechazar si queda vacía, empieza con `/` o `\`, o contiene `:` antes del primer `/`, `?` o `#`.
- [ ] **`MainLayout`:** al iniciar, junto con `empezar`, leer `ruta`; si `Limpiar` devuelve algo, `Nav.NavigateTo(ruta, replace: true)`; si no, solo sacar el parámetro de la dirección.
- [ ] **`landing/404.html`:** mismo estilo que la landing. Script al principio: si la ruta pedida contiene `/app/`, toma lo que sigue a `/app/` más la query y redirige a `<lo anterior>/app/?ruta=<encodeURIComponent(resto)>` con `location.replace`. Si no, muestra «No encontramos esa página» y un botón «Ir al inicio» (`./` relativo a la raíz del sitio: calculado como la parte de la ruta hasta `/Acordate/` en producción o `/` en local).
- [ ] Correr la suite completa → verde.
- [ ] Commit — `feat(publicar): links directos a la app`.

### Task 3: Armado del sitio y workflow

**Files:**
- Create: `scripts/armar-sitio.sh`
- Create: `.github/workflows/publicar.yml`
- Modify: `landing/index.html` (`og:image` = `https://matiasmarrassini.github.io/Acordate/og.png`, `og:url` = `https://matiasmarrassini.github.io/Acordate/`)

- [ ] **`armar-sitio.sh <carpeta wwwroot publicada> <salida> <base>`:** copia `landing/*` a la salida, la app a `<salida>/app/`, reemplaza en `app/index.html` exactamente `<base href="/" />` por `<base href="<base>" />` y termina con error si no lo encontró; crea `.nojekyll`. `set -euo pipefail`.
- [ ] **Verificar en local:** `dotnet publish src/Acordate -c Release -o <tmp>/pub`, `armar-sitio.sh <tmp>/pub/wwwroot <tmp>/sitio/Acordate /Acordate/app/`, servir `<tmp>/sitio` con `python -m http.server` y abrir `/Acordate/`, `/Acordate/app/`, `/Acordate/app/notas` (por el 404 de Python no se prueba; se prueba `/Acordate/app/?ruta=notas`) y `/Acordate/privacidad.html`. Expected: la app carga en `/Acordate/app/`, `?ruta=notas` abre Notas, el service worker se registra con alcance `/Acordate/app/`, sin errores en consola.
- [ ] **`publicar.yml`:** `on: push: branches: [main]` y `workflow_dispatch`; permisos `contents: read`, `pages: write`, `id-token: write`; `concurrency: pages`. Job `armar` en `ubuntu-latest`: checkout, `actions/setup-dotnet` con `10.0.x`, `dotnet test Acordate.slnx -c Release`, `dotnet publish src/Acordate -c Release -o pub`, `bash scripts/armar-sitio.sh pub/wwwroot sitio /Acordate/app/`, `actions/upload-pages-artifact` con `sitio`. Job `publicar` (needs `armar`, environment `github-pages`): `actions/deploy-pages`.
- [ ] Commit — `feat(publicar): armado del sitio y publicación en GitHub Pages`.

### Después del merge (con Matías)

- Activar Pages con fuente «GitHub Actions» (`gh api -X POST repos/MatiasMarrassini/Acordate/pages -f build_type=workflow`), con su ok.
- Push → mirar que el workflow termine y abrir el sitio.
- Pasos en Google Cloud para Matías: origen autorizado, páginas de la pantalla de consentimiento, «En producción».
