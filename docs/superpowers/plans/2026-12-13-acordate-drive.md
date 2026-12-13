# Entrar con Google y sincronizar con Drive — plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que Acordate, opcionalmente, guarde y junte todos los datos en un archivo `acordate.json` de la carpeta privada de la app en el Drive del usuario, para usarlo en varios dispositivos.

**Architecture:** Cada dispositivo sigue con IndexedDB. Un servicio `SincronizacionDrive` baja el archivo, lo junta con lo local con una función pura (`CombinadorSync`), aplica el resultado localmente y lo sube. Las marcas de cambio (`ModificadoEn`) y la lista de borrados viven en los modelos y en un almacén local nuevo. Drive se habla por REST (v3) con el token de Google Identity Services, igual que Calendar.

**Tech Stack:** Blazor WebAssembly .NET 10, MudBlazor, IndexedDB (`wwwroot/js/acordate-db.js`), Google Identity Services, Drive REST v3, xUnit + bUnit.

**Spec:** `docs/superpowers/specs/2026-12-13-acordate-drive-design.md`

## Global Constraints

- Permiso de Drive: `https://www.googleapis.com/auth/drive.appdata`. Archivo: `acordate.json` en `appDataFolder`.
- Entrar es opcional: sin cuenta, la app funciona como hoy y no hace ninguna llamada a Drive.
- Sincroniza: al abrir (si había cuenta), al volver a la pestaña, 3 s después del último cambio, cada 5 min y con «Sincronizar ahora». Nunca dos a la vez; un pedido durante una sincronización dispara otra al terminar.
- Juntar: ítem por ítem por id, gana `ModificadoEn` más nuevo; un borrado gana si su fecha es posterior al `ModificadoEn` del ítem; borrados de más de 90 días se descartan.
- No viajan: la conexión de la IA, el token y el estado de la cuenta, el estado de los avisos y los pospuestos, la caché de eventos de Google, `GoogleConectado`, `SyncTokenAcordate`, `EventosGoogleABorrar`.
- Lo que escribe la sincronización con Calendar (`GoogleEventId`, `GoogleEtag`, `UltimaSync`) no cambia `ModificadoEn`.
- En cada ronda, primero Drive y después Calendar.
- El archivo de Drive tiene su propia versión de formato; uno más nuevo que el que entiende la app → no se sube nada y se muestra «Actualizá Acordate en este dispositivo para seguir sincronizando».
- Todos los textos en castellano rioplatense, como el resto de la app.

## Review Focus

1. Relojes de dos dispositivos con minutos de diferencia: el cambio hecho después (en tiempo real) puede perder; lo esperable es que no se pierda nada que no se haya pisado a sabiendas. Test en la Tarea 2: un ítem con `ModificadoEn` igual en los dos lados se resuelve siempre igual (por contenido estable, no al azar).
2. Token vencido o red caída en medio de una sincronización: lo local no puede quedar a medio aplicar. Test en la Tarea 4: si `SubirAsync` falla, lo local ya juntado queda guardado y la próxima ronda vuelve a subir.
3. Dos pestañas del mismo dispositivo sincronizando a la vez: el segundo «subir» encuentra la versión cambiada y vuelve a juntar. Test en la Tarea 4: `SubirAsync` devuelve conflicto una vez → se vuelve a bajar y juntar y se sube.
4. Un archivo de Drive con una fecha de borrado de un ítem que el usuario volvió a crear con «Deshacer» en otro dispositivo después: el ítem restaurado (con `ModificadoEn` más nuevo) gana. Test en la Tarea 2.
5. Una nota con imágenes de varios cientos de KB: la subida no debe cortar por el tiempo de espera de 20 s del `HttpClient` compartido. En la Tarea 3, el cliente de Drive usa su propio `HttpClient` con 60 s.

---

### Task 1: Marcas de cambio y lista de borrados

**Files:**
- Modify: `src/Acordate/Models/Recordatorio.cs`, `Models/Nota.cs`, `Models/Etiqueta.cs`, `Models/Plantilla.cs`, `Models/Configuracion.cs`
- Create: `src/Acordate/Models/Borrado.cs`, `src/Acordate/Storage/IAlmacenSync.cs`, `Storage/AlmacenSyncIndexedDb.cs`, `Storage/AlmacenSyncEnMemoria.cs`, `src/Acordate/Services/Sync/RegistroBorrados.cs`
- Modify: `Services/RecordatoriosService.cs`, `Services/NotasService.cs`, `Services/EtiquetasService.cs`, `Services/ConfiguracionService.cs`, `Components/Configuracion/SeccionPlantillas.razor`, `Program.cs`
- Test: `tests/Acordate.Tests/Services/MarcasSyncTests.cs`

**Interfaces:**
- Produces:
  - `Recordatorio.ModificadoEn`, `Nota.ModificadoEn`: `DateTime` (se pone con cada guardado hecho por el usuario).
  - `Etiqueta` y `Plantilla`: propiedad `DateTime ModificadoEn` (en `Etiqueta`, parámetro opcional del record con valor por defecto, para no romper los `new Etiqueta(id, nombre, color)` existentes).
  - `Configuracion.ModificadoEn: DateTime` — solo cambia cuando cambia la parte que viaja (ver `ConfigViajera` en la Tarea 2; en esta tarea, la regla se implementa comparando todo menos los campos que no viajan, listados en Global Constraints).
  - `enum TipoBorrado { Recordatorio, Nota, Etiqueta, Plantilla }`; `sealed record Borrado(TipoBorrado Tipo, Guid Id, DateTime En)`.
  - `sealed record EstadoSync` con `IReadOnlyList<Borrado> Borrados`, `bool Activa`, `string? Cuenta`, `string? ArchivoId`, `string? VersionRemota`, `DateTime? UltimaSync`, `bool ReemplazarRemoto` (valores por defecto: vacío/false/null).
  - `IAlmacenSync { Task<EstadoSync> LeerAsync(); Task GuardarAsync(EstadoSync e); Task BorrarAsync(); }` — en IndexedDB, clave `"sync"` en el store `config` (sin subir la versión de la base).
  - `RegistroBorrados(IAlmacenSync almacen, TimeProvider tiempo)`: `Task AnotarAsync(TipoBorrado t, Guid id)`, `Task QuitarAsync(Guid id)`, `event Action? Cambio`.
  - `RecordatoriosService.GuardarDesdeGoogleAsync(Recordatorio r, bool contenidoCambio = false)`: solo con `contenidoCambio` pone `ModificadoEn`.
  - Los servicios reciben `RegistroBorrados? borrados = null` como último parámetro del constructor (así los tests existentes no cambian).

- [ ] **Step 1: Write the failing tests** en `MarcasSyncTests.cs`:
  - `GuardarRecordatorio_PoneModificadoEn` — `Svc.GuardarAsync(r)` con el reloj en `2026-12-13 10:00` → `r.ModificadoEn == 2026-12-13 10:00`.
  - `TildarChecklist_PoneModificadoEn_PeroNoActualizadoEn` — el camino que tilda un paso deja `ActualizadoEn` como estaba y cambia `ModificadoEn`.
  - `GuardarDesdeGoogle_SinContenido_NoTocaModificadoEn` y `..._ConContenido_LoActualiza`.
  - `BorrarRecordatorio_AnotaBorrado` — después de `BorrarAsync(id)`, `(await almacen.LeerAsync()).Borrados` tiene `(Recordatorio, id, ahora)`.
  - `DeshacerBorrado_QuitaElBorrado` (recordatorio y nota).
  - `NotaVaciada_AnotaBorrado`; `BorrarEtiqueta_AnotaBorrado`; `BorrarPlantilla_AnotaBorrado`.
  - `CambiarTema_PoneModificadoEnDeConfiguracion`; `CambiarGoogleConectado_NoTocaModificadoEn`.
- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "FullyQualifiedName~MarcasSync"` — Expected: no compila (faltan `ModificadoEn`, `RegistroBorrados`).
- [ ] **Step 3: Implement.** Todos los `repo.GuardarAsync` de `RecordatoriosService` y `NotasService` hechos por el usuario pasan por un helper que pone `ModificadoEn = Ahora`. El borrado de plantillas pasa a un método nuevo `EtiquetasService`-like o queda en `SeccionPlantillas`, pero siempre llama a `RegistroBorrados.AnotarAsync(TipoBorrado.Plantilla, id)`. `ConfiguracionService` compara antes/después sin los campos que no viajan para decidir si pone `ModificadoEn`. Registrar `IAlmacenSync` y `RegistroBorrados` en `Program.cs`.
- [ ] **Step 4: Run** el filtro de arriba y la suite completa `.superpowers/sdd/t.sh` — Expected: todo en verde.
- [ ] **Step 5: Commit** `feat(sync): marcas de cambio y lista de borrados`.

### Task 2: Juntar dos copias (lógica pura)

**Files:**
- Create: `src/Acordate/Models/ArchivoSync.cs`, `src/Acordate/Services/Sync/ConfigViajera.cs`, `src/Acordate/Services/Sync/CombinadorSync.cs`
- Test: `tests/Acordate.Tests/Services/CombinadorSyncTests.cs`

**Interfaces:**
- Consumes: `ModificadoEn`, `Borrado`, `TipoBorrado` (Tarea 1).
- Produces:
  - `sealed record ArchivoSync(int Version, List<Recordatorio> Recordatorios, List<Nota> Notas, Configuracion Configuracion, List<Borrado> Borrados)` con `const int VersionActual = 1`. `Configuracion` contiene solo la parte que viaja.
  - `static class ConfigViajera`: `Configuracion Extraer(Configuracion c)` (deja en su valor por defecto los campos que no viajan) y `Configuracion Aplicar(Configuracion local, Configuracion viajera)` (toma de `viajera` lo que viaja y conserva de `local` lo que no).
  - `static class CombinadorSync`: `ArchivoSync Juntar(ArchivoSync local, ArchivoSync remoto, DateTime ahora)` y `IReadOnlyList<string> EventosGoogleDeBorrados(ArchivoSync antes, ArchivoSync despues)` (los `GoogleEventId` de recordatorios que estaban en `antes` y desaparecieron por un borrado de `despues`).

- [ ] **Step 1: Write the failing tests:**
  - `SoloLocal_Queda`, `SoloRemoto_Queda`.
  - `EnLosDos_GanaElModificadoMasNuevo` (recordatorio y nota).
  - `Empate_SeResuelveIgualEnLosDosSentidos` — `Juntar(a,b)` y `Juntar(b,a)` dan el mismo ítem (desempate estable, por ejemplo comparando el JSON del ítem).
  - `BorradoPosterior_GanaSobreElItem`; `ItemModificadoDespuesDelBorrado_Gana` (Review Focus 4).
  - `Borrados_DeMasDe90Dias_SeDescartan` (con `ahora = 2026-12-13`, uno de `2026-09-13` se descarta y uno de `2026-09-15` queda).
  - `Etiquetas_SeJuntanPorId` — etiqueta nueva en cada lado → quedan las dos; tema distinto → gana la config con `ModificadoEn` más nuevo, pero las dos etiquetas siguen.
  - `EtiquetaBorrada_NoVuelve`; `PlantillaBorrada_NoVuelve`.
  - `CamposDeGoogle_GanaUltimaSyncMasNueva` y `GoogleEventId_NuncaSeVuelveVacio`.
  - `ConfigViajera_NoLlevaLoDelDispositivo` — `Extraer` deja `GoogleConectado == false`, `SyncTokenAcordate == null`, `EventosGoogleABorrar` vacío; `Aplicar` conserva los del local.
  - `EventosGoogleDeBorrados_DevuelveLosIdsDeLoBorrado`.
- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "FullyQualifiedName~CombinadorSync"` — Expected: no compila.
- [ ] **Step 3: Implement** las tres piezas. `ModificadoEn` de config: gana el bloque más nuevo; etiquetas y plantillas se juntan por id con su `ModificadoEn` y los borrados, y se ponen en la config ganadora.
- [ ] **Step 4: Run** el filtro y la suite completa — Expected: en verde.
- [ ] **Step 5: Commit** `feat(sync): juntar dos copias ítem por ítem`.

### Task 3: Cliente de Drive

**Files:**
- Create: `src/Acordate/Services/Sync/IClienteDrive.cs`, `src/Acordate/Services/Sync/ClienteDrive.cs`
- Modify: `wwwroot/js/acordate-google.js` (si hace falta: `pedirToken` ya recibe el permiso por parámetro), `Program.cs`
- Create (test): `tests/Acordate.Tests/Fakes/ClienteDriveFalso.cs`
- Test: `tests/Acordate.Tests/Services/ClienteDriveFalsoTests.cs`

**Interfaces:**
- Produces:
  - `sealed class ErrorDrive(int? status, string mensaje) : Exception` — `status` null = red; 401/403 = permiso; 412 = la versión cambió.
  - `interface IClienteDrive`:
    - `bool Configurado { get; }`
    - `Task<bool> PedirTokenAsync(bool interactivo)`
    - `Task RevocarAsync()`
    - `Task<string> CuentaAsync()` — el correo, con `GET https://www.googleapis.com/drive/v3/about?fields=user(emailAddress)`.
    - `Task<(string? Id, string? Json, string? Version)> BajarAsync()` — busca `acordate.json` en `appDataFolder` (`spaces=appDataFolder`, campos `id,version`), y si existe baja el contenido (`alt=media`). Sin archivo → `(null, null, null)`.
    - `Task<string> SubirAsync(string? id, string json, string? versionEsperada)` — si `id` es null lo crea (multipart, `parents=["appDataFolder"]`); si no, antes de actualizar lee la `version` actual y si difiere de `versionEsperada` lanza `ErrorDrive(412, …)`; devuelve la versión nueva.
    - `Task BorrarArchivoAsync(string id)`.
  - `ClienteDrive(IJSRuntime js, IConfiguration config, TimeProvider tiempo)`: usa el mismo `Google:ClientId` y el `pedirToken` de `acordate-google.js` con el permiso `drive.appdata`; su propio `HttpClient` con 60 s de espera (Review Focus 5).
  - `ClienteDriveFalso`: guarda el archivo en memoria, cuenta las versiones, y permite programar fallas (`FallarProximaSubida(int? status)`, `CambiarVersionPorOtroDispositivo()`).

- [ ] **Step 1: Write the failing tests** del falso (son la especificación que el real tiene que cumplir): `Bajar_SinArchivo_DevuelveNulos`; `Subir_SinId_LoCrea_YBajarLoDevuelve`; `Subir_ConVersionVieja_Lanza412`; `Subir_ActualizaLaVersion`.
- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "FullyQualifiedName~ClienteDriveFalso"` — Expected: no compila.
- [ ] **Step 3: Implement** `IClienteDrive`, `ErrorDrive`, `ClienteDriveFalso` y `ClienteDrive`. El real no tiene test automático (no hay red en las pruebas): `Ruling` en el registro y se prueba con la cuenta real cuando exista el Client ID.
- [ ] **Step 4: Run** el filtro y la suite — Expected: en verde.
- [ ] **Step 5: Commit** `feat(sync): cliente de Drive`.

### Task 4: El servicio de sincronización

**Files:**
- Create: `src/Acordate/Services/Sync/SincronizacionDrive.cs`
- Modify: `Services/TareasPeriodicas.cs` (primero Drive, después Calendar), `Services/BackupService.cs` (importar marca `ReemplazarRemoto`), `wwwroot/js/acordate-util.js` (aviso al volver a la pestaña: `visibilitychange` → `[JSInvokable]`), `Program.cs`
- Test: `tests/Acordate.Tests/Services/SincronizacionDriveTests.cs`

**Interfaces:**
- Consumes: `IClienteDrive` (Tarea 3), `CombinadorSync`, `ConfigViajera`, `ArchivoSync` (Tarea 2), `IAlmacenSync`, `RegistroBorrados` (Tarea 1), `IRepositorio<Recordatorio>`, `IRepositorio<Nota>`, `ConfiguracionService`, `RecordatoriosService.Cambio`, `NotasService.Cambio`.
- Produces:
  - `enum EstadoDrive { SinConfigurar, Desactivada, Sincronizando, Sincronizada, SinConexion, Reconectar, Error, VersionNueva }`
  - `enum ResultadoEntrar { Listo, Cancelado, OtraCuenta, HayDatosParaJuntar }`
  - `SincronizacionDrive`:
    - `EstadoDrive Estado`, `string? Cuenta`, `DateTime? UltimaSync`, `string? MensajeError`, `event Action? Cambio`
    - `Task IniciarAsync()` — al abrir: si `EstadoSync.Activa`, token silencioso y sincroniza.
    - `Task<ResultadoEntrar> EntrarAsync()` — token interactivo, lee la cuenta; si `EstadoSync.Cuenta` es otra → `OtraCuenta` (sin tocar nada); si hay archivo en Drive y datos locales → `HayDatosParaJuntar` (sin tocar nada); si no, activa y sincroniza → `Listo`.
    - `Task ConfirmarEntrarAsync(bool sumarLocal)` — después de `OtraCuenta`/`HayDatosParaJuntar`: con `true` junta; con `false` reemplaza lo local con lo de Drive.
    - `Task SincronizarAsync()`, `void ProgramarTrasCambio()` (3 s), `Task SincronizarSiTocaAsync()` (5 min), `Task SalirAsync()`, `Task BorrarArchivoRemotoAsync()`.
    - `bool ArchivoDanado` y `Task ReemplazarRemotoConLocalAsync()` — si el archivo de Drive no se puede leer, no se sube nada encima hasta que el usuario elija reemplazarlo con lo de este dispositivo.
    - La sincronización solo se activa con `EntrarAsync`: quien ya tenía Calendar conectado sigue sin Drive hasta entrar.
  - Una ronda: leer `EstadoSync` → `BajarAsync` → si la versión de formato es mayor que `ArchivoSync.VersionActual`, estado `VersionNueva` y fin → `Juntar` (o, con `ReemplazarRemoto`, usar lo local sin juntar) → aplicar local (`ReemplazarTodosAsync` y `ConfiguracionService.ReemplazarAsync(ConfigViajera.Aplicar(...))`, sin poner `ModificadoEn`) → anotar en `EventosGoogleABorrar` los ids de `EventosGoogleDeBorrados` → `SubirAsync`; un 412 → una sola vez más desde bajar → guardar `EstadoSync`.

- [ ] **Step 1: Write the failing tests** (con `ClienteDriveFalso`, repos en memoria y `FakeTimeProvider`):
  - `SinCuenta_NoLlamaADrive`.
  - `Entrar_DriveVacio_SubeLoLocal`.
  - `Entrar_DriveConDatos_YLocalConDatos_PideConfirmar` → `HayDatosParaJuntar`; luego `ConfirmarEntrarAsync(true)` deja los dos conjuntos.
  - `Entrar_OtraCuenta_NoTocaNada` → `OtraCuenta`; `ConfirmarEntrarAsync(false)` deja solo lo de Drive.
  - `Ronda_JuntaYSubeElResultado`.
  - `Conflicto412_VuelveAJuntarYSube` (Review Focus 3).
  - `FallaAlSubir_LoLocalQuedaJuntado_YReintenta` (Review Focus 2).
  - `SinRed_EstadoSinConexion`; `Token401_EstadoReconectar`.
  - `VersionMasNueva_NoSube_EstadoVersionNueva`.
  - `ArchivoDanado_NoSube_EstadoError`; `ReemplazarRemotoConLocal_SubeLoLocal`.
  - `BorradoQueLlega_AnotaEventoGoogleABorrar`.
  - `ImportarBackup_ReemplazaDrive_SinJuntar`.
  - `CambioLocal_SincronizaALos3Segundos` y `DosCambiosSeguidos_UnaSolaRonda`.
  - `Salir_NoBorraDatosLocales`.
- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "FullyQualifiedName~SincronizacionDrive"` — Expected: no compila.
- [ ] **Step 3: Implement** el servicio, el aviso de volver a la pestaña y el orden en `TareasPeriodicas` (Drive antes que Calendar).
- [ ] **Step 4: Run** el filtro y la suite completa — Expected: en verde.
- [ ] **Step 5: Commit** `feat(sync): sincronización con Drive`.

### Task 5: Google Calendar con varios dispositivos

**Files:**
- Modify: `Services/Google/ClienteGoogle.cs`, `Services/Google/IClienteGoogle.cs`, `Services/Google/CalendarioAcordateSync.cs`, `tests/Acordate.Tests/Fakes/ClienteGoogleFalso.cs`
- Test: `tests/Acordate.Tests/Services/CalendarioAcordateSyncTests.cs` (agregar)

**Interfaces:**
- Produces: `static string MapeoRecordatorio.IdEventoGoogle(Guid id)` — el `Guid` en hexadecimal sin guiones, en minúsculas (32 caracteres, válidos para Google). `CrearEventoAsync` manda ese id; un 409 se resuelve con `ReemplazarEventoAsync` sobre ese id con el contenido actual y `status: "confirmed"`.

- [ ] **Step 1: Write the failing tests:** `Crear_UsaIdDerivadoDelRecordatorio`; `Crear_409_ReemplazaYConfirma` (el falso responde 409 al crear si ya tiene ese id, aunque esté cancelado); `Restaurado_TrasBorradoEnGoogle_VuelveAQuedarConfirmado`.
- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "FullyQualifiedName~CalendarioAcordateSync"` — Expected: fallan los tres.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** el filtro y la suite completa — Expected: en verde.
- [ ] **Step 5: Commit** `feat(google): id de evento derivado del recordatorio`.

### Task 6: Configuración → Cuenta y sincronización

**Files:**
- Create: `src/Acordate/Components/Configuracion/SeccionCuenta.razor` (+ `.razor.css`)
- Modify: `Pages/Configuracion.razor` (categoría `("cuenta", "Cuenta y sincronización", Icons.Material.Outlined.Sync)`, primera de la lista), `Components/Configuracion/SeccionDatos.razor` (aviso al importar con cuenta activa; «Borrar todos los datos» con cuenta activa elige entre «Solo este dispositivo» y «También Drive»)
- Test: `tests/Acordate.Tests/Components/SeccionCuentaTests.cs`, `SeccionDatosTests.cs` (agregar)

**Interfaces:**
- Consumes: `SincronizacionDrive` (Tarea 4).

Textos fijos (del diseño):
- Juntar la primera vez: «Vamos a juntar lo que tenés en este dispositivo con lo de tu Drive».
- Otra cuenta: «Este dispositivo tiene datos de otra cuenta de Google. ¿Querés sumarlos a esta cuenta o empezar solo con lo de esta cuenta?» con botones «Sumarlos» y «Empezar solo con lo de esta cuenta» (este último ofrece antes «Exportar backup»).
- Importar con cuenta: «Esto reemplaza tus datos en este dispositivo y en Drive. Lo que tus otros dispositivos tengan de más se va a volver a sumar».
- Versión nueva: «Actualizá Acordate en este dispositivo para seguir sincronizando».
- Archivo dañado: «No se pudo leer tu copia en Drive.» con el botón «Reemplazar con lo de este dispositivo».
- Calendar sigue en Configuración → Integraciones, presentado como «en este dispositivo» (el diseño decide que Calendar se activa por dispositivo); la cuenta para Drive tiene su propia sección. *(Decisión del plan.)*

- [ ] **Step 1: Write the failing tests:** `SinClientId_MuestraQueNoEstaDisponible`; `SinCuenta_MuestraEntrar` (`data-test=entrar-google`); `ConCuenta_MuestraCuentaUltimaSyncYAcciones` (`sincronizar-ahora`, `salir-cuenta`); `HayDatosParaJuntar_MuestraAvisoYConfirma`; `OtraCuenta_MuestraLasDosOpciones`; `Estados_MuestranSuTexto` (SinConexion, Reconectar con botón, Error con mensaje, VersionNueva, archivo dañado con su botón); en `SeccionDatosTests`: `Importar_ConCuenta_Avisa` y `BorrarTodo_ConCuenta_PreguntaSiTambienDrive`.
- [ ] **Step 2: Run** `.superpowers/sdd/t.sh "FullyQualifiedName~SeccionCuenta|FullyQualifiedName~SeccionDatos"` — Expected: no compila.
- [ ] **Step 3: Implement**, siguiendo el estilo de `SeccionIntegraciones` (que sigue manejando Calendar, ahora presentado como «en este dispositivo»).
- [ ] **Step 4: Run** el filtro y la suite completa — Expected: en verde. Verificar en el navegador sin Client ID que la sección muestra el estado «no disponible» y nada se rompe.
- [ ] **Step 5: Commit** `feat(sync): sección Cuenta y sincronización`.
