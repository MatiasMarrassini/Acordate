// Versión nueva de Acordate. El service worker nuevo se instala solo y queda esperando hasta que no quede ninguna pestaña
// de la versión vieja; con el navegador siempre abierto eso no pasa nunca. Se avisa a la app y, cuando el usuario toca
// «Actualizar», el service worker que espera toma el control y la página se recarga.
const CADA_HORA_MS = 60 * 60 * 1000;
let avisado = false;
let recargando = false;

export async function vigilar(dotnet) {
    if (!("serviceWorker" in navigator)) return;
    const registro = await navigator.serviceWorker.getRegistration();
    if (!registro) return;

    // Solo si esta página ya la maneja un service worker: en la primera visita, el que se instala no es una versión nueva.
    const avisar = () => {
        if (avisado || !registro.waiting || !navigator.serviceWorker.controller) return;
        avisado = true;
        dotnet.invokeMethodAsync("NuevaVersion");
    };
    avisar();
    registro.addEventListener("updatefound", () => {
        const nuevo = registro.installing;
        nuevo?.addEventListener("statechange", () => { if (nuevo.state === "installed") avisar(); });
    });

    // La pestaña puede quedar abierta días: cada hora y al volver a ella se pregunta si hay versión nueva.
    const buscar = () => registro.update().catch(() => { });
    setInterval(buscar, CADA_HORA_MS);
    document.addEventListener("visibilitychange", () => { if (document.visibilityState === "visible") buscar(); });
}

export async function actualizar() {
    const registro = await navigator.serviceWorker?.getRegistration();
    if (!registro?.waiting) { location.reload(); return; }
    navigator.serviceWorker.addEventListener("controllerchange", () => {
        if (recargando) return;
        recargando = true;
        location.reload();
    });
    registro.waiting.postMessage({ tipo: "actualizar" });
}
