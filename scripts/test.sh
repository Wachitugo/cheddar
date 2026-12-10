#!/bin/zsh
# Compila y ejecuta las pruebas de Tests/ junto con el código de la app (sin App.swift).
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p build
SOURCES=(${(f)"$(find Sources/Cheddar -name '*.swift' ! -name App.swift)"})
swiftc -parse-as-library -module-name CheddarTests \
  -framework AppKit -framework IOKit -framework ServiceManagement \
  -framework SwiftUI -framework UserNotifications -framework Combine \
  "${SOURCES[@]}" Tests/*.swift -o build/DriverTests
./build/DriverTests
