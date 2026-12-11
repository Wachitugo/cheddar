#!/bin/zsh
# Genera un certificado de firma de código AUTOFIRMADO ("Cheddar Self-Signed") para que la app
# tenga siempre la misma firma y macOS conserve los permisos de Privacidad entre versiones.
#
# No sustituye a un Developer ID de Apple: Gatekeeper seguirá pidiendo "Abrir" la primera vez.
# Solo hace que la identidad de la app sea estable.
#
# Uso:
#   scripts/make-signing-cert.sh            # crea cheddar-signing.p12 en ./signing/ (no se commitea)
#
# Después, para la CI (GitHub Actions):
#   gh secret set MACOS_CERT_P12 < signing/cheddar-signing.p12.base64
#   gh secret set MACOS_CERT_PASSWORD --body "<la contraseña que se muestra al final>"
#
# Y para firmar en local con la misma identidad:
#   security import signing/cheddar-signing.p12 -k ~/Library/Keychains/login.keychain-db \
#     -P "<contraseña>" -T /usr/bin/codesign
#   make build    # scripts/sign.sh detecta "Cheddar Self-Signed" automáticamente
#
# Guarda el .p12 y la contraseña en un lugar seguro: si se pierden, la siguiente versión tendrá
# otra firma y los usuarios tendrán que volver a conceder los permisos una vez.
set -euo pipefail
cd "$(dirname "$0")/.."
OUT=signing
mkdir -p "$OUT"
[[ -f "$OUT/cheddar-signing.p12" ]] && { echo "Ya existe $OUT/cheddar-signing.p12; bórralo si quieres uno nuevo."; exit 1; }

PASS="$(openssl rand -base64 24)"
cat > "$OUT/openssl.cnf" <<CNF
[req]
distinguished_name = dn
x509_extensions = ext
prompt = no
[dn]
CN = Cheddar Self-Signed
O = Wachitugo
[ext]
basicConstraints = critical,CA:false
keyUsage = critical,digitalSignature
extendedKeyUsage = critical,codeSigning
subjectKeyIdentifier = hash
CNF

openssl req -x509 -newkey rsa:2048 -sha256 -days 3650 -nodes \
  -keyout "$OUT/cheddar-signing.key" -out "$OUT/cheddar-signing.crt" -config "$OUT/openssl.cnf"
# -legacy: el llavero de macOS no importa los .p12 con el cifrado por defecto de OpenSSL 3.
LEGACY=()
openssl pkcs12 -help 2>&1 | grep -q -- '-legacy' && LEGACY=(-legacy)
openssl pkcs12 -export "${LEGACY[@]}" -name "Cheddar Self-Signed" \
  -inkey "$OUT/cheddar-signing.key" -in "$OUT/cheddar-signing.crt" \
  -out "$OUT/cheddar-signing.p12" -passout "pass:$PASS"
base64 -i "$OUT/cheddar-signing.p12" > "$OUT/cheddar-signing.p12.base64"
rm -f "$OUT/cheddar-signing.key" "$OUT/openssl.cnf"

echo
echo "✓ Certificado creado en $OUT/ (está en .gitignore; NO lo subas al repo)"
echo "  Contraseña del .p12: $PASS"
echo
echo "Para la CI:"
echo "  gh secret set MACOS_CERT_P12 < $OUT/cheddar-signing.p12.base64"
echo "  gh secret set MACOS_CERT_PASSWORD --body '$PASS'"
