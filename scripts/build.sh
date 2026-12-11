#!/bin/zsh
# Compila Cheddar.app en build/ usando solo swiftc (sin Xcode project ni dependencias).
set -euo pipefail
cd "$(dirname "$0")/.."

APP="build/Cheddar.app"
CONFIG="${CONFIG:-release}"
ARCHS=(${=ARCHS:-arm64 x86_64})

rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" build/obj

FLAGS=(-parse-as-library -module-name Cheddar)
[[ "$CONFIG" == "release" ]] && FLAGS+=(-O) || FLAGS+=(-Onone -g)

BINS=()
for arch in $ARCHS; do
  out="build/obj/Cheddar-$arch"
  echo "→ Compilando ($arch, $CONFIG)"
  swiftc "${FLAGS[@]}" -target "$arch-apple-macos13.0" \
    -framework AppKit -framework IOKit -framework ServiceManagement \
    -framework SwiftUI -framework UserNotifications -framework Combine \
    Sources/Cheddar/**/*.swift -o "$out"
  BINS+=("$out")
done
lipo -create "${BINS[@]}" -output "$APP/Contents/MacOS/Cheddar"

cp Resources/Info.plist "$APP/Contents/Info.plist"
[[ -f Resources/AppIcon.icns ]] && cp Resources/AppIcon.icns "$APP/Contents/Resources/AppIcon.icns"
# Traducciones (en, es, pt-BR, zh-Hans).
for lproj in Resources/*.lproj(N); do
  cp -R "$lproj" "$APP/Contents/Resources/"
done

./scripts/sign.sh "$APP"
echo "✓ $APP"
