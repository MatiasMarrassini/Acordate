// Notificaciones del sistema para Acordate (API Notification del navegador).

export function permiso() {
    return "Notification" in window ? Notification.permission : "unsupported";
}

export async function pedirPermiso() {
    if (!("Notification" in window)) return "unsupported";
    return await Notification.requestPermission();
}

export async function mostrar(titulo, cuerpo, tag, destino, posponible) {
    if (permiso() !== "granted") return;
    const opciones = { body: cuerpo, tag, icon: "icon-192.png" };

    // Los botones «10 min» y «1 hora» solo existen en las notificaciones del service worker (tanda E3).
    if (posponible) {
        const registro = await registroActivo();
        if (registro) {
            await registro.showNotification(titulo, {
                ...opciones,
                data: { destino: destino || "recordatorios", tag },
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

// Sin service worker registrado (o sin soporte) no se espera: «ready» no se resolvería nunca.
async function registroActivo() {
    if (!("serviceWorker" in navigator)) return null;
    return (await navigator.serviceWorker.getRegistration()) ?? null;
}

// El service worker avisa qué se tocó en la notificación: posponer o abrir.
export function escuchar(oyente) {
    if (!("serviceWorker" in navigator)) return;
    navigator.serviceWorker.addEventListener("message", e => {
        const m = e.data;
        if (!m || m.origen !== "acordate-notif") return;
        if (m.tipo === "posponer") oyente.invokeMethodAsync("Posponer", m.tag, m.minutos);
        else if (m.tipo === "abrir") { window.focus(); Blazor.navigateTo(m.destino); }
    });
}
