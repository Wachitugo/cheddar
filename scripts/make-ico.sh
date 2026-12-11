#!/bin/zsh
# Genera windows/Cheddar.Windows/Assets/Cheddar.ico (PNG embebidos 16…256 px) desde docs/images/app-icon.png.
set -e
cd "$(dirname "$0")/.."
SRC=docs/images/app-icon.png
OUT=windows/Cheddar.Windows/Assets/Cheddar.ico
TMP=$(mktemp -d)
for s in 16 20 24 32 40 48 64 128 256; do sips -z $s $s "$SRC" --out "$TMP/$s.png" >/dev/null; done
python3 - "$TMP" "$OUT" <<'PY'
import struct, sys, os
tmp, out = sys.argv[1], sys.argv[2]
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
data = [open(os.path.join(tmp, f"{s}.png"), "rb").read() for s in sizes]
header = struct.pack("<HHH", 0, 1, len(sizes))
offset = 6 + 16 * len(sizes)
entries = b""
for s, d in zip(sizes, data):
    entries += struct.pack("<BBBBHHII", s % 256, s % 256, 0, 0, 1, 32, len(d), offset)
    offset += len(d)
open(out, "wb").write(header + entries + b"".join(data))
PY
rm -rf "$TMP"
echo "✓ $OUT"
