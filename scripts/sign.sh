#!/bin/zsh
# Firma Cheddar.app con una identidad estable si está disponible; si no, ad-hoc.
#
# Con una identidad estable (p. ej. el certificado autofirmado "Cheddar Self-Signed" de
# scripts/make-signing-cert.sh) la firma no cambia entre versiones, así que macOS conserva los
# permisos de Privacidad (Monitoreo de entrada, Accesibilidad) al actualizar. Con firma ad-hoc,
# cada compilación es una "app distinta" para macOS y los permisos se pierden.
#
# Uso: scripts/sign.sh <ruta/Cheddar.app>
# Variables: CODESIGN_IDENTITY (nombre o hash; "-" fuerza ad-hoc). Si no se define, se usa
# "Cheddar Self-Signed" cuando existe en el llavero.
set -euo pipefail
APP="${1:?ruta del .app}"
IDENTITY="${CODESIGN_IDENTITY:-}"
if [[ -z "$IDENTITY" ]] && security find-identity -p codesigning 2>/dev/null | grep -q '"Cheddar Self-Signed"'; then
  IDENTITY="Cheddar Self-Signed"
fi
IDENTITY="${IDENTITY:--}"
codesign --force --deep --sign "$IDENTITY" --timestamp=none "$APP"
if [[ "$IDENTITY" == "-" ]]; then
  echo "  firma: ad-hoc (los permisos de macOS no se conservan entre compilaciones)"
else
  echo "  firma: $IDENTITY"
fi
