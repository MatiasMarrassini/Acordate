#!/usr/bin/env bash
# Arma el sitio publicado: la landing en la raíz y la app en app/.
# Uso: scripts/armar-sitio.sh <wwwroot publicado> <carpeta de salida> <base de la app, ej. /Acordate/app/>
set -euo pipefail

app="$1"; salida="$2"; base="$3"
raiz="$(cd "$(dirname "$0")/.." && pwd)"

rm -rf "$salida"
mkdir -p "$salida/app"
cp -R "$raiz/landing/." "$salida/"
cp -R "$app/." "$salida/app/"

indice="$salida/app/index.html"
if ! grep -q '<base href="/" />' "$indice"; then
  echo "No encontré <base href=\"/\" /> en $indice" >&2
  exit 1
fi
sed -i "s#<base href=\"/\" />#<base href=\"$base\" />#" "$indice"

# Política de seguridad de contenido: la app y cada página de la landing.
python3 "$raiz/scripts/agregar-csp.py" "$indice" app
for pagina in "$salida"/*.html; do
  python3 "$raiz/scripts/agregar-csp.py" "$pagina" landing
done

# El modo sin conexión verifica cada archivo con su hash: el de index.html cambió, hay que actualizarlo
# (si no, el service worker no se instala).
activos="$salida/app/service-worker-assets.js"
viejo=$(grep -B1 '"url": "index.html"' "$activos" | grep -o 'sha256-[^"]*' || true)
if [ -z "$viejo" ]; then
  echo "No encontré el hash de index.html en $activos" >&2
  exit 1
fi
nuevo="sha256-$(openssl dgst -sha256 -binary "$indice" | base64)"
sed -i "s#$viejo#$nuevo#" "$activos"

# Sin esto GitHub Pages ignora las carpetas que empiezan con _ (como _framework).
touch "$salida/.nojekyll"
echo "Sitio armado en $salida (app en ${base})"
