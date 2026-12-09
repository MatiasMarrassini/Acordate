// Tema claro/oscuro de Acordate.
const consulta = window.matchMedia("(prefers-color-scheme: dark)");

export function aplicar(esOscuro) {
    document.documentElement.classList.toggle("tema-oscuro", esOscuro);
}

export function sistemaOscuro() {
    return consulta.matches;
}

export function suscribir(dotnetRef) {
    consulta.addEventListener("change", e => dotnetRef.invokeMethodAsync("SistemaCambio", e.matches));
}
