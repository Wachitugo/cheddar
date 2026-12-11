#!/bin/zsh
# Builds the GitHub release body for a version:
#   1. the English section of CHANGELOG.md (scripts/changelog-section.sh),
#   2. a collapsible Spanish summary from docs/release-notes/<version>.es.md, if it exists,
#   3. a "Full Changelog" compare link against the previous version in the CHANGELOG.
# Usage: scripts/release-notes.sh 1.2.0   (also accepts "v1.2.0")
set -euo pipefail
cd "$(dirname "$0")/.."
version="${1:?Usage: $0 <version>}"
version="${version#v}"
repo="https://github.com/Wachitugo/cheddar"

./scripts/changelog-section.sh "$version"

spanish="docs/release-notes/$version.es.md"
if [[ -f "$spanish" ]]; then
  print ""
  print "<details><summary>🇪🇸 Español</summary>"
  print ""
  print -r -- "$(<"$spanish")"
  print ""
  print "</details>"
fi

# Previous version = the next "## [x.y.z]" heading after this one in the CHANGELOG.
previous=$(awk -v v="$version" '
  /^## \[[0-9]/ { gsub(/^## \[|\].*$/, ""); if (found) { print; exit } if ($0 == v) found = 1 }
' CHANGELOG.md)
print ""
if [[ -n "$previous" ]]; then
  print "**Full Changelog**: $repo/compare/v$previous...v$version"
else
  print "**Full Changelog**: $repo/commits/v$version"
fi
