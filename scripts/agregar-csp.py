"""Agrega una política de seguridad de contenido (CSP) a una página HTML ya armada.

Uso: python3 scripts/agregar-csp.py <archivo.html> <app|landing>

Los scripts escritos dentro de la página (el importmap de Blazor, el registro del service worker,
los de 404.html) se permiten por su hash, que se calcula acá porque Blazor arma el importmap al publicar.
"""
import base64, hashlib, re, sys

POLITICAS = {
    # connect-src limita a dónde puede mandar datos la página: si algún día se colara código ajeno,
    # no podría mandar tus claves ni tus datos a otro sitio.
    "app": ("default-src 'self'; "
            "script-src 'self' 'wasm-unsafe-eval' https://accounts.google.com {hashes}; "
            "style-src 'self' 'unsafe-inline' https://accounts.google.com; "
            "img-src 'self' data: blob:; font-src 'self' data:; "
            "connect-src 'self' https://accounts.google.com https://www.googleapis.com "
            "https://generativelanguage.googleapis.com https://api.openai.com https://api.anthropic.com; "
            "frame-src https://accounts.google.com; worker-src 'self'; manifest-src 'self'; "
            "object-src 'none'; base-uri 'self'; form-action 'none'"),
    "landing": ("default-src 'self'; script-src 'self' {hashes}; style-src 'self' 'unsafe-inline'; "
                "img-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'none'"),
}

archivo, tipo = sys.argv[1], sys.argv[2]
html = open(archivo, encoding="utf-8").read()
if 'http-equiv="Content-Security-Policy"' in html:
    sys.exit(f"{archivo} ya tiene una CSP")
scripts = re.findall(r"<script(?![^>]*\bsrc=)[^>]*>(.*?)</script>", html, re.S)
hashes = " ".join("'sha256-" + base64.b64encode(hashlib.sha256(s.encode("utf-8")).digest()).decode() + "'"
                  for s in scripts if s.strip())
meta = f'<meta http-equiv="Content-Security-Policy" content="{POLITICAS[tipo].format(hashes=hashes)}" />'
charset = re.search(r"<meta charset=[^>]*>", html, re.I)
if not charset:
    sys.exit(f"No encontré <meta charset> en {archivo}")
html = html[:charset.end()] + "\n    " + meta + html[charset.end():]
open(archivo, "w", encoding="utf-8", newline="").write(html)
print(f"CSP ({tipo}) en {archivo}: {len(scripts)} script(s) en línea")
