#!/bin/sh
# Removes the programs, the menu entry and the icon that install.sh put in place - nothing else.
# Your vault is on your stick; this PC's set-up and the spare copy of your vault stay in
# ~/.local/share/threeward, and your settings in ~/.config/threeward. Delete those yourself only
# if you are sure you no longer need them.
data="${XDG_DATA_HOME:-$HOME/.local/share}"
rm -f "$HOME/.local/bin/threeward" "$HOME/.local/bin/threeward-gui" \
      "$data/applications/threeward.desktop" "$data/icons/hicolor/256x256/apps/threeward.png"
update-desktop-database "$data/applications" >/dev/null 2>&1 || true
echo "Threeward's programs are removed. Your vault, this PC's set-up and your settings are left alone."
