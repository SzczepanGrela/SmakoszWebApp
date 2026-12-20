#!/bin/sh
set -eu

import_map=$(mktemp)
trap 'rm -f "$import_map"' EXIT

# Hash the text in the published tag, preserving its whitespace and line endings.
awk '
    /<script type="importmap">/ { reading = 1; sub(/^.*<script type="importmap">/, "") }
    reading && sub(/<\/script>.*/, "") { printf "%s", $0; complete = 1; exit }
    reading { print }
    END { if (!complete) exit 1 }
' "$1" > "$import_map"
test -s "$import_map"

hash=$(openssl dgst -sha256 -binary "$import_map" | openssl base64 -A)
test "${#hash}" -eq 44
sed "s|__IMPORT_MAP_HASH__|sha256-$hash|" "$2" > "$3"
