#!/bin/bash
# Checks the repository's Markdown documentation:
#  1. every relative link / image (Markdown and <a href>/<img src>) points to an existing file,
#  2. every #anchor (in the same file or in another .md file) matches a heading, using GitHub's slug rules,
#  3. every translated page (README, CONTRIBUTING, docs/*) starts with the language selector
#     English | Español | Português | 简体中文 and links to its existing translations.
# Only uses bash, git, grep and the perl that ships with macOS and Linux runners (no extra dependencies).
set -euo pipefail
cd "$(dirname "$0")/.."

fail=0
files=$(git ls-files --cached --others --exclude-standard '*.md' | grep -v '^\.claude/' | sort)

# Prints "<line>\t<target>" for every relative link of a Markdown file, skipping fenced code blocks and inline code.
links_of() {
    perl -CSD -ne '
        if (/^\s*(```|~~~)/) { $code = !$code; next }
        next if $code;
        s/`[^`]*`//g;
        while (/\]\(\s*<?([^)\s>]+)>?(?:\s+"[^"]*")?\s*\)/g) { print "$.\t$1\n" }
        while (/<(?:a|img)\b[^>]*?\s(?:href|src)="([^"]+)"/g) { print "$.\t$1\n" }
        while (/^\s*\[[^\]]+\]:\s*(\S+)/g) { print "$.\t$1\n" }
    ' "$1" | grep -vE $'\t(https?:|mailto:|data:)' || true
}

# Prints the GitHub anchors of a Markdown file (one per line), including -1, -2… for duplicates.
anchors_of() {
    perl -CSD -ne '
        if (/^\s*(```|~~~)/) { $code = !$code; next }
        next if $code;
        next unless /^#{1,6}\s+(.*?)\s*#*\s*$/;
        my $h = lc $1;
        $h =~ s/<[^>]+>//g;                       # inline HTML
        $h =~ s/\[([^\]]*)\]\([^)]*\)/$1/g;       # links keep their text
        $h =~ s/[^\p{L}\p{N}\p{M}\p{Pc} -]//g;    # GitHub drops punctuation and symbols (emoji included)
        $h =~ s/ /-/g;
        my $n = $seen{$h}++;
        print $n ? "$h-$n\n" : "$h\n";
    ' "$1"
}

for file in $files; do
    dir=$(dirname "$file")
    while IFS=$'\t' read -r line target; do
        [ -z "$target" ] && continue
        path="${target%%#*}"
        anchor=""
        [[ "$target" == *"#"* ]] && anchor="${target#*#}"
        path="${path%%\?*}"
        if [ -z "$path" ]; then
            resolved="$file"
        else
            resolved="$dir/$path"
            # Links that point to GitHub pages of the repository (issues, releases…) are not files.
            if [ ! -e "$resolved" ]; then
                echo "✗ $file:$line → $target (missing file)"; fail=1; continue
            fi
        fi
        if [ -n "$anchor" ] && [[ "$resolved" == *.md ]]; then
            decoded=$(perl -CSA -e 'my $a = $ARGV[0];
                if ($a =~ /%[0-9A-Fa-f]{2}/) { utf8::encode($a); $a =~ s/%([0-9A-Fa-f]{2})/chr(hex($1))/ge; utf8::decode($a) }
                print lc $a' -- "$anchor")
            if ! anchors_of "$resolved" | grep -qxF -- "$decoded"; then
                echo "✗ $file:$line → $target (no heading for #$anchor in $resolved)"; fail=1
            fi
        fi
    done < <(links_of "$file")
done

# Language selector on every translated page.
check_selector() {
    local base="$1" ext="$2"
    for variant in "" .es .pt-BR .zh-CN; do
        local file="$base$variant.$ext"
        [ -f "$file" ] || continue
        local head
        head=$(grep -m1 -E 'English' "$file" || true)
        for name in English Español Português 简体中文; do
            if [[ "$head" != *"$name"* ]]; then
                echo "✗ $file: the language selector (English | Español | Português | 简体中文) is missing \"$name\""; fail=1
            fi
        done
        # The selector must be among the first lines.
        if ! head -5 "$file" | grep -q 'English'; then
            echo "✗ $file: the language selector must be at the top of the file"; fail=1
        fi
    done
}
for base in README CONTRIBUTING docs/WINDOWS-BETA-TESTING docs/ADDING_A_DRIVER; do
    check_selector "$base" md
done
for variant in .es .pt-BR .zh-CN; do
    [ -f "README$variant.md" ] || { echo "✗ README$variant.md is missing"; fail=1; }
done

if [ "$fail" -ne 0 ]; then
    echo "Documentation link check failed."
    exit 1
fi
echo "✓ Links OK ($(echo "$files" | wc -l | tr -d ' ') Markdown files)"
