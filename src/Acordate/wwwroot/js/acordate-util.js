// Utilidades varias de Acordate.
export function descargarArchivo(nombre, contenido, tipo = "application/json") {
    const blob = new Blob([contenido], { type: tipo });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = nombre;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
}

// Sincronización con Drive: avisa cuando la pestaña o la ventana de Acordate vuelve a estar a la vista.
export function escucharVisibilidad(dotnet) {
    document.addEventListener("visibilitychange", () => {
        if (document.visibilityState === "visible") dotnet.invokeMethodAsync("AlVolver");
    });
}

// «Ayuda y comentarios»: el navegador va al final del mail de un problema, y las direcciones se pueden copiar.
export function infoNavegador() {
    return navigator.userAgent;
}

export function copiarTexto(texto) {
    return navigator.clipboard.writeText(texto);
}

// Calendario (tanda F3): avisa cuando el final de los meses se acerca a la vista, para cargar más.
export function observarFinal(elemento, dotnet) {
    if (!elemento || !("IntersectionObserver" in window)) return;
    elemento._acordateObservador?.disconnect();   // nunca dos observando el mismo final
    const o = new IntersectionObserver(entradas => {
        if (!entradas.some(e => e.isIntersecting)) return;
        o.disconnect();
        dotnet.invokeMethodAsync("CargarMas").catch(() => { /* la página ya no está */ });
    }, { rootMargin: "300px" });
    elemento._acordateObservador = o;
    o.observe(elemento);
}

// ¿La pantalla es de celular? Devuelve el valor actual y avisa a .NET cada vez que cruza el ancho.
export function observarAncho(dotnet, px) {
    const consulta = window.matchMedia(`(max-width: ${px}px)`);
    let ultimo = consulta.matches;
    // "change" alcanza en los navegadores; "resize" cubre los que no lo disparan. Solo se avisa si cruzó el ancho.
    const revisar = () => {
        if (consulta.matches === ultimo) return;
        ultimo = consulta.matches;
        dotnet.invokeMethodAsync("AlCambiarAncho", ultimo);
    };
    consulta.addEventListener("change", revisar);
    window.addEventListener("resize", revisar);
    // El alto que de verdad se ve (sin el teclado del teléfono): lo usan los diálogos a pantalla completa.
    const vv = window.visualViewport;
    if (vv) {
        const alto = () => document.documentElement.style.setProperty("--alto-visible", `${vv.height}px`);
        vv.addEventListener("resize", alto);
        alto();
    }
    return ultimo;
}
