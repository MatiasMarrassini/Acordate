# Landing, bienvenida y páginas legales — plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Una landing pública estática, las páginas de privacidad y condiciones, y una bienvenida dentro de la app la primera vez que se abre en un dispositivo.

**Architecture:** La landing y las páginas legales son HTML/CSS/JS estáticos en una carpeta `landing/` en la raíz del repo, fuera del proyecto Blazor; se sirven en local con un servidor simple. La bienvenida es un componente Blazor que `MainLayout` muestra en lugar de la app cuando `BienvenidaService` dice que corresponde. Drive pasa a informar también el nombre de la cuenta, para completar el saludo.

**Tech Stack:** HTML/CSS/JS sin dependencias; Blazor WASM .NET 10, MudBlazor; xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-14-acordate-landing-design.md` (y la landing aprobada en `docs/superpowers/specs/landing-prueba/index.html`).

## Global Constraints

- Textos en castellano rioplatense, como el resto de la app.
- Sin dependencias nuevas, sin fuentes externas, sin analíticas, cookies de seguimiento ni publicidad.
- Contacto: `marrassinimatias+acordate-contacto@gmail.com`. Código: `https://github.com/MatiasMarrassini/Acordate`.
- Rutas relativas en la landing: en producción vive en `matiasmarrassini.github.io/Acordate/` y la app en `…/Acordate/app/`.
- El desarrollo local de la app no cambia (`localhost:5278`, `<base href="/">`). Mudar la app a `/app/` al publicar es el paso 3, no este.
- El botón de Google sigue el diseño oficial: fondo blanco, borde `#dadce0`, G a color, texto «Empezar con Google» / «Entrar con Google».
- Saludo: mismos cortes que `Saludo.cs` (05:00–12:59 «Buen día», 13:00–19:59 «Buenas tardes», resto «Buenas noches»).
- Corre la suite con `.superpowers/sdd/t.sh [filtro]`.

## Review Focus

1. Quien ya usa Acordate y entra por `?empezar=google` o `?empezar=invitado` no ve la bienvenida y el parámetro desaparece de la dirección.
2. Cancelar o fallar la ventana de Google en la bienvenida la deja en pantalla con el mensaje, sin entrar a la app a medias.
3. Google devuelve el nombre vacío o ausente, o con varios nombres («Matías Ezequiel Marrassini»): se usa solo el primero; vacío no pisa nada.
4. Después de «Borrar todo», la bienvenida vuelve a aparecer.
5. Con `prefers-reduced-motion`, el nombre de la landing no cambia solo.

---

### Task 1: Landing estática

**Files:**
- Create: `landing/index.html`, `landing/landing.css`, `landing/landing.js`, `landing/icono.svg`, `landing/og.png` (1200×630, puede salir de una captura de la vista de ejemplo)
- Modify: `.claude/launch.json` (reemplazar la entrada temporal `landing-prueba` por `landing`: `python -m http.server 5300 --directory landing`)
- Delete: `docs/superpowers/specs/landing-prueba/` (ya queda incorporada)

**Interfaces:**
- Produces: `landing.css` con los estilos compartidos (fondo, encabezado, pie, botones) que usa la Task 2; `landing.js` con `urlApp(empezar)` que usan las tres páginas.

- [ ] **Step 1: Pasar la prueba aprobada a la estructura final.** Partir de `landing-prueba/index.html`: CSS a `landing.css`, JS a `landing.js`. Cambios respecto de la prueba:
  - íconos de las cuatro tarjetas: SVG de contorno como los de la app (calendario, campana, nota, nube con flechas), sin emojis;
  - enlaces: «Funciones» → `#funciones`, «Privacidad» → `privacidad.html`, «Condiciones» → `condiciones.html`, GitHub → la URL de Global Constraints;
  - `<head>`: título «Acordate · Recordatorios, notas y calendario», `meta description` con la bajada, Open Graph (`og:title`, `og:description`, `og:image` = `og.png`, `og:type` = `website`), favicon `icono.svg`, `lang="es"`;
  - `@media (prefers-reduced-motion: reduce)`: el nombre queda fijo («Lucía») y sin transición.
- [ ] **Step 2: Enlaces a la app.** En `landing.js`, `urlApp(empezar)`: si `location.hostname` es `localhost` o `127.0.0.1`, base `http://localhost:5278/`; si no, `app/`. Con `empezar` (`"google"` o `"invitado"`) agrega `?empezar=…`. Al cargar, cada `a[data-app]` toma `href = urlApp(this.dataset.app || null)`: «Abrir la app» sin valor, «Empezar con Google» con `google`, «Probar como invitado» con `invitado`.
- [ ] **Step 3: Verificar en el navegador.** `preview_start` con `landing`. Expected: sin errores en consola; en `localhost:5300` los tres botones apuntan a `http://localhost:5278/`, `…/?empezar=google` y `…/?empezar=invitado`; el nombre cambia cada ~2,6 s; a 375 px de ancho queda en una columna.
- [ ] **Step 4: Commit** — `feat(landing): página pública de Acordate`.

### Task 2: Privacidad y condiciones

**Files:**
- Create: `landing/privacidad.html`, `landing/condiciones.html`

**Interfaces:**
- Consumes: `landing.css`, `landing.js` (Task 1) para encabezado, pie y fondo.

- [ ] **Step 1: Escribir `privacidad.html`.** Mismo encabezado y pie que la landing; cuerpo en una columna legible (máx. ~720 px). Título «Política de privacidad», «Última actualización: 14 de diciembre de 2026». Secciones, con estos contenidos (la redacción es libre, clara y sin lenguaje de abogado):
  1. Qué es Acordate y que no tiene servidor propio ni base de datos: todo se guarda en el navegador de cada dispositivo.
  2. Si entrás con Google: Drive, solo la carpeta privada de la app (`drive.appdata`), con un archivo de Acordate, sin ver tus otros archivos; Calendar, lee los calendarios que elegís y escribe solo en el calendario «Acordate» que crea; tu correo y tu nombre, para mostrar con qué cuenta entraste y saludarte.
  3. La frase: «El uso y la transferencia de la información recibida de las API de Google cumplen la [Política de datos de usuario de los servicios de API de Google](https://developers.google.com/terms/api-services-user-data-policy), incluidos los requisitos de uso limitado.»
  4. IA opcional: el texto que pedís mejorar va directo desde tu navegador al proveedor que elegís (Google Gemini, OpenAI o Anthropic Claude) con tu clave; la clave queda en tu dispositivo y no viaja a Drive.
  5. Sin analíticas, sin publicidad, sin cookies de seguimiento.
  6. Cómo borrar todo: «Borrar todo» en Configuración → Datos; quitar el acceso en [myaccount.google.com/permissions](https://myaccount.google.com/permissions); borrar los datos ocultos de la app desde Drive → Configuración → Administrar apps.
  7. Contacto: el correo de Global Constraints.
- [ ] **Step 2: Escribir `condiciones.html`.** Título «Condiciones del servicio», misma fecha. Contenidos: es gratis y se ofrece tal cual, sin garantías; no reemplaza un sistema crítico (no depender solo de Acordate para algo médico, legal o de seguridad); cada uno es responsable de su cuenta de Google y de su clave de IA y de lo que le manda al proveedor; las condiciones pueden cambiar y se avisa en esta página con la fecha; contacto.
- [ ] **Step 3: Verificar.** Expected: las dos páginas abren desde el pie y el encabezado de la landing; los enlaces externos funcionan; sin errores en consola.
- [ ] **Step 4: Commit** — `feat(landing): privacidad y condiciones`.

### Task 3: El nombre de la cuenta de Google

**Files:**
- Modify: `src/Acordate/Services/Sync/IClienteDrive.cs`, `ClienteDrive.cs`, `SincronizacionDrive.cs`
- Modify: `tests/Acordate.Tests/Fakes/ClienteDriveFalso.cs`
- Test: `tests/Acordate.Tests/Services/SincronizacionDriveTests.cs`, `tests/Acordate.Tests/Services/PrimerNombreTests.cs`

**Interfaces:**
- Produces: `public sealed record CuentaDrive(string Correo, string? Nombre);` en `Services/Sync/IClienteDrive.cs`; `IClienteDrive.CuentaAsync()` devuelve `Task<CuentaDrive>`; `SincronizacionDrive.NombreCuenta` (`string?`, el `Nombre` de la última vez que se leyó la cuenta, no se guarda); `public static string? PrimerNombre(string? nombreCompleto)` en `Services/Saludo.cs`.

- [ ] **Step 1: Tests que fallan.**
  - `PrimerNombreTests`: `PrimerNombre("Matías Ezequiel Marrassini") == "Matías"`, `PrimerNombre("  Lucía ") == "Lucía"`, `PrimerNombre("")`, `PrimerNombre("   ")` y `PrimerNombre(null)` son `null`.
  - `SincronizacionDriveTests.Entrar_GuardaElNombreDeLaCuenta`: con `_drive.Nombre = "Matías Marrassini"`, después de `EntrarAsync()`, `_sync.NombreCuenta == "Matías Marrassini"`.
- [ ] **Step 2: Correr.** `.superpowers/sdd/t.sh "PrimerNombre|SincronizacionDrive"` → no compila (`PrimerNombre`, `NombreCuenta`, `Nombre` no existen).
- [ ] **Step 3: Implementar.** `ClienteDrive.CuentaAsync` pide `about?fields=user(emailAddress,displayName)`; `displayName` ausente → `null`. Los dos usos en `SincronizacionDrive` comparan `.Correo` y anotan `NombreCuenta`. El falso suma `Nombre` (default `null`).
- [ ] **Step 4: Correr la suite completa.** Expected: todo verde.
- [ ] **Step 5: Commit** — `feat(drive): leer el nombre de la cuenta de Google`.

### Task 4: Bienvenida dentro de la app

**Files:**
- Modify: `src/Acordate/Models/Configuracion.cs` (`public bool BienvenidaCompletada { get; init; }`, del dispositivo)
- Modify: `src/Acordate/Services/Sync/ConfigViajera.cs` (`BienvenidaCompletada` como `MigradoInicioUnico`: no viaja, se conserva la local)
- Create: `src/Acordate/Services/BienvenidaService.cs`
- Create: `src/Acordate/Components/Bienvenida.razor` (+ `.razor.css`)
- Modify: `src/Acordate/Layout/MainLayout.razor`, `src/Acordate/Program.cs`, `src/Acordate/Components/Configuracion/SeccionDatos.razor`
- Test: `tests/Acordate.Tests/Services/BienvenidaServiceTests.cs`, `tests/Acordate.Tests/Components/BienvenidaTests.cs`, `tests/Acordate.Tests/Services/CombinadorSyncTests.cs`

**Interfaces:**
- Consumes: `CuentaGoogle.EntrarAsync()` → `ResultadoEntrar`; `SincronizacionDrive.NombreCuenta`; `Saludo.PrimerNombre` (Task 3).
- Produces: `BienvenidaService(ConfiguracionService cfg, IRepositorio<Recordatorio> recordatorios, IRepositorio<Nota> notas, IAlmacenSync sync)` con `Task<bool> DebeMostrarAsync()` y `Task CompletarAsync(string? nombre)`; `public enum PasoBienvenida { Elegir, Google, Invitado }`; `public static PasoBienvenida PasoDesde(string? empezar)` (`"google"` → `Google`, `"invitado"` → `Invitado`, cualquier otra cosa → `Elegir`).

- [ ] **Step 1: Tests que fallan.**
  - `BienvenidaServiceTests`:
    - `DebeMostrar_DispositivoNuevo` → `true`.
    - `NoMuestra_ConRecordatorios`, `NoMuestra_ConNotas`, `NoMuestra_ConNombre`, `NoMuestra_ConSesionDeGoogle` (`EstadoSync.Activa = true`), `NoMuestra_SiYaSeCompleto` → `false` cada uno.
    - `Completar_GuardaNombreRecortadoYMarca`: `CompletarAsync("  Lucía ")` → `NombreUsuario == "Lucía"`, `BienvenidaCompletada == true`.
    - `Completar_SinNombre_NoPisaElNombre`: con `NombreUsuario = "Ana"` ya puesto, `CompletarAsync(null)` deja `"Ana"`.
    - `PasoDesde`: `"google"`, `"invitado"`, `"otra"`, `null`.
    - `Restablecer_VuelveLaBienvenida`: después de `CompletarAsync("Lucía")`, `cfg.RestablecerAsync()` (lo que hace «Borrar todo») → `DebeMostrarAsync() == true`.
  - `CombinadorSyncTests.BienvenidaCompletada_NoViaja`: la remota con `true` no cambia la local `false`, y viceversa.
  - `BienvenidaTests` (bUnit):
    - `Invitado_ConNombre_CompletaYAvisa`: escribir «Lucía» en `[data-test=nombre-invitado]`, clic en `[data-test=seguir-invitado]` → `NombreUsuario == "Lucía"`, se invoca `AlTerminar`.
    - `Google_Listo_UsaElPrimerNombre`: `_drive.Nombre = "Matías Marrassini"`, clic en `[data-test=entrar-google]` → `NombreUsuario == "Matías"`, `BienvenidaCompletada`, `AlTerminar` invocado.
    - `Google_Cancelado_SeQueda`: `_drive.DaToken = false` → `AlTerminar` no se invoca, `BienvenidaCompletada == false`, se ve `[data-test=error-google]` con «No se pudo entrar con Google. Probá de nuevo.».
    - `Google_SinPermisoDrive_Avisa`: `_drive.ErrorToken = new ErrorDrive(403, "…")` → `[data-test=error-google]` contiene «Acordate necesita permiso para guardar en tu Drive».
    - `PasoInvitado_EnfocaElNombre`: con `Paso = PasoBienvenida.Invitado` se renderiza el campo del nombre.
- [ ] **Step 2: Correr.** `.superpowers/sdd/t.sh "Bienvenida|CombinadorSync"` → no compila.
- [ ] **Step 3: Implementar `BienvenidaService`.** `DebeMostrarAsync` = no completada y nombre vacío y sin sesión activa y sin recordatorios ni notas. `CompletarAsync(nombre)`: nombre recortado no vacío lo guarda; siempre marca `BienvenidaCompletada`. Registrar en `Program.cs`.
- [ ] **Step 4: Implementar `Bienvenida.razor`.** Parámetros `PasoBienvenida Paso` y `EventCallback AlTerminar`. Pantalla centrada sobre el fondo de la app (no un diálogo, sin barra lateral): marca, «Bienvenido a Acordate», «Elegí cómo querés empezar.»; botón oficial «Entrar con Google» (`data-test=entrar-google`, destacado si `Paso == Google`) con «Recomendado: tus datos en todos tus dispositivos.»; separador; «¿Cómo te llamás?» (`data-test=nombre-invitado`, enfocado si `Paso == Invitado`), «Seguir como invitado» (`data-test=seguir-invitado`) y «Se guarda solo en este navegador. Podés entrar con Google después.». Google: `CuentaGoogle.EntrarAsync()`; `Listo` → `CompletarAsync(Saludo.PrimerNombre(Drive.NombreCuenta))` y `AlTerminar`; `SinPermisoDrive` → «Acordate necesita permiso para guardar en tu Drive. Volvé a entrar y dejá tildado el permiso de Drive.»; otro resultado → «No se pudo entrar con Google. Probá de nuevo.». Mientras espera, los botones quedan deshabilitados.
- [ ] **Step 5: Conectar en `MainLayout`.** Al iniciar: lee `empezar` de la dirección y, si está, navega a la misma ruta sin el parámetro (`replace: true`); pregunta `DebeMostrarAsync()`. Mientras no sabe, no dibuja nada; si corresponde, dibuja solo `<Bienvenida Paso=… AlTerminar=…>` (con los proveedores de MudBlazor); al terminar, la app normal en el Inicio. En `SeccionDatos`, al final de «Borrar todo» (después del aviso), `Nav.NavigateTo("./", forceLoad: true)`, así la app vuelve a arrancar y muestra la bienvenida.
- [ ] **Step 6: Correr la suite completa.** Expected: todo verde.
- [ ] **Step 7: Verificar en el navegador.** Con un perfil sin datos (pestaña nueva de la vista previa tras «Borrar todo»): aparece la bienvenida; «Seguir como invitado» con «Lucía» lleva al Inicio con «Buenas …, Lucía»; recargar no la vuelve a mostrar; `?empezar=invitado` en un dispositivo con datos no la muestra y el parámetro desaparece. Sin errores en consola.
- [ ] **Step 8: Commit** — `feat(bienvenida): primera vez en un dispositivo`.
