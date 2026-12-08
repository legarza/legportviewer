#!/usr/bin/env bash
# SPDX-License-Identifier: Apache-2.0
# Build LEGPortViewer from source on this machine and install it (Linux, macOS).
# Requires: .NET 10 SDK (see global.json), curl, tar, and the Native AOT linker
# (Linux: clang + zlib1g-dev; macOS: Xcode command line tools).
#
#   curl -fsSL https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.sh | bash
#   ... | bash -s -- --ref v1.0.0       # branch or tag to build (default: main)
#   ... | bash -s -- --uninstall
set -euo pipefail

REPO="${LEGPORTVIEWER_REPO:-legarza/legportviewer}"
REF="main"
UNINSTALL=0

while [ $# -gt 0 ]; do
  case "$1" in
    --ref) REF="${2:?--ref needs a value}"; shift 2 ;;
    --uninstall) UNINSTALL=1; shift ;;
    -h|--help) sed -n '2,9p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

INSTALL_DIR="${LEGPORTVIEWER_HOME:-$HOME/.local/share/LEGPortViewer}"
BIN_DIR="${LEGPORTVIEWER_BIN:-$HOME/.local/bin}"
DESKTOP_FILE="$HOME/.local/share/applications/legportviewer.desktop"

if [ "$UNINSTALL" = 1 ]; then
  rm -rf "$INSTALL_DIR"
  rm -f "$BIN_DIR/LEGPortViewer" "$DESKTOP_FILE"
  echo "LEGPortViewer removed."
  exit 0
fi

case "$(uname -s)-$(uname -m)" in
  Linux-x86_64)  RID="linux-x64" ;;
  Darwin-arm64)  RID="osx-arm64" ;;
  Darwin-x86_64) RID="osx-x64" ;;
  *) echo "Unsupported platform: $(uname -s) $(uname -m)" >&2; exit 1 ;;
esac

for tool in curl tar dotnet; do
  command -v "$tool" >/dev/null || { echo "Missing required tool: $tool (.NET 10 SDK: https://dotnet.microsoft.com/download)" >&2; exit 1; }
done

if [ "$(uname -s)" = "Linux" ] && ! command -v clang >/dev/null; then
  echo "Missing 'clang' (needed for Native AOT). Debian/Ubuntu: sudo apt install clang zlib1g-dev" >&2
  exit 1
fi

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

echo "Downloading source ($REPO @ $REF)..."
curl -fsSL --proto '=https' --tlsv1.2 "https://github.com/$REPO/archive/$REF.tar.gz" | tar -xz -C "$TMP" --strip-components=1

echo "Building ($RID, Native AOT)..."
dotnet publish "$TMP/src/LEGPortViewer.UI" -c Release -r "$RID" -o "$TMP/out" --nologo -v quiet

# Stop a running instance so files can be replaced.
pkill -x LEGPortViewer 2>/dev/null || true

rm -rf "$INSTALL_DIR"
mkdir -p "$INSTALL_DIR" "$BIN_DIR"
cp -R "$TMP/out/." "$INSTALL_DIR/"
chmod +x "$INSTALL_DIR/LEGPortViewer"
ln -sf "$INSTALL_DIR/LEGPortViewer" "$BIN_DIR/LEGPortViewer"

if [ "$(uname -s)" = "Linux" ]; then
  mkdir -p "$(dirname "$DESKTOP_FILE")"
  cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Name=LEGPortViewer
Comment=Local network and port monitor
Exec=$INSTALL_DIR/LEGPortViewer --show
Terminal=false
Categories=Network;System;Monitor;
EOF
fi

echo "Installed to $INSTALL_DIR"
case ":$PATH:" in
  *":$BIN_DIR:"*) ;;
  *) echo "Note: $BIN_DIR is not in PATH." ;;
esac
echo "Run: LEGPortViewer --show"
