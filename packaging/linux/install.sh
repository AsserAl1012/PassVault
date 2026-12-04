#!/bin/sh
# Installs Threeward for you alone: no root, nothing outside your home folder.
#   ~/.local/bin                         threeward (the terminal app) and threeward-gui (the window app)
#   ~/.local/share/applications          the menu entry
#   ~/.local/share/icons/hicolor/...     the icon
# Your vault and settings are never touched - they live on your stick and in ~/.local/share/threeward.
set -e
here=$(cd "$(dirname "$0")" && pwd)
data="${XDG_DATA_HOME:-$HOME/.local/share}"
bin="$HOME/.local/bin"
apps="$data/applications"
icons="$data/icons/hicolor/256x256/apps"

mkdir -p "$bin" "$apps" "$icons"
install -m 755 "$here/threeward" "$here/threeward-gui" "$bin/"
install -m 644 "$here/threeward.png" "$icons/threeward.png"
sed "s|@BIN@|$bin|g" "$here/threeward.desktop" > "$apps/threeward.desktop"
update-desktop-database "$apps" >/dev/null 2>&1 || true
gtk-update-icon-cache -q "$data/icons/hicolor" >/dev/null 2>&1 || true
echo "Threeward is installed. Open it from your menu, or type: threeward"

# What it needs from your system, said once, with the command for each family.
. /etc/os-release 2>/dev/null || true
case "$ID $ID_LIKE" in
    *fedora*|*rhel*) get="sudo dnf install" tools=tpm2-tools ;;
    *arch*)          get="sudo pacman -S" tools=tpm2-tools ;;
    *suse*)          get="sudo zypper install" tools=tpm2.0-tools ;;
    *)               get="sudo apt install" tools=tpm2-tools ;;
esac
if ! command -v tpm2_createprimary >/dev/null 2>&1; then
    echo; echo "For your PC's TPM chip to check your PIN, install its tools:   $get $tools"
fi
if [ -e /dev/tpmrm0 ] && [ ! -r /dev/tpmrm0 ]; then
    echo; echo "To reach your PC's TPM chip, add yourself to the tss group, then log out and back in:"
    echo "    sudo usermod -aG tss \$USER"
fi
if [ -n "$WAYLAND_DISPLAY" ] && ! command -v wl-copy >/dev/null 2>&1; then
    echo; echo "So copied passwords can be cleared while you are in another window:   $get wl-clipboard"
elif [ -z "$WAYLAND_DISPLAY" ] && ! command -v xclip >/dev/null 2>&1; then
    echo; echo "So the terminal app can copy passwords:   $get xclip"
fi
case ":$PATH:" in
    *":$bin:"*) ;;
    *) echo; echo "$bin is not in your PATH yet - log out and back in, or type the full path: $bin/threeward" ;;
esac
