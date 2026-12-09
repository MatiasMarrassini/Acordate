// Google Identity Services (modelo de token) para Acordate. Sin backend: el token vive en memoria.
const SCRIPT_GIS = "https://accounts.google.com/gsi/client";
const ESPERA_MAXIMA_MS = 15000;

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

// Devuelve { token, expiraEnSeg } o null si el usuario cancela, falla, o (en silencio) Google pide interacción.
export async function pedirToken(clientId, scope, interactivo) {
    await cargar();
    return new Promise(resolve => {
        let listo = false;
        const terminar = valor => { if (!listo) { listo = true; resolve(valor); } };
        const cliente = google.accounts.oauth2.initTokenClient({
            client_id: clientId,
            scope,
            include_granted_scopes: true,
            callback: r => terminar(r && r.access_token && !r.error ? { token: r.access_token, expiraEnSeg: Number(r.expires_in) || 3600 } : null),
            error_callback: () => terminar(null),
        });
        const prompt = interactivo ? (pidioAlgunaVez ? "select_account" : "consent") : "";
        pidioAlgunaVez = true;
        cliente.requestAccessToken({ prompt });
        setTimeout(() => terminar(null), ESPERA_MAXIMA_MS);
    });
}

export async function revocar(token) {
    await cargar();
    return new Promise(resolve => google.accounts.oauth2.revoke(token, () => resolve()));
}
