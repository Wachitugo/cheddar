#!/bin/zsh
# Imprime la sección del CHANGELOG de una versión (sin su título), para el cuerpo del release.
# Uso: scripts/changelog-section.sh 1.2.0   (acepta también "v1.2.0")
set -euo pipefail
cd "$(dirname "$0")/.."
version="${1:?Uso: $0 <versión>}"
version="${version#v}"
section=$(awk -v v="$version" '
  /^## \[/ { if (found) exit; if (index($0, "## [" v "]") == 1) { found = 1; next } }
  found && !/^\[[^]]+\]: / { print }
' CHANGELOG.md | sed -e '/./,$!d' | sed -e :a -e '/^\n*$/{$d;N;ba' -e '}')
if [[ -z "$section" ]]; then
  echo "No hay una sección [$version] en CHANGELOG.md" >&2
  exit 1
fi
print -r -- "$section"
