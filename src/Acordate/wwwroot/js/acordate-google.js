// Google Identity Services (modelo de token) para Acordate. Sin backend: el token vive en memoria.
const SCRIPT_GIS = "https://accounts.google.com/gsi/client";
// En silencio, si Google no contesta rápido es que hace falta un clic. Con la ventana abierta, el usuario
// puede tardar (cuenta, contraseña, 2FA, permisos): solo se corta si queda colgada mucho tiempo.
const ESPERA_SILENCIOSA_MS = 15000;
const ESPERA_INTERACTIVA_MS = 5 * 60 * 1000;

let cargando = null;
let pidioAlgunaVez = false;

export function cargar() {
    if (!cargando) {
        cargando = new Promise((resolve, reject) => {
            if (window.google?.accounts?.oauth2) { resolve(); return; }
            const s = document.createElement("script");
            s.src = SCRIPT_GIS;
            s.async = true;
            s.onload = () => resolve();
            s.onerror = () => { cargando = null; reject(new Error("No se pudo cargar Google Identity Services")); };
            document.head.appendChild(s);
        });
    }
    return cargando;
}

// Devuelve { token, expiraEnSeg, scope } (scope: los permisos que Google dio); null si el usuario cancela o Google pide interacción;
// { error: "red" } si no se pudo cargar Google (sin conexión).
export async function pedirToken(clientId, scope, interactivo, hint) {
    try { await cargar(); }
    catch { return { error: "red" }; }

    return new Promise(resolve => {
        let listo = false;
        const terminar = valor => { if (!listo) { listo = true; resolve(valor); } };
        const cliente = google.accounts.oauth2.initTokenClient({
            client_id: clientId,
            scope,
            include_granted_scopes: true,
            ...(hint ? { hint, login_hint: hint } : {}),
            callback: r => terminar(r && r.access_token && !r.error ? { token: r.access_token, expiraEnSeg: Number(r.expires_in) || 3600, scope: r.scope || null } : null),
            // popup_closed (canceló), popup_failed_to_open (bloqueada: hace falta un clic), etc.
            error_callback: () => terminar(null),
        });
        const prompt = interactivo ? (pidioAlgunaVez ? "select_account" : "consent") : "";
        pidioAlgunaVez = true;
        cliente.requestAccessToken({ prompt });
        setTimeout(() => terminar(null), interactivo ? ESPERA_INTERACTIVA_MS : ESPERA_SILENCIOSA_MS);
    });
}

export async function revocar(token) {
    await cargar();
    return new Promise(resolve => google.accounts.oauth2.revoke(token, () => resolve()));
}

// Renovar el permiso en el próximo clic. En silencio, Google necesita abrir una ventanita (se cierra sola) y el navegador
// la bloquea si no hubo un clic del usuario: por eso, cada hora, cuando vencía el permiso, la app pedía «Reconectar».
// Se usa «click» (en la fase de captura): cuenta como gesto del usuario también en pantallas táctiles.
let renovacion = null;

export function renovarAlTocar(clientId, scope, hint, dotnet) {
    renovacion = { clientId, scope, hint, dotnet };
    document.removeEventListener("click", alTocar, true);
    document.addEventListener("click", alTocar, true);
}

export function cancelarRenovacion() {
    renovacion = null;
    document.removeEventListener("click", alTocar, true);
}

function alTocar(e) {
    const r = renovacion;
    if (!r) { cancelarRenovacion(); return; }
    // Los botones que abren la ventana de Google la necesitan para ellos: se espera al clic siguiente.
    if (e.target instanceof Element && e.target.closest("[data-google-auth]")) return;
    if (!window.google?.accounts?.oauth2) return;
    cancelarRenovacion();
    const cliente = google.accounts.oauth2.initTokenClient({
        client_id: r.clientId,
        scope: r.scope,
        include_granted_scopes: true,
        ...(r.hint ? { hint: r.hint, login_hint: r.hint } : {}),
        callback: t => {
            if (t && t.access_token && !t.error)
                r.dotnet.invokeMethodAsync("TokenRenovado", t.access_token, Number(t.expires_in) || 3600, t.scope || null);
        },
        // Si el navegador igual bloqueó la ventanita, se vuelve a intentar en el clic siguiente.
        error_callback: err => {
            if (err && err.type === "popup_failed_to_open" && !renovacion) renovarAlTocar(r.clientId, r.scope, r.hint, r.dotnet);
        },
    });
    cliente.requestAccessToken({ prompt: "" });
}
