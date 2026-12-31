#!/usr/bin/env bash
#
# publish.sh – baut die Helix-Toolchain als selbstständige Distribution.
#
# Ergebnis: publish/<rid>/ mit
#   - helix                (einzelne, eigenständige Binary – .NET ist eingebettet)
#   - libs/core.lib.hxa    (Basisklassenbibliothek inkl. Testklassen, mit dem frischen helix gebaut)
#
# Verwendung:  ./publish.sh [rid]
#   rid = Runtime-Identifier, z. B. linux-x64 (Standard) oder linux-arm64
#   (Windows-Nutzer verwenden bitte publish.cmd)

set -euo pipefail

RID="${1:-linux-x64}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PUBLISH_DIR="$SCRIPT_DIR/publish/$RID"

echo "==> Veröffentliche Helix nach publish/$RID ..."

# 1) CLI als selbstständige Einzel-Datei bauen (Runtime ist enthalten).
dotnet publish "$SCRIPT_DIR/src/Helix.Cli/Helix.Cli.csproj" \
    -c Release \
    -r "$RID" \
    --self-contained true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:DebugSymbols=false \
    -o "$PUBLISH_DIR"

# 2) Die Basisklassenbibliothek mit dem frisch gebauten helix übersetzen –
#    Bootstrapping: Das Werkzeug baut seine eigene Standardbibliothek.
#    Sie liegt im libs/-Unterordner, wo die Runtime sie findet.
"$PUBLISH_DIR/helix" build --lib "$SCRIPT_DIR/bcl" \
    --name core \
    --out "$PUBLISH_DIR/libs/core.lib.hxa" \
    --no-src \
    --no-bcl

echo ""
echo "==> Fertig: $PUBLISH_DIR"
echo "    helix                (Toolchain)"
echo "    libs/core.lib.hxa    (Basisklassenbibliothek)"
echo ""
echo "Schnelltest:"
echo "  cd \"$PUBLISH_DIR\" && ./helix version"
