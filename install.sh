#!/usr/bin/env bash
# Build Foreman 2 (native Linux, Avalonia) and install it for the current user.
#
# Usage: ./install.sh [--prefix DIR] [--no-desktop] [--uninstall]
#   --prefix DIR   install location (default: ~/.local/share/foreman2)
#   --no-desktop   skip .desktop entry / icon / launcher
#   --uninstall    remove the launcher, desktop entry and icon (keeps your presets/graphs in the prefix)
#
# Requires the .NET 10 SDK. The result is self-contained (no runtime needed afterwards).
# The install dir is user-writable on purpose: imported presets (Presets/) and
# saved graphs (Saved Graphs/) are stored there. Re-running the script updates the
# program files but never deletes your presets or graphs.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DATA_HOME="${XDG_DATA_HOME:-$HOME/.local/share}"
PREFIX="$DATA_HOME/foreman2"
INSTALL_DESKTOP=1
UNINSTALL=0

while [[ $# -gt 0 ]]; do
    case "$1" in
        --prefix)     PREFIX="$(realpath -m "$2")"; shift 2 ;;
        --no-desktop) INSTALL_DESKTOP=0; shift ;;
        --uninstall)  UNINSTALL=1; shift ;;
        -h|--help)    sed -n '2,13p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        *)            echo "Unknown option: $1" >&2; exit 2 ;;
    esac
done

BIN_DIR="$HOME/.local/bin"
APPS_DIR="$DATA_HOME/applications"
ICON_DIR="$DATA_HOME/icons/hicolor/256x256/apps"
MIME_DIR="$DATA_HOME/mime/packages"

if [[ $UNINSTALL -eq 1 ]]; then
    rm -f "$BIN_DIR/foreman2" "$APPS_DIR/foreman2.desktop" "$ICON_DIR/foreman2.png" "$MIME_DIR/foreman2.xml"
    command -v update-desktop-database >/dev/null && update-desktop-database "$APPS_DIR" || true
    command -v update-mime-database >/dev/null && update-mime-database "$DATA_HOME/mime" >/dev/null || true
    echo "Removed launcher/desktop entry. Program files and your data remain in: $PREFIX"
    exit 0
fi

command -v dotnet >/dev/null || { echo "error: dotnet (.NET 10 SDK) not found on PATH" >&2; exit 1; }

STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT

echo "==> Publishing (Release, linux-x64, self-contained)"
dotnet publish "$REPO_ROOT/src/Foreman.App/Foreman.App.csproj" \
    -c Release -r linux-x64 --self-contained true \
    -p:PublishSingleFile=false -p:DebugType=none \
    -o "$STAGE/app"

echo "==> Installing to $PREFIX"
mkdir -p "$PREFIX"
# copy over the existing install without deleting user-created files (imported presets, saved graphs)
cp -a "$STAGE/app/." "$PREFIX/"
chmod +x "$PREFIX/Foreman"

if [[ $INSTALL_DESKTOP -eq 1 ]]; then
    mkdir -p "$BIN_DIR" "$APPS_DIR" "$ICON_DIR" "$MIME_DIR"
    ln -sf "$PREFIX/Foreman" "$BIN_DIR/foreman2"
    install -m 644 "$REPO_ROOT/packaging/foreman2.png" "$ICON_DIR/foreman2.png"
    install -m 644 "$REPO_ROOT/packaging/foreman2-mime.xml" "$MIME_DIR/foreman2.xml"
    sed -e "s|@APPDIR@|$PREFIX|g" "$REPO_ROOT/packaging/foreman2.desktop.in" > "$APPS_DIR/foreman2.desktop"
    command -v update-desktop-database >/dev/null && update-desktop-database "$APPS_DIR" || true
    command -v update-mime-database >/dev/null && update-mime-database "$DATA_HOME/mime" >/dev/null || true
    command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q -t "$DATA_HOME/icons/hicolor" 2>/dev/null || true
    echo "==> Desktop entry installed (search for 'Foreman 2'); terminal command: foreman2"
fi

echo "==> Done. Run: $PREFIX/Foreman"
