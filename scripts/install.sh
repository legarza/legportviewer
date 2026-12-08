#!/usr/bin/env bash
# SPDX-License-Identifier: Apache-2.0
# Install / uninstall LEGPortViewer from GitHub Releases (Linux, macOS).
#
#   curl -fsSL https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.sh | bash
#   ... | bash -s -- --version v1.0.0
#   ... | bash -s -- --uninstall
set -euo pipefail

REPO="${LEGPORTVIEWER_REPO:-legarza/legportviewer}"
VERSION="latest"
UNINSTALL=0

while [ $# -gt 0 ]; do
  case "$1" in
    --version) VERSION="${2:?--version needs a value}"; shift 2 ;;
    --uninstall) UNINSTALL=1; shift ;;
    -h|--help) sed -n '2,7p' "$0"; exit 0 ;;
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
  Linux-x86_64)            RID="linux-x64" ;;
  Darwin-arm64)            RID="osx-arm64" ;;
  Darwin-x86_64)           RID="osx-x64" ;;
  *) echo "Unsupported platform: $(uname -s) $(uname -m)" >&2; exit 1 ;;
esac

for tool in curl tar; do
  command -v "$tool" >/dev/null || { echo "Missing required tool: $tool" >&2; exit 1; }
done

ASSET="LEGPortViewer-$RID.tar.gz"
if [ "$VERSION" = "latest" ]; then
  BASE="https://github.com/$REPO/releases/latest/download"
else
  BASE="https://github.com/$REPO/releases/download/$VERSION"
fi

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

echo "Downloading $ASSET ($VERSION)..."
curl -fL --proto '=https' --tlsv1.2 -o "$TMP/$ASSET" "$BASE/$ASSET"
curl -fsSL --proto '=https' --tlsv1.2 -o "$TMP/$ASSET.sha256" "$BASE/$ASSET.sha256"

echo "Verifying checksum..."
expected="$(awk '{print $1}' "$TMP/$ASSET.sha256")"
if command -v sha256sum >/dev/null; then
  actual="$(sha256sum "$TMP/$ASSET" | awk '{print $1}')"
else
  actual="$(shasum -a 256 "$TMP/$ASSET" | awk '{print $1}')"
fi
[ "$expected" = "$actual" ] || { echo "Checksum mismatch." >&2; exit 1; }

# Stop a running instance so files can be replaced.
pkill -x LEGPortViewer 2>/dev/null || true

rm -rf "$INSTALL_DIR"
mkdir -p "$INSTALL_DIR" "$BIN_DIR"
tar -xzf "$TMP/$ASSET" -C "$INSTALL_DIR"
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
