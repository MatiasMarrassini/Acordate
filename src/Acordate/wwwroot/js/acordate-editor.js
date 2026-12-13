// Editor de notas con formato (tanda B). Quill 2.0.3 está copiado en lib/quill (sin CDN: funciona sin conexión)
// y se carga recién la primera vez que se abre una nota. Los formatos tienen que coincidir con DocumentoNota.cs.
const formatos = ["header", "bold", "italic", "underline", "strike", "list", "link", "color", "image"];

// Tanda E4: 6 colores de texto (iguales a DocumentoNota.ColoresTexto) e imágenes achicadas.
const colores = ["#e53935", "#fb8c00", "#43a047", "#1e88e5", "#8e24aa", "#757575"];
const ladoMaximo = 1280;
const pesoMaximo = 400 * 1024;
const mensajePesada = "La imagen es muy pesada (más de 400 KB aun achicada). Probá con otra o recortala.";

const titulos = {
    "ql-header[value='1']": "Título", "ql-header[value='2']": "Subtítulo",
    "ql-bold": "Negrita (Ctrl+B)", "ql-italic": "Cursiva (Ctrl+I)", "ql-underline": "Subrayado (Ctrl+U)", "ql-strike": "Tachado",
    "ql-list[value='bullet']": "Viñetas", "ql-list[value='ordered']": "Lista numerada", "ql-list[value='check']": "Lista para tildar",
    "ql-link": "Enlace", "ql-clean": "Quitar formato", "ql-recordatorio": "Crear recordatorio con esta línea",
    "ql-color": "Color del texto", "ql-image": "Agregar imagen",
    "ql-ia": "Mejorar con IA",
};

const iconoRecordatorio = '<svg viewBox="0 0 24 24" width="18" height="18" fill="currentColor"><path d="M19 4h-1V2h-2v2H8V2H6v2H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V6a2 2 0 0 0-2-2Zm0 16H5V10h14v10Zm-8-8h2v3h3v2h-3v3h-2v-3H8v-2h3v-3Z"/></svg>';

const iconoIa = '<svg viewBox="0 0 24 24" width="18" height="18" fill="currentColor"><path d="M10 3l1.9 4.6L16.5 9.5l-4.6 1.9L10 16l-1.9-4.6L3.5 9.5l4.6-1.9L10 3Zm8 10l.95 2.05L21 16l-2.05.95L18 19l-.95-2.05L15 16l2.05-.95L18 13Zm-1-10l.7 1.3L19 5l-1.3.7L17 7l-.7-1.3L15 5l1.3-.7L17 3Z"/></svg>';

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

// Del documento al texto: getText no cuenta las imágenes. Devuelve el índice del documento después de avanzar
// «cuantos» caracteres de texto desde «desde» (las imágenes del medio cuentan 1 en el documento y 0 en el texto).
function avanzar(quill, desde, cuantos) {
    if (cuantos <= 0) return desde;
    let idx = desde;
    for (const op of quill.getContents(desde).ops) {
        if (typeof op.insert === "string") {
            if (cuantos <= op.insert.length) return idx + cuantos;
            cuantos -= op.insert.length;
            idx += op.insert.length;
        } else {
            idx += 1;
        }
    }
    return idx;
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

// Al pegar o soltar HTML, solo quedan las imágenes embebidas comunes (nunca de otra página);
// si pesan de más, se descartan como al elegirlas con el botón.
const imagenValida = /^data:image\/(jpeg|png|webp|gif);base64,/i;
// Un color pegado queda solo si es uno de los 6 de la app (el navegador lo da como rgb()); si no, se descarta.
function colorDeLaPaleta(valor) {
    if (typeof valor !== "string") return null;
    let hex = valor.trim().toLowerCase();
    const rgb = hex.match(/^rgba?\((\d+),\s*(\d+),\s*(\d+)/);
    if (rgb) hex = "#" + rgb.slice(1, 4).map(n => Number(n).toString(16).padStart(2, "0")).join("");
    return colores.includes(hex) ? hex : null;
}

function filtrarImagenesPegadas(quill) {
    const Delta = window.Quill.import("delta");
    quill.clipboard.addMatcher(Node.ELEMENT_NODE, (nodo, delta) => {
        for (const op of delta.ops) {
            if (!op.attributes || !("color" in op.attributes)) continue;
            const color = colorDeLaPaleta(op.attributes.color);
            if (color) op.attributes.color = color; else delete op.attributes.color;
        }
        return delta;
    });
    quill.clipboard.addMatcher("IMG", (nodo, delta) => {
        const src = nodo.getAttribute("src") || "";
        const base64 = src.length - src.indexOf(",") - 1;
        return imagenValida.test(src) && base64 * 3 / 4 <= pesoMaximo ? delta : new Delta();
    });
}

// Lo que se manda a la IA al tocar «Mejorar con IA»: lo seleccionado o, si no hay (o es solo espacios), toda la nota.
// El rango se achica a lo que tiene texto (sin espacios ni saltos en los bordes) y se guarda junto con ese texto,
// para poder comprobar al aplicar que la nota no cambió mientras la IA pensaba.
function textoParaIa(quill, elemento) {
    const sel = quill.getSelection(true);
    const total = quill.getLength() - 1;
    let rango = sel && sel.length > 0 ? { index: sel.index, length: sel.length } : null;
    if (rango && quill.getText(rango.index, rango.length).trim() === "") rango = null;
    const hay = rango !== null;
    if (!rango) rango = { index: 0, length: total };
    const crudo = quill.getText(rango.index, rango.length);
    const inicio = crudo.length - crudo.trimStart().length;
    const texto = crudo.trim();
    // Con imágenes en el medio, el rango del documento es más largo que el texto.
    const desde = avanzar(quill, rango.index, inicio);
    elemento.__selIa = { index: desde, length: avanzar(quill, desde, texto.length) - desde };
    elemento.__textoIa = texto;
    return [texto, hay];
}

// Achica la imagen a 1280 px de lado como JPEG. Devuelve el data: URL, o null si igual pesa demasiado.
function achicar(archivo) {
    return new Promise((ok, mal) => {
        const url = URL.createObjectURL(archivo);
        const img = new Image();
        img.onload = () => {
            URL.revokeObjectURL(url);
            const escala = Math.min(1, ladoMaximo / Math.max(img.width, img.height));
            const lienzo = document.createElement("canvas");
            lienzo.width = Math.round(img.width * escala);
            lienzo.height = Math.round(img.height * escala);
            const ctx = lienzo.getContext("2d");
            ctx.fillStyle = "#fff";   // las transparencias quedan blancas en JPEG
            ctx.fillRect(0, 0, lienzo.width, lienzo.height);
            ctx.drawImage(img, 0, 0, lienzo.width, lienzo.height);
            const datos = lienzo.toDataURL("image/jpeg", 0.85);
            // base64: 4 caracteres por cada 3 bytes.
            ok((datos.length - datos.indexOf(",") - 1) * 3 / 4 > pesoMaximo ? null : datos);
        };
        img.onerror = () => { URL.revokeObjectURL(url); mal(new Error("No se pudo leer la imagen")); };
        img.src = url;
    });
}

async function insertarImagenes(quill, dotnet, rango, archivos) {
    let indice = rango ? rango.index : quill.getLength() - 1;
    for (const archivo of archivos) {
        if (!archivo.type.startsWith("image/")) continue;
        let datos = null;
        try { datos = await achicar(archivo); } catch { datos = null; }
        if (!datos) { dotnet.invokeMethodAsync("AlAvisar", mensajePesada); continue; }
        quill.insertEmbed(indice, "image", datos, "user");
        indice++;
    }
    quill.setSelection(indice, 0, "silent");
}

function elegirImagen(quill, dotnet) {
    const entrada = document.createElement("input");
    entrada.type = "file";
    entrada.accept = "image/*";
    entrada.onchange = () => insertarImagenes(quill, dotnet, quill.getSelection(true), [...entrada.files]);
    entrada.click();
}

export async function crear(elemento, formato, dotnet, conIa) {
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
                    [{ color: colores }],
                    [{ list: "bullet" }, { list: "ordered" }, { list: "check" }],
                    ["link", "image", "clean"],
                    ["recordatorio"],
                    ...(conIa ? [["ia"]] : []),
                ],
                handlers: {
                    recordatorio: () => dotnet.invokeMethodAsync("AlCrearRecordatorio", lineaDelCursor(quill)),
                    ia: () => dotnet.invokeMethodAsync("AlMejorarConIa", ...textoParaIa(quill, elemento)),
                    image: () => elegirImagen(quill, dotnet),
                },
            },
            // Pegar o soltar imágenes: se achican igual que con el botón.
            uploader: {
                mimetypes: ["image/png", "image/jpeg", "image/webp", "image/gif"],
                handler: (rango, archivos) => insertarImagenes(quill, dotnet, rango, archivos),
            },
        },
    });
    filtrarImagenesPegadas(quill);
    const barra = quill.getModule("toolbar").container;
    barra.querySelector(".ql-recordatorio").innerHTML = iconoRecordatorio;
    const botonIa = barra.querySelector(".ql-ia");
    if (botonIa) botonIa.innerHTML = iconoIa;
    for (const [selector, titulo] of Object.entries(titulos)) {
        barra.querySelectorAll("." + selector).forEach(b => { b.title = titulo; b.setAttribute("aria-label", titulo); });
    }
    try { quill.setContents(JSON.parse(formato), "silent"); } catch { /* documento roto: arranca vacío */ }
    quill.on("text-change", () =>
        dotnet.invokeMethodAsync("AlCambiar", JSON.stringify(quill.getContents()), quill.getText()));
    elemento.__quill = quill;
    elemento.__barra = barra;
}

// Aplica el resultado de la IA. «reemplazar» cambia lo seleccionado (o toda la nota); «insertar» lo agrega
// en una línea nueva después de la línea donde termina la selección (o al final). Entra como texto plano;
// «Pasar a lista» entra como viñetas.
export function aplicarIa(elemento, texto, modo, comoLista) {
    const quill = elemento?.__quill;
    if (!quill) return false;
    const Delta = window.Quill.import("delta");
    const total = quill.getLength() - 1;   // sin el salto final de Quill
    const sel = elemento.__selIa;
    elemento.__selIa = null;
    // La nota cambió desde que se pidió: no se aplica (podría pisar otro texto).
    if (!sel || quill.getText(sel.index, sel.length) !== elemento.__textoIa) return false;
    const lineas = texto.split("\n").map(l => l.trim()).filter(l => l !== "");
    const bloque = comoLista ? { list: "bullet", header: false } : { list: false, header: false };

    if (modo === "reemplazar") {
        let d = new Delta().retain(sel.index).delete(sel.length);
        const empiezaLinea = sel.index === 0 || quill.getText(sel.index - 1, 1) === "\n";
        if (!comoLista) {
            quill.updateContents(d.insert(texto), "user");
            return true;
        }
        if (!empiezaLinea) d = d.insert("\n");
        // Si la selección llegaba al final de la línea, el último ítem usa ese mismo salto (sin dejar una línea vacía).
        const terminaLinea = quill.getText(sel.index + sel.length, 1) === "\n";
        lineas.forEach((l, i) => {
            d = d.insert(l);
            if (i < lineas.length - 1 || !terminaLinea) d = d.insert("\n", { list: "bullet" });
        });
        quill.updateContents(d, "user");
        if (terminaLinea && lineas.length > 0) {
            const fin = sel.index + (empiezaLinea ? 0 : 1) + lineas.join("\n").length;
            quill.formatLine(fin, 0, "list", "bullet", "user");
        }
        return true;
    }

    // Insertar: la línea donde termina la selección no se parte ni pierde su formato.
    const [linea] = quill.getLine(sel.index + Math.max(sel.length - 1, 0));
    const inicio = linea ? quill.getIndex(linea) : 0;
    const finLinea = linea ? inicio + linea.length() - 1 : total;
    const contenido = comoLista ? lineas.join("\n") : texto;
    if (finLinea < total) {
        // Hay más líneas: se inserta al principio de la siguiente, con su propio salto.
        const pos = finLinea + 1;
        quill.insertText(pos, contenido + "\n", "user");
        quill.formatLine(pos, contenido.length, bloque, "user");
    } else {
        // Última línea: insertText parte el bloque conservando su formato; después se ajusta lo nuevo.
        quill.insertText(total, "\n" + contenido, "user");
        quill.formatLine(total + 1, contenido.length, bloque, "user");
    }
    return true;
}

// La descripción de un recordatorio (tanda E4): mismo formato de texto, sin imágenes ni botones de notas.
export async function crearTexto(elemento, formato, dotnet) {
    await cargarQuill();
    arreglarEnlaces();
    if (!elemento.isConnected || elemento.__quill) return false;
    const quill = new window.Quill(elemento, {
        theme: "snow",
        formats: ["header", "bold", "italic", "underline", "strike", "list", "link", "color"],
        placeholder: "Agregá detalles…",
        modules: {
            toolbar: [
                ["bold", "italic", "underline", "strike"],
                [{ color: colores }],
                [{ list: "bullet" }, { list: "check" }],
                ["link", "clean"],
            ],
            uploader: { mimetypes: [] },
        },
    });
    filtrarImagenesPegadas(quill);
    const barra = quill.getModule("toolbar").container;
    for (const [selector, titulo] of Object.entries(titulos)) {
        barra.querySelectorAll("." + selector).forEach(b => { b.title = titulo; b.setAttribute("aria-label", titulo); });
    }
    try { quill.setContents(JSON.parse(formato), "silent"); } catch { /* documento roto: arranca vacío */ }
    quill.on("text-change", () =>
        dotnet.invokeMethodAsync("AlCambiar", JSON.stringify(quill.getContents()), quill.getText()));
    elemento.__quill = quill;
    elemento.__barra = barra;
    return true;
}

export function destruir(elemento) {
    if (!elemento) return;
    elemento.__quill?.off("text-change");
    elemento.__barra?.remove();
    elemento.__quill = null;
    elemento.__barra = null;
}
