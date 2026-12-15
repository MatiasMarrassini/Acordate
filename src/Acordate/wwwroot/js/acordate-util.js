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
