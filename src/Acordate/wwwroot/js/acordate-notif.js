// Notificaciones del sistema para Acordate (API Notification del navegador).

export function permiso() {
    return "Notification" in window ? Notification.permission : "unsupported";
}

export async function pedirPermiso() {
    if (!("Notification" in window)) return "unsupported";
    return await Notification.requestPermission();
}

export async function mostrar(titulo, cuerpo, tag, destino, datosPosponer) {
    if (permiso() !== "granted") return;
    const opciones = { body: cuerpo, tag, icon: "icon-192.png" };

    // Los botones «10 min» y «1 hora» solo existen en las notificaciones del service worker (tanda E3).
    if (datosPosponer) {
        const registro = await registroActivo();
        if (registro) {
            await registro.showNotification(titulo, {
                ...opciones,
                data: { destino: destino || "recordatorios", tag, datos: datosPosponer },
                actions: [{ action: "p10", title: "10 min" }, { action: "p60", title: "1 hora" }],
            });
            return;
        }
    }

    try {
        const n = new Notification(titulo, opciones);
        n.onclick = () => {
            window.focus();
            Blazor.navigateTo(destino || "recordatorios");
            n.close();
        };
    } catch {
        // Algunos navegadores solo dejan mostrarla a través del service worker.
        const registro = await registroActivo();
        await registro?.showNotification(titulo, { ...opciones, data: { destino: destino || "recordatorios", tag } });
    }
}

// Sin service worker activo (sin soporte, o todavía instalándose la primera vez) no se usa: showNotification fallaría.
async function registroActivo() {
    if (!("serviceWorker" in navigator)) return null;
    const registro = await navigator.serviceWorker.getRegistration();
    return registro?.active ? registro : null;
}

// El service worker avisa qué se tocó en la notificación: posponer o abrir.
export function escuchar(oyente) {
    if (!("serviceWorker" in navigator)) return;
    navigator.serviceWorker.addEventListener("message", e => {
        const m = e.data;
        if (!m || m.origen !== "acordate-notif") return;
        if (m.tipo === "posponer") oyente.invokeMethodAsync("Posponer", m.tag, m.minutos, m.datos ?? null);
        else if (m.tipo === "abrir") { window.focus(); Blazor.navigateTo(m.destino); }
    });
}
