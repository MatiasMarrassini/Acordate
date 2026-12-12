// Campo «+ Etiqueta» dentro de un diálogo: Escape cierra solo el campo.
// MudBlazor escucha Escape en el navegador y cerraría el diálogo entero antes de que Blazor lo vea.
export function atraparEscape(campo, dotnet) {
    campo.addEventListener("keydown", e => {
        if (e.key !== "Escape") return;
        e.stopPropagation();
        e.preventDefault();
        dotnet.invokeMethodAsync("AlEscape");
    });
}
