#!/bin/zsh
# Plan B: build and publish the macOS assets of a release from this Mac.
#
# Use it when GitHub Actions can't get a macOS runner (the job sits in the queue and is cancelled
# with "The job was not acquired by Runner"). The Windows assets keep coming from the
# "Windows (beta)" workflow, which publishes to the same release.
#
# It builds the exact source of the tag in a temporary worktree (never your working copy), runs the
# same checks as CI, signs with "Cheddar Self-Signed" and uploads Cheddar.dmg + Cheddar-macOS.zip.
#
# Usage: scripts/release-local.sh [vX.Y.Z] [--dry-run] [--yes]
#   vX.Y.Z     tag to build (default: v + CFBundleShortVersionString of Resources/Info.plist)
#   --dry-run  build and verify, but don't upload anything
#   --yes      don't ask before uploading
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$REPO_ROOT"

TAG="" DRY_RUN=0 ASSUME_YES=0
for arg in "$@"; do
  case "$arg" in
    --dry-run) DRY_RUN=1 ;;
    --yes|-y)  ASSUME_YES=1 ;;
    v*)        TAG="$arg" ;;
    *) echo "Unknown argument: $arg" >&2; exit 2 ;;
  esac
done
[[ -n "$TAG" ]] || TAG="v$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' Resources/Info.plist)"

step() { print -P "%F{yellow}==>%f $1"; }
fail() { print -P "%F{red}✗%f $1" >&2; exit 1; }

# 1. Requirements
command -v gh >/dev/null || fail "Missing GitHub CLI (brew install gh)"
gh auth status >/dev/null 2>&1 || fail "Run 'gh auth login' first"
security find-identity -p codesigning 2>/dev/null | grep -q '"Cheddar Self-Signed"' \
  || fail "'Cheddar Self-Signed' isn't in the keychain (see signing/ and scripts/make-signing-cert.sh). Ad-hoc builds lose users' permissions, so this script refuses to publish them."

step "Fetching tags"
git fetch -q --tags origin
git rev-parse -q --verify "refs/tags/$TAG" >/dev/null || fail "Tag $TAG doesn't exist (push it first: git tag $TAG && git push origin $TAG)"

# 2. Build the tag's exact source in a temporary worktree
WORK="$(mktemp -d "${TMPDIR:-/tmp}/cheddar-release.XXXXXX")"
cleanup() { git -C "$REPO_ROOT" worktree remove --force "$WORK/src" >/dev/null 2>&1 || true; rm -rf "$WORK"; }
trap cleanup EXIT
step "Checking out $TAG in a temporary worktree"
git worktree add -q --detach "$WORK/src" "$TAG"
cd "$WORK/src"

VERSION="$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' Resources/Info.plist)"
[[ "v$VERSION" == "$TAG" ]] || fail "Info.plist says $VERSION but the tag is $TAG"

export CODESIGN_IDENTITY="Cheddar Self-Signed"
step "Build";                    make build
step "Tests and localization";   make test
step "Documentation links";      ./scripts/check-links.sh
step "Release notes";            ./scripts/release-notes.sh "$TAG" > "$WORK/notes.md"
step "Package (zip + DMG)";      make dist dmg

# 3. Verify what will be published
step "Verifying the DMG"
MNT="$WORK/mnt"
hdiutil attach -nobrowse -readonly -mountpoint "$MNT" dist/Cheddar.dmg >/dev/null
APP_IN_DMG="$MNT/Cheddar.app"
DMG_VERSION="$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$APP_IN_DMG/Contents/Info.plist")"
AUTHORITY="$(codesign -dvv "$APP_IN_DMG" 2>&1 | sed -n 's/^Authority=//p' | head -1)"
codesign --verify --deep --strict "$APP_IN_DMG" || { hdiutil detach -quiet "$MNT"; fail "codesign --verify failed"; }
hdiutil detach -quiet "$MNT"
[[ "$DMG_VERSION" == "$VERSION" ]] || fail "The DMG contains $DMG_VERSION, expected $VERSION"
[[ "$AUTHORITY" == "Cheddar Self-Signed" ]] || fail "The DMG is signed by '$AUTHORITY', expected 'Cheddar Self-Signed'"
print -P "%F{green}✓%f Cheddar.dmg $VERSION, signed by $AUTHORITY"
ls -lh dist/Cheddar.dmg dist/Cheddar-macOS.zip | awk '{print "  " $5 "  " $NF}'

if (( DRY_RUN )); then
  cp dist/Cheddar.dmg dist/Cheddar-macOS.zip "$REPO_ROOT/dist/" 2>/dev/null || { mkdir -p "$REPO_ROOT/dist"; cp dist/Cheddar.dmg dist/Cheddar-macOS.zip "$REPO_ROOT/dist/"; }
  print -P "%F{green}✓%f Dry run: nothing uploaded. Files copied to dist/."
  exit 0
fi

# 4. Upload
if gh release view "$TAG" >/dev/null 2>&1; then
  ACTION="upload Cheddar.dmg and Cheddar-macOS.zip to the existing release $TAG (replacing them if present)"
else
  ACTION="create the release $TAG with Cheddar.dmg and Cheddar-macOS.zip (Windows adds its files when its workflow finishes)"
fi
if (( ! ASSUME_YES )); then
  print -n "This will $ACTION. Continue? [y/N] "
  read -r answer
  [[ "$answer" == [yYsS]* ]] || { echo "Cancelled."; exit 1; }
fi

if gh release view "$TAG" >/dev/null 2>&1; then
  gh release upload "$TAG" dist/Cheddar.dmg dist/Cheddar-macOS.zip --clobber
else
  gh release create "$TAG" dist/Cheddar.dmg dist/Cheddar-macOS.zip --title "Cheddar $TAG" --notes-file "$WORK/notes.md" --verify-tag
fi
print -P "%F{green}✓%f Published: $(gh release view "$TAG" --json url --jq .url)"
