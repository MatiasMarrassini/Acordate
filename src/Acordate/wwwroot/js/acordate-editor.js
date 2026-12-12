// Editor de notas con formato (tanda B). Quill 2.0.3 está copiado en lib/quill (sin CDN: funciona sin conexión)
// y se carga recién la primera vez que se abre una nota. Los formatos tienen que coincidir con DocumentoNota.cs.
const formatos = ["header", "bold", "italic", "underline", "strike", "list", "link"];

const titulos = {
    "ql-header[value='1']": "Título", "ql-header[value='2']": "Subtítulo",
    "ql-bold": "Negrita (Ctrl+B)", "ql-italic": "Cursiva (Ctrl+I)", "ql-underline": "Subrayado (Ctrl+U)", "ql-strike": "Tachado",
    "ql-list[value='bullet']": "Viñetas", "ql-list[value='ordered']": "Lista numerada", "ql-list[value='check']": "Lista para tildar",
    "ql-link": "Enlace", "ql-clean": "Quitar formato", "ql-recordatorio": "Crear recordatorio con esta línea",
};

const iconoRecordatorio = '<svg viewBox="0 0 24 24" width="18" height="18" fill="currentColor"><path d="M19 4h-1V2h-2v2H8V2H6v2H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V6a2 2 0 0 0-2-2Zm0 16H5V10h14v10Zm-8-8h2v3h3v2h-3v3h-2v-3H8v-2h3v-3Z"/></svg>';

let carga = null;

function cargarQuill() {
    if (window.Quill) return Promise.resolve();
    if (carga) return carga;
    const css = document.createElement("link");
    css.rel = "stylesheet";
    css.href = "lib/quill/quill.snow.css";
    document.head.appendChild(css);
    carga = new Promise((ok, mal) => {
        const s = document.createElement("script");
        s.src = "lib/quill/quill.js";
        s.onload = () => ok();
        s.onerror = () => { carga = null; mal(new Error("No se pudo cargar el editor")); };
        document.head.appendChild(s);
    });
    return carga;
}

function lineaDelCursor(quill) {
    const sel = quill.getSelection(true);
    const [linea] = quill.getLine(sel ? sel.index : 0);
    if (!linea) return "";
    return quill.getText(quill.getIndex(linea), linea.length()).replace(/\n$/, "");
}

let enlacesArreglados = false;

// La barra de Quill guarda «google.com» tal cual, que sería un enlace relativo dentro de la app: se completa con https://.
function arreglarEnlaces() {
    if (enlacesArreglados) return;
    enlacesArreglados = true;
    const Link = window.Quill.import("formats/link");
    const original = Link.sanitize;
    Link.sanitize = url => original.call(Link, /^[a-z][a-z0-9+.-]*:/i.test(url) || url.startsWith("/") || url.startsWith("#") ? url : "https://" + url);
}

export async function crear(elemento, formato, dotnet) {
    await cargarQuill();
    arreglarEnlaces();
    if (!elemento.isConnected || elemento.__quill) return;
    const quill = new window.Quill(elemento, {
        theme: "snow",
        formats: formatos,
        placeholder: "Escribí una nota…",
        modules: {
            toolbar: {
                container: [
                    [{ header: 1 }, { header: 2 }],
                    ["bold", "italic", "underline", "strike"],
                    [{ list: "bullet" }, { list: "ordered" }, { list: "check" }],
                    ["link", "clean"],
                    ["recordatorio"],
                ],
                handlers: { recordatorio: () => dotnet.invokeMethodAsync("AlCrearRecordatorio", lineaDelCursor(quill)) },
            },
        },
    });
    const barra = quill.getModule("toolbar").container;
    barra.querySelector(".ql-recordatorio").innerHTML = iconoRecordatorio;
    for (const [selector, titulo] of Object.entries(titulos)) {
        barra.querySelectorAll("." + selector).forEach(b => { b.title = titulo; b.setAttribute("aria-label", titulo); });
    }
    try { quill.setContents(JSON.parse(formato), "silent"); } catch { /* documento roto: arranca vacío */ }
    quill.on("text-change", () =>
        dotnet.invokeMethodAsync("AlCambiar", JSON.stringify(quill.getContents()), quill.getText()));
    elemento.__quill = quill;
    elemento.__barra = barra;
}

export function destruir(elemento) {
    if (!elemento) return;
    elemento.__quill?.off("text-change");
    elemento.__barra?.remove();
    elemento.__quill = null;
    elemento.__barra = null;
}
