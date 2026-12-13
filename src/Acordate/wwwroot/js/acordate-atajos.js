// Atajos de teclado (tanda A). Las teclas tienen que coincidir con Atajos.Lista en Services/Atajos.cs.
const teclas = new Set(["n", "N", "/", "1", "2", "3", "4", "5", "?"]);
let manejador = null;

function enCampo(destino) {
    if (!destino) return false;
    const tag = destino.tagName;
    return tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT" || destino.isContentEditable;
}

export function suscribir(dotnet) {
    desuscribir();
    manejador = e => {
        // Calendario con teclado (tanda D): flechas y espacio no scrollean la página.
        if (e.target?.matches?.("[data-grilla-dia], [data-chip-teclado]") && (e.key.startsWith("Arrow") || e.key === " ")) e.preventDefault();
        // Una tecla mantenida (repeat) no abre dos diálogos; con un menú desplegable abierto los atajos no actúan.
        if (e.ctrlKey || e.altKey || e.metaKey || e.isComposing || e.repeat) return;
        if (!teclas.has(e.key)) return;
        if (enCampo(e.target)) return;
        if (document.querySelector(".mud-dialog-container, .mud-popover-open")) return;
        e.preventDefault(); // así "/" no se escribe en el campo que se abre
        dotnet.invokeMethodAsync("AlPresionarAsync", {
            tecla: e.key, ctrl: false, alt: false, meta: false, enCampo: false, hayDialogo: false,
        });
    };
    document.addEventListener("keydown", manejador);
}

export function desuscribir() {
    if (manejador) document.removeEventListener("keydown", manejador);
    manejador = null;
}
