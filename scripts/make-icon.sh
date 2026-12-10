#!/bin/zsh
# Regenera Resources/AppIcon.icns a partir de scripts/make-icon.swift.
set -euo pipefail
cd "$(dirname "$0")/.."
ICONSET="build/AppIcon.iconset"
rm -rf "$ICONSET"
swift scripts/make-icon.swift "$ICONSET"
iconutil -c icns "$ICONSET" -o Resources/AppIcon.icns
cp "$ICONSET/icon_256x256@2x.png" docs/images/app-icon.png
echo "✓ Resources/AppIcon.icns"
