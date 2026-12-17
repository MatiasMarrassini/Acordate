// Ordenar arrastrando (SortableJS, que se baja recién acá). Blazor dibuja la lista: al soltar se deshace el movimiento
// en el DOM y se le avisa a Blazor, que la vuelve a dibujar en el orden nuevo.
let cargando = null;

function cargarSortable() {
    if (window.Sortable) return Promise.resolve();
    cargando ??= new Promise((ok, error) => {
        const s = document.createElement("script");
        s.src = "lib/sortable/Sortable.min.js";
        s.onload = () => ok();
        s.onerror = () => { cargando = null; error(new Error("No se pudo cargar Sortable")); };
        document.head.appendChild(s);
    });
    return cargando;
}

// Las flechas sobre el asa mueven la fila (lo hace Blazor); acá solo se evita que además scrolleen la página.
function teclas(e) {
    if ((e.key === "ArrowUp" || e.key === "ArrowDown") && e.target.closest(".asa")) e.preventDefault();
}

export async function activar(lista, dotnet) {
    if (!lista || lista._ordenable) return;
    lista.addEventListener("keydown", teclas);
    await cargarSortable();
    lista._ordenable = window.Sortable.create(lista, {
        handle: ".asa",
        draggable: ".movible",
        animation: 150,
        ghostClass: "fantasma",
        fallbackOnBody: true,
        // Nada va antes de una fila fija (Inicio).
        onMove: e => !(e.related.classList.contains("fija") && !e.willInsertAfter),
        onEnd: e => {
            const { item, from, oldIndex, oldDraggableIndex, newDraggableIndex } = e;
            from.removeChild(item);
            from.insertBefore(item, from.children[oldIndex] ?? null);
            if (oldDraggableIndex !== newDraggableIndex)
                dotnet.invokeMethodAsync("MovidoAsync", oldDraggableIndex, newDraggableIndex);
        },
    });
}

export function desactivar(lista) {
    if (!lista) return;
    lista.removeEventListener("keydown", teclas);
    lista._ordenable?.destroy();
    lista._ordenable = null;
}

export function enfocar(lista, selector) {
    lista?.querySelector(selector)?.focus();
}
