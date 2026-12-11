#!/bin/zsh
# Prints a version's CHANGELOG section (without its heading). Used by scripts/release-notes.sh.
# Usage: scripts/changelog-section.sh 1.2.0   (also accepts "v1.2.0")
set -euo pipefail
cd "$(dirname "$0")/.."
version="${1:?Usage: $0 <version>}"
version="${version#v}"
section=$(awk -v v="$version" '
  /^## \[/ { if (found) exit; if (index($0, "## [" v "]") == 1) { found = 1; next } }
  found && !/^\[[^]]+\]: / { print }
' CHANGELOG.md | sed -e '/./,$!d' | sed -e :a -e '/^\n*$/{$d;N;ba' -e '}')
if [[ -z "$section" ]]; then
  echo "No [$version] section in CHANGELOG.md" >&2
  exit 1
fi
print -r -- "$section"
