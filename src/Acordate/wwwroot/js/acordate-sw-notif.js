// Lo que pasa al tocar una notificación de Acordate o uno de sus botones (tanda E3, punto 18).
// Lo importan los dos service workers (desarrollo y publicado).
self.addEventListener("notificationclick", event => {
    const n = event.notification;
    const datos = n.data || {};
    n.close();
    const minutos = event.action === "p10" ? 10 : event.action === "p60" ? 60 : 0;

    event.waitUntil((async () => {
        const ventanas = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
        const app = ventanas[0];
        if (minutos > 0) {
            // Posponer no necesita traer la app al frente.
            if (app) app.postMessage({ origen: "acordate-notif", tipo: "posponer", tag: datos.tag, minutos, datos: datos.datos });
            return;
        }
        const destino = datos.destino || "recordatorios";
        if (app) {
            await app.focus();
            app.postMessage({ origen: "acordate-notif", tipo: "abrir", destino });
        } else {
            await self.clients.openWindow(new URL(destino, self.registration.scope).href);
        }
    })());
});
