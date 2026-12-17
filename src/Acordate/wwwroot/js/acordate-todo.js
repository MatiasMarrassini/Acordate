// To do de hoy: avisa a las otras pestañas de Acordate cuando cambia, y recarga al volver a esta pestaña.
const canal = "BroadcastChannel" in self ? new BroadcastChannel("acordate-todo") : null;
let escuchando = false;

export function escuchar(dotnet) {
    if (escuchando) return;
    escuchando = true;
    const recargar = () => dotnet.invokeMethodAsync("CambioAfuera").catch(() => { });
    if (canal) canal.onmessage = recargar;
    document.addEventListener("visibilitychange", () => { if (document.visibilityState === "visible") recargar(); });
}

export function avisar() {
    canal?.postMessage(1);
}
