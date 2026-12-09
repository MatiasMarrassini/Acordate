// Notificaciones del sistema para Acordate (API Notification del navegador).

export function permiso() {
    return "Notification" in window ? Notification.permission : "unsupported";
}

export async function pedirPermiso() {
    if (!("Notification" in window)) return "unsupported";
    return await Notification.requestPermission();
}

export function mostrar(titulo, cuerpo, tag, abrirId) {
    if (permiso() !== "granted") return;
    const n = new Notification(titulo, { body: cuerpo, tag, icon: "icon-192.png" });
    n.onclick = () => {
        window.focus();
        Blazor.navigateTo("recordatorios" + (abrirId ? "?abrir=" + abrirId : ""));
        n.close();
    };
}
