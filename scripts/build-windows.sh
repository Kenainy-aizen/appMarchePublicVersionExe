#!/usr/bin/env bash
# =============================================================
#  Publication Windows de SIGMP Offline
# -------------------------------------------------------------
#  Produit :
#    publish/win-x64/                                  (portable)
#    publish/SIGMPOffline-<version>-win-x64.zip        (archive portable)
#    publish/SIGMPOffline-<version>-Setup-win-x64.exe  (installateur)
#
#  Prérequis : .NET 9 SDK et NSIS 3 (commande `makensis`).
#    Debian/Ubuntu : sudo apt install nsis
#    Fedora        : sudo dnf install mingw64-nsis
#    Arch Linux    : paquet AUR `nsis` (ou binaire fourni par NSIS)
#  Si NSIS est installé ailleurs, définir NSISDIR et/ou MAKENSIS.
# =============================================================
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)"
VERSION="${VERSION:-0.1.0}"

PUBLISH_DIR="$ROOT/publish/win-x64"
ZIP_FILE="$ROOT/publish/SIGMPOffline-${VERSION}-win-x64.zip"
SETUP_FILE="$ROOT/publish/SIGMPOffline-${VERSION}-Setup-win-x64.exe"
ICON_FILE="$ROOT/src/SIGMPOffline.Desktop/Assets/sigmp.ico"

MAKENSIS="${MAKENSIS:-makensis}"
if ! command -v "$MAKENSIS" >/dev/null 2>&1; then
  echo "Erreur : « $MAKENSIS » est introuvable. Installez NSIS 3 (paquet « nsis »)." >&2
  exit 1
fi

echo "==> Publication de la version $VERSION (win-x64, autonome)"
rm -rf "$PUBLISH_DIR"
dotnet publish src/SIGMPOffline.Desktop/SIGMPOffline.Desktop.csproj \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:DebugType=None -p:DebugSymbols=false \
  -o "$PUBLISH_DIR"

# Notice distribuée avec l'application (portable et installateur).
cp "$ROOT/installer/LISEZ-MOI.txt" "$PUBLISH_DIR/LISEZ-MOI.txt"

echo "==> Archive portable"
rm -f "$ZIP_FILE"
(cd "$ROOT/publish" && zip -r -q -9 "$(basename "$ZIP_FILE")" win-x64)

echo "==> Installateur Windows (NSIS)"
rm -f "$SETUP_FILE"
"$MAKENSIS" \
  -DPRODUCTVERSION="$VERSION" \
  -DPUBLISHDIR="$PUBLISH_DIR" \
  -DOUTFILE="$SETUP_FILE" \
  -DICONFILE="$ICON_FILE" \
  "$ROOT/installer/SIGMPOffline.nsi"

echo
ls -lh "$PUBLISH_DIR/SIGMPOffline.Desktop.exe" "$ZIP_FILE" "$SETUP_FILE"
echo
sha256sum "$PUBLISH_DIR/SIGMPOffline.Desktop.exe" "$ZIP_FILE" "$SETUP_FILE"
