#!/bin/zsh
# Compila y ejecuta el renderizador de la animación de inicio → docs/images/splash.gif
# Opcional: un segundo argumento guarda cada frame en PNG para revisarlo.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p build docs/images
SOURCES=(${(f)"$(find Sources/Cheddar -name '*.swift' ! -name App.swift)"})
swiftc -parse-as-library -module-name CheddarSplashPreview \
  -framework AppKit -framework IOKit -framework ServiceManagement \
  -framework SwiftUI -framework UserNotifications -framework Combine \
  "${SOURCES[@]}" scripts/previews/RenderSplash.swift -o build/RenderSplash
./build/RenderSplash "${1:-docs/images/splash.gif}" ${2:+"$2"}
