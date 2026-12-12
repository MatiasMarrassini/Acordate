// Acceso a IndexedDB para Acordate. Base "acordate", versión 2 (v2 suma "eventos": caché de Google).
const NOMBRE_DB = "acordate";
const VERSION_DB = 2;
const CLAVE_CONFIG = "app";

let dbPromise = null;

function abrir() {
    if (!dbPromise) {
        dbPromise = new Promise((resolve, reject) => {
            const req = indexedDB.open(NOMBRE_DB, VERSION_DB);
            req.onupgradeneeded = () => {
                const db = req.result;
                if (!db.objectStoreNames.contains("recordatorios")) db.createObjectStore("recordatorios", { keyPath: "id" });
                if (!db.objectStoreNames.contains("notas")) db.createObjectStore("notas", { keyPath: "id" });
                if (!db.objectStoreNames.contains("config")) db.createObjectStore("config");
                if (!db.objectStoreNames.contains("eventos")) db.createObjectStore("eventos", { keyPath: "id" });
            };
            req.onblocked = () => {
                dbPromise = null;
                reject(new Error("La base está abierta en otra pestaña con una versión vieja. Cerrala y recargá."));
            };
            req.onsuccess = () => {
                const db = req.result;
                // Si otra pestaña necesita actualizar la base, se cierra esta conexión para no bloquearla.
                db.onversionchange = () => { db.close(); dbPromise = null; };
                resolve(db);
            };
            req.onerror = () => { dbPromise = null; reject(req.error); };
        });
    }
    return dbPromise;
}

function promesa(req) {
    return new Promise((resolve, reject) => {
        req.onsuccess = () => resolve(req.result);
        req.onerror = () => reject(req.error);
    });
}

function fin(tx) {
    return new Promise((resolve, reject) => {
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
        tx.onabort = () => reject(tx.error);
    });
}

export async function getAll(store) {
    const db = await abrir();
    return promesa(db.transaction(store).objectStore(store).getAll());
}

export async function get(store, id) {
    const db = await abrir();
    const r = await promesa(db.transaction(store).objectStore(store).get(id));
    return r ?? null;
}

export async function put(store, obj) {
    const db = await abrir();
    const tx = db.transaction(store, "readwrite");
    tx.objectStore(store).put(obj);
    await fin(tx);
}

export async function remove(store, id) {
    const db = await abrir();
    const tx = db.transaction(store, "readwrite");
    tx.objectStore(store).delete(id);
    await fin(tx);
}

// Reemplaza todo el store en una sola transacción: si algo falla, se aborta y el store queda como estaba.
export async function replaceAll(store, arr) {
    const db = await abrir();
    const tx = db.transaction(store, "readwrite");
    const terminado = fin(tx);
    try {
        const os = tx.objectStore(store);
        os.clear();
        for (const obj of arr) os.put(obj);
    } catch (e) {
        tx.abort();
        terminado.catch(() => { });
        throw e;
    }
    await terminado;
}

export async function getConfig() {
    const db = await abrir();
    const r = await promesa(db.transaction("config").objectStore("config").get(CLAVE_CONFIG));
    return r ?? null;
}

export async function putConfig(obj) {
    const db = await abrir();
    const tx = db.transaction("config", "readwrite");
    tx.objectStore("config").put(obj, CLAVE_CONFIG);
    await fin(tx);
}

// Otros estados de la app (por ejemplo, los avisos ya enviados), guardados en el store "config" con su propia clave.
export async function getEstado(clave) {
    const db = await abrir();
    const r = await promesa(db.transaction("config").objectStore("config").get(clave));
    return r ?? null;
}

export async function deleteEstado(clave) {
    const db = await abrir();
    const tx = db.transaction("config", "readwrite");
    tx.objectStore("config").delete(clave);
    await fin(tx);
}

export async function putEstado(clave, obj) {
    const db = await abrir();
    const tx = db.transaction("config", "readwrite");
    tx.objectStore("config").put(obj, clave);
    await fin(tx);
}
