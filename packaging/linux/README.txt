THREEWARD FOR LINUX
===================

Your passwords open only with three things together: your USB stick, your PC's
security chip (TPM), and your PIN. 12 words bring everything back if the stick
is lost. Nothing is ever sent anywhere.

Install, for you alone (no root):     ./install.sh
Remove the programs again:            ./uninstall.sh   (your vault is left alone)

Two programs:
  threeward-gui   the window app - open it from your menu
  threeward       the terminal app - type "threeward" for full screen, or
                  "threeward help" for its commands

What it needs from your system (install.sh tells you if one is missing):
  the tss group   to reach your PC's chip, which checks your PIN:
                  sudo usermod -aG tss $USER, then log in again
  wl-clipboard    (Wayland) or xclip (X11), for copying passwords

Settings: "threeward config init" writes ~/.config/threeward/config.toml with
every setting explained. The manual is at https://github.com/AsserAl1012/Threeward

Free and open source under the GPL, version 3 - see LICENSE.
