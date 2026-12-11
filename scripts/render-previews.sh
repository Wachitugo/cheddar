#!/bin/zsh
# Compila y ejecuta el renderizador de previews → docs/images/*.png
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p build docs/images
SOURCES=(${(f)"$(find Sources/Cheddar -name '*.swift' ! -name App.swift)"})
swiftc -parse-as-library -module-name CheddarPreviews \
  -framework AppKit -framework IOKit -framework ServiceManagement \
  -framework SwiftUI -framework UserNotifications -framework Combine \
  "${SOURCES[@]}" scripts/previews/RenderPreviews.swift -o build/RenderPreviews
./build/RenderPreviews docs/images
[ "${SKIP_SPLASH:-}" = 1 ] || ./scripts/render-splash.sh
