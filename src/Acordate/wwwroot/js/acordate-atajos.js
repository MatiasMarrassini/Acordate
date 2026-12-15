// Atajos de teclado (tanda A). Las teclas tienen que coincidir con Atajos.Lista en Services/Atajos.cs.
const teclas = new Set(["n", "N", "/", "1", "2", "3", "4", "5", "6", "7", "8", "9", "?"]);
let manejador = null;

function enCampo(destino) {
    if (!destino) return false;
    const tag = destino.tagName;
    return tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT" || destino.isContentEditable;
}

// Flechas en una opción de un grupo (role=radio dentro de role=radiogroup): elige la anterior o la siguiente.
function moverEnGrupo(e) {
    if (!e.key.startsWith("Arrow") || e.ctrlKey || e.altKey || e.metaKey) return false;
    const radio = e.target?.closest?.("[role=radio]");
    const grupo = radio?.closest("[role=radiogroup]");
    if (!grupo) return false;
    const opciones = [...grupo.querySelectorAll("[role=radio]")].filter(o => !o.disabled && grupo === o.closest("[role=radiogroup]"));
    const i = opciones.indexOf(radio);
    if (i < 0 || opciones.length < 2) return false;
    e.preventDefault();
    const paso = e.key === "ArrowRight" || e.key === "ArrowDown" ? 1 : -1;
    const otra = opciones[(i + paso + opciones.length) % opciones.length];
    otra.focus();
    otra.click();
    return true;
}

export function suscribir(dotnet) {
    desuscribir();
    manejador = e => {
        if (moverEnGrupo(e)) return;
        // Calendario con teclado (tanda D): flechas y espacio no scrollean la página.
        if (e.target?.matches?.("[data-grilla-dia], [data-chip-teclado]") && (e.key.startsWith("Arrow") || e.key === " ")) e.preventDefault();
        // Una tecla mantenida (repeat) no abre dos diálogos; con un menú desplegable abierto los atajos no actúan.
        if (e.ctrlKey || e.altKey || e.metaKey || e.isComposing || e.repeat) return;
        if (!teclas.has(e.key)) return;
        if (enCampo(e.target)) return;
        if (document.querySelector(".mud-dialog-container, .mud-popover-open, .filtro-etiquetas .panel, .hoja-mas")) return;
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
