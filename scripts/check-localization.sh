#!/bin/bash
# Verifies the macOS app localization:
#  1. every L("…") key used in Sources/ exists in every Resources/<lang>.lproj/Localizable.strings;
#  2. every .strings file is valid and has the same keys as en.lproj;
#  3. placeholders (%@, %%) match the English key in every translation;
#  4. a heuristic grep finds UI literals that bypass L() (SwiftUI views with a plain string literal
#     or Spanish text left in code).
# No dependencies beyond the tools shipped with macOS (perl, plutil).
set -euo pipefail
cd "$(dirname "$0")/.."

LANGS=(en es pt-BR zh-Hans)
fail=0
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

# Converts a .strings file to "key<TAB>value" lines (escapes kept as written).
strings_to_tsv() {
    perl -ne 'print "$1\t$2\n" if /^"((?:[^"\\]|\\.)*)"\s*=\s*"((?:[^"\\]|\\.)*)";\s*$/' "$1"
}

# Keys used in code, as written in the Swift literal.
grep -hv '^\s*//' $(find Sources -name '*.swift') \
    | perl -ne 'while (/\bL\("((?:[^"\\]|\\.)*)"/g) { print "$1\n" }' | sort -u > "$tmp/used"

for lang in "${LANGS[@]}"; do
    file="Resources/$lang.lproj/Localizable.strings"
    if [ ! -f "$file" ]; then echo "✗ Missing $file"; fail=1; continue; fi
    plutil -lint -s "$file" || { echo "✗ $file is not a valid .strings file"; fail=1; }
    strings_to_tsv "$file" > "$tmp/$lang.tsv"
    cut -f1 "$tmp/$lang.tsv" | sort -u > "$tmp/$lang.keys"
    missing=$(comm -23 "$tmp/used" "$tmp/$lang.keys")
    if [ -n "$missing" ]; then
        echo "✗ $lang: keys used in code but missing from $file:"; echo "$missing" | sed 's/^/    /'; fail=1
    fi
    # Placeholder parity.
    perl -F'\t' -lane '
        my ($k, $v) = @F; my $c = sub { my $s = shift; my @a = ($s =~ /%@/g); my @b = ($s =~ /%%/g); scalar(@a) . "/" . scalar(@b) };
        print "    $k" if $c->($k) ne $c->($v);' "$tmp/$lang.tsv" > "$tmp/$lang.badfmt"
    if [ -s "$tmp/$lang.badfmt" ]; then echo "✗ $lang: placeholders differ from the key:"; cat "$tmp/$lang.badfmt"; fail=1; fi
done

for lang in "${LANGS[@]:1}"; do
    extra=$(comm -3 "$tmp/en.keys" "$tmp/$lang.keys" || true)
    if [ -n "$extra" ]; then echo "✗ $lang and en have different keys:"; echo "$extra" | sed 's/^/    /'; fail=1; fi
done

unused=$(comm -13 "$tmp/used" "$tmp/en.keys")
if [ -n "$unused" ]; then echo "⚠︎ Unused keys in en.lproj (harmless):"; echo "$unused" | sed 's/^/    /'; fi

# Heuristic: string literals with Spanish characters outside comments, or SwiftUI views built from a
# plain literal (those bypass L(); short technical labels such as "DPI" or "Hz" are allowed).
suspects=$(grep -rnE '"[^"]*[áéíóúñ¿¡«»][^"]*"' Sources --include='*.swift' \
    | grep -vE '^\S+:[0-9]+:\s*//' | grep -v '///' | grep -v 'L("' | grep -v '"Español"' || true)
suspects+=$(grep -rnE '\b(Text|Button|Toggle|Label|Section|Picker|LabeledContent|Link|Stepper)\("[^"]{4,}"' Sources --include='*.swift' \
    | grep -vE '\("(\\\(|≈ \\\()' || true)
if [ -n "$suspects" ]; then echo "✗ Possibly unlocalized UI literals:"; echo "$suspects" | sed 's/^/    /'; fail=1; fi

# Windows: every L.T("…") key must exist in Strings.resx and its three translations.
WIN=windows/Cheddar.Windows
grep -rhv '^\s*//' --include='*.cs' "$WIN" \
    | perl -ne 'while (/\bL\.T\("((?:[^"\\]|\\.)*)"/g) { print "$1\n" }' | sort -u > "$tmp/win.used"
for suffix in "" .es .pt-BR .zh-Hans; do
    resx="$WIN/Strings$suffix.resx"
    if [ ! -f "$resx" ]; then echo "✗ Missing $resx"; fail=1; continue; fi
    perl -ne 'if (/<data name="((?:[^"])*)"/) { my $k = $1; $k =~ s/&#10;/\\n/g; $k =~ s/&quot;/\\"/g; $k =~ s/&lt;/</g; $k =~ s/&gt;/>/g; $k =~ s/&amp;/&/g; print "$k\n" }' "$resx" | sort -u > "$tmp/win$suffix.keys"
    missing=$(comm -23 "$tmp/win.used" "$tmp/win$suffix.keys")
    if [ -n "$missing" ]; then echo "✗ Windows$suffix: keys missing from $resx:"; echo "$missing" | sed 's/^/    /'; fail=1; fi
done
# Status titles come from Cheddar.Core (English) and are translated with L.T(status.Title()).
win_suspects=$(grep -rnE '"[^"]*[áéíóúñ¿¡][^"]*"' --include='*.cs' windows | grep -v '///' | grep -vE ':[0-9]+:\s*//' | grep -v 'Español' || true)
if [ -n "$win_suspects" ]; then echo "✗ Windows: Spanish literals outside resources:"; echo "$win_suspects" | sed 's/^/    /'; fail=1; fi

if [ "$fail" -ne 0 ]; then exit 1; fi
echo "✓ Localization OK: macOS $(wc -l < "$tmp/used" | tr -d ' ') keys, Windows $(wc -l < "$tmp/win.used" | tr -d ' ') keys × ${#LANGS[@]} languages"
