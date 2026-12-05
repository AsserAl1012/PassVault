# Threeward

A password, username and email manager for Windows and Linux, with an iPhone app later.

The name means **three guards**. To open your passwords you need all three at once: **your USB
stick**, **your PC's security chip** (the TPM in the PC you set up), and **your PIN**. If you
lose the stick, a **12-word phrase** gets everything back.

Nothing is ever sent anywhere. No account, no cloud, no telemetry.

**Free and open source** under the [GPL-3.0](LICENSE), from version 1.1.0. The free version is
complete. A one-time licence (£25) buys the paid features and support. Threeward has **not had
an independent security audit yet**.

> Threeward was called PassVault up to version 1.0.2. It still keeps its files in a folder
> called `PassVault` - its first name - on every stick and on Windows. That is on purpose, so
> nothing set up before the new name breaks. The code's own names (`PassVault.Core` and so on)
> stayed too.

**[MANUAL.md](MANUAL.md)** — how to use it, on Windows and Linux. Start here.
**[DEVELOPING.md](DEVELOPING.md)** — how to build, run, package and sell it.
**[DESIGN.md](DESIGN.md)** — how the crypto and the file format work, including the parts of
the original idea that don't work and what is done instead.
**[UI.md](UI.md)** — the design system. **[LICENCE.md](LICENCE.md)** — what buying a licence
gets you. **[LICENSE](LICENSE)** — the GPL-3.0, the terms the code is shared under.

## Get it

| For | File | |
|---|---|---|
| Windows 10 or 11 | `Threeward-1.1.0-setup.exe` | Installs for you alone, no admin. Installs over PassVault 1.0.2 and removes the old program and shortcuts. |
| Linux, 64-bit Intel or AMD (x64) | `threeward-1.1.0-linux-x64.tar.gz` | Unpack it and run `./install.sh`. For you alone, no root. Needs glibc 2.27 or newer. |

Both are self-contained: .NET is inside, so there is nothing else to install first. A Microsoft
Store version is planned. [MANUAL.md](MANUAL.md) has the steps for both, and what Linux needs.

On Linux there are two programs: **threeward-gui**, the window app, and **threeward**, the
terminal app - commands, or full screen when you run it with nothing after it. Both need you in
the **tss** group to reach the TPM chip (`sudo usermod -aG tss $USER`, then log out and in), and
**wl-clipboard** (Wayland) or **xclip** (X11) for copying. `install.sh` tells you what is missing.
Without a TPM chip it still works, keeping the secret in a file only you can read - weaker, and
it says so.

## Where things are

```
DESIGN.md                    how it works - frozen, every app follows it
tests/vectors.json           fixed inputs and answers, read by the C# AND Swift tests
tests/fixture-vault.pv       a real vault file every app must open (fake data, public phrase)
src/PassVault.Core/          all the logic, no screens - shared by Windows and Linux
  Config/Settings.cs         the settings: config.toml and --set key=value (the Linux apps and the terminal app)
  Crypto/Aead.cs             AES-256-GCM
  Crypto/Kdf.cs              Argon2id settings and derivation
  Crypto/Mnemonic.cs         the 12-word phrase
  Crypto/KeyWrap.cs          locking the master key away, one way in per slot
  Crypto/PasswordGenerator.cs  making strong passwords
  Model/Entry.cs             one saved credential
  Import/CsvImport.cs        reading exports from browsers and other password managers
  Licensing/Licence.cs       checking a licence, on your own machine
  Vault/VaultFile.cs         reading and writing vault.pv
  Vault/OpenVault.cs         an open vault: every change saved the safe way
  Machine/DeviceSecret.cs    this PC's 32-byte secret, sealed in the TPM
  Machine/LinuxChip.cs       the TPM on Linux, spoken to directly
  Machine/LinuxProtection.cs Linux's extra protections: hidden memory, no network
  Machine/DesktopClipboard.cs  the clipboard on Linux, through wl-clipboard or xclip
  Machine/MachineFile.cs     machine.pvm - what this one PC knows
  Machine/Enrolment.cs       setting a PC up, and the two ways to unlock
  Machine/Unlocker.cs        what the unlock screen offers - one set of rules for the terminal app and the Linux window app
  Machine/Recovery.cs        replacing a stolen stick, and backup files
  Usb/Keyfile.cs             the little file on the stick
  Usb/UsbDetect.cs           finding plugged-in sticks
  Usb/VaultStorage.cs        reading and writing the stick safely
src/PassVault.App/           the Windows app, Threeward.exe (the window you actually use)
  UnlockWindow.xaml          setup, PIN unlock, recovery
  MainWindow.xaml            search, list, add and edit
  RecoveryWindow.xaml        replacing a lost, stolen or broken stick
src/PassVault.Linux/         threeward-gui, the Linux window app (Avalonia, Wayland first) - the same screens
src/PassVault.Cli/           threeward, the terminal app - commands, and full screen (Tui.cs)
src/PassVault.Tests/         the tests
ios/                         the iPhone app - see ios/README.md (needs a Mac to build)
brand/                       the logo, the .ico, installer artwork (regenerate with tools/IconMaker)
installer/PassVault.iss      the Windows installer (Inno Setup)
packaging/linux/             the Linux tarball: install.sh, uninstall.sh, make-tarball.sh
tools/IconMaker/             draws the logo as geometry and writes the .ico
tools/LicenceMaker/          the seller's tool - issues licences, never shipped
LICENSE                      the GPL-3.0
LICENCE.md                   what buying a Threeward licence actually gets you
```

## Run the tests

```bash
dotnet test
```

## Progress

- [x] **Step 1** — crypto core: master key, 12-word phrase, AES-256-GCM vault, PIN wrapping
- [x] **Step 2** — find the USB stick, write the keyfile, bind a stick to a vault
- [x] **Step 3** — the machine file: TPM device secret, PIN setup and unlock, attempt limit
- [x] **Step 4** — the app window: list, search, add and edit credentials
- [x] **Step 5** — re-key after a theft, backup export, rollback refusal
- [~] **Step 6** — iPhone app: written and reviewed, **never compiled**. Needs a Mac. See [ios/README.md](ios/README.md)
- [ ] **Step 7** — sync server (LAN version designed and reviewed; blocked on network, see notes)
- [x] **Brand, installer and licensing** — see LICENCE.md and installer/
- [x] **Linux** — the terminal app and the window app, settings, Linux's own protections, a
  tarball that installs without root. Tested on Ubuntu 24.04, Debian 13, Fedora 45, Arch,
  openSUSE Tumbleweed, and a real GNOME desktop with a TPM
- [x] **The new name and open source** — Threeward, under the GPL-3.0, from 1.1.0

## What works right now

Run the app:

```bash
dotnet run --project src/PassVault.App      # Windows: the window app
dotnet run --project src/PassVault.Linux    # Linux: the window app
dotnet run --project src/PassVault.Cli      # the terminal app - full screen in a terminal
```

The window walks you through setting up a stick and this PC on first run. After that it is
stick in, PIN, done. Everything is also scriptable from the terminal app:

```bash
dotnet run --project src/PassVault.Cli -- find
dotnet run --project src/PassVault.Cli -- init "E:\"
dotnet run --project src/PassVault.Cli -- enrol "E:\"
dotnet run --project src/PassVault.Cli -- add "E:\"
dotnet run --project src/PassVault.Cli -- list "E:\"
```

On Linux the stick is the folder it is mounted at, for example `/media/you/STICK` instead of
`"E:\"`. Once installed, it is just `threeward find`, `threeward list /media/you/STICK` and so on.

**Setting up, once:** `init` makes the stick and prints your 12 words. `enrol` sets up this
PC — you type the 12 words once and choose a PIN.

**Every day after that:** stick in, PIN, done.

On Windows and Linux:

- make a new vault with a random master key and a 12-word phrase
- lock that master key away behind the phrase, and behind USB + this PC's chip + PIN
- find plugged-in sticks, set one up, save and reload credentials on it
- unlock with the PIN alone, with all three ingredients genuinely required
- keep a spare copy of the encrypted vault on each PC, so a dead stick is not the end
- count wrong PINs, make you wait longer each time, switch the PIN off after ten
- survive the stick being pulled out mid-save
- spot a damaged file, an edited header, or an old vault being put back
- copy a username, email or password, marked as a secret so clipboard history leaves it out,
  and wiped 20 seconds later - only if it is still what Threeward put there (the Linux terminal
  app cannot mark its copies)
- lock on demand, and lock itself after 5 minutes idle
- make a strong password with one button
- talk to screen readers (on Linux only from X11 - the manual says what that costs)
- replace a lost, stolen or broken stick: new keys, new words, old stick dead (the window apps)
- save a backup file that plus your 12 words gets everything back
- import from 14 browsers and password managers, keeping 2FA secrets and leaving cards behind

In the Windows app:

- re-key after a theft: new master key, new phrase, entries kept, old phrase dead
- keep its windows out of screenshots, recordings and screen sharing

On Linux:

- a terminal app, with commands and a full-screen mode driven from the keyboard
- a window app that uses Wayland, so other programs cannot see its window or your keys (X11
  instead when a screen reader is on, and it says so)
- one settings file for both, `~/.config/threeward/config.toml`, with every setting explained -
  times, the clipboard, the password maker, the PIN's length, the look, and the protections
- lock when the stick is pulled out, and when the desktop locks the screen
- hide its memory from your other programs, leave no crash dumps, and block its own network access -
  the manual says plainly what these do not cover
- speak to the TPM itself, with no other program in between; without a TPM, keep the secret in a
  file only you can read, and say plainly that this is weaker
