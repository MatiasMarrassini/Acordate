// Notificaciones del sistema para Acordate (API Notification del navegador).

export function permiso() {
    return "Notification" in window ? Notification.permission : "unsupported";
}

export async function pedirPermiso() {
    if (!("Notification" in window)) return "unsupported";
    return await Notification.requestPermission();
}

export async function mostrar(titulo, cuerpo, tag, abrirId) {
    if (permiso() !== "granted") return;
    const opciones = { body: cuerpo, tag, icon: "icon-192.png" };
    try {
        const n = new Notification(titulo, opciones);
        n.onclick = () => {
            window.focus();
            Blazor.navigateTo("recordatorios" + (abrirId ? "?abrir=" + abrirId : ""));
            n.close();
        };
    } catch {
        // Algunos navegadores solo dejan mostrarla a través del service worker.
        const registro = await navigator.serviceWorker?.ready;
        await registro?.showNotification(titulo, opciones);
    }
}
