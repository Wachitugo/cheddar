#!/bin/zsh
# Crea dist/Cheddar.dmg: Cheddar.app + acceso directo a /Applications, con fondo y
# posiciones de íconos. Si Finder/AppleScript no está disponible (p. ej. en CI), se omite
# el diseño de la ventana pero el DMG funciona igual. DMG_LAYOUT=0 lo omite a propósito.
set -euo pipefail
cd "$(dirname "$0")/.."

APP=build/Cheddar.app
OUT=dist/Cheddar.dmg
VOLUME=Cheddar
WORK=build/dmg
[[ -d $APP ]] || { echo "Falta $APP: ejecuta make build" >&2; exit 1; }

rm -rf "$WORK"; mkdir -p "$WORK/stage/.background" dist
codesign --force --deep --sign - "$APP" >/dev/null 2>&1
ditto "$APP" "$WORK/stage/Cheddar.app"
ln -s /Applications "$WORK/stage/Applications"

# Fondo (@1x + @2x en un solo TIFF).
swiftc -O scripts/make-dmg-background.swift -o "$WORK/make-bg" -framework AppKit 2>/dev/null
"$WORK/make-bg" "$WORK" >/dev/null
tiffutil -cathidpicheck "$WORK/background.png" "$WORK/background@2x.png" -out "$WORK/stage/.background/background.tiff" >/dev/null 2>&1

hdiutil create -quiet -ov -volname "$VOLUME" -srcfolder "$WORK/stage" -fs HFS+ -format UDRW "$WORK/rw.dmg"

if [[ "${DMG_LAYOUT:-1}" != 0 ]]; then
  MOUNT=$(mktemp -d /tmp/cheddar-dmg.XXXXXX)
  hdiutil attach -quiet -readwrite -noverify -noautoopen -mountpoint "$MOUNT" "$WORK/rw.dmg"
  cat > "$WORK/layout.applescript" <<OSA
tell application "Finder"
  set d to (POSIX file "$MOUNT" as alias)
  open d
  set w to container window of d
  set current view of w to icon view
  set toolbar visible of w to false
  set statusbar visible of w to false
  set bounds of w to {200, 120, 860, 542}
  set o to icon view options of w
  set arrangement of o to not arranged
  set icon size of o to 128
  set text size of o to 13
  set background picture of o to file ".background:background.tiff" of d
  set position of item "Cheddar.app" of d to {165, 200}
  set position of item "Applications" of d to {495, 200}
  update d without registering applications
  delay 1
  close w
end tell
OSA
  # Watchdog: si Finder no responde (sin permisos de automatización), seguir sin diseño.
  osascript "$WORK/layout.applescript" >/dev/null 2>&1 &
  OSA_PID=$!
  for _ in {1..30}; do kill -0 $OSA_PID 2>/dev/null || break; sleep 1; done
  if kill -0 $OSA_PID 2>/dev/null; then
    kill $OSA_PID 2>/dev/null || true
    echo "⚠︎ Finder no respondió: DMG sin diseño de ventana"
  elif wait $OSA_PID; then
    echo "✓ diseño de la ventana aplicado"
  else
    echo "⚠︎ AppleScript falló: DMG sin diseño de ventana"
  fi
  rm -rf "$MOUNT/.fseventsd"
  sync
  hdiutil detach -quiet "$MOUNT" || hdiutil detach -quiet -force "$MOUNT"
  rmdir "$MOUNT" 2>/dev/null || true
fi

rm -f "$OUT"
hdiutil convert -quiet "$WORK/rw.dmg" -format UDZO -imagekey zlib-level=9 -o "$OUT"
rm -rf "$WORK"
echo "✓ $OUT ($(du -h "$OUT" | cut -f1 | xargs))"
