# Threeward — how to use it

Everything you can do with Threeward, on Windows and on Linux, in order, in plain words.

If you only read one thing: **write your 12 words on paper and keep them somewhere safe.**
Everything else in this manual can be undone. Losing those cannot.

> **Threeward was called PassVault up to version 1.0.2.** It still keeps its files in a folder
> called `PassVault` — its first name — on every stick, and on Windows in
> `%USERPROFILE%\PassVault`. That is on purpose: sticks and PCs set up before the new name go on
> working, with nothing to move or redo.

---

## Contents

1. [What it is](#what-it-is)
2. [What you need](#what-you-need)
3. [Installing](#installing)
4. [Setting up, the first time](#setting-up-the-first-time)
5. [Every day after that](#every-day-after-that)
6. [Your credentials](#your-credentials)
7. [The terminal app (Linux)](#the-terminal-app-linux)
8. [Settings (Linux)](#settings-linux)
9. [Backing up](#backing-up)
10. [When something goes wrong](#when-something-goes-wrong)
11. [Using a second PC](#using-a-second-pc)
12. [Updating and removing](#updating-and-removing)
13. [Screen readers](#screen-readers)
14. [The licence](#the-licence)
15. [Where your files live](#where-your-files-live)
16. [Linux's extra protections](#linuxs-extra-protections)
17. [What it protects you from, and what it does not](#what-it-protects-you-from-and-what-it-does-not)

---

## What it is

Threeward keeps your passwords in one encrypted file. The name means **three guards**: to open
that file you need **three things at once**:

1. **Your USB stick** — the one you set up
2. **Your PC's security chip** — a secret sealed inside the TPM chip of the PC you set up, which
   cannot be copied off it
3. **Your PIN** — 4 to 12 digits, in your head

Missing any one of them and it does not open. There is no account, no cloud, and no server.
Nothing is ever sent anywhere — no telemetry, nothing.

If your stick is lost or broken, your **12-word phrase** gets everything back.

It runs on **Windows** and on **Linux**. The same stick works on both: a stick set up on Windows
opens on Linux and back, as long as both can read the stick (a normal stick, as it comes out of
the packet, works on both).

- **On Windows** there is one program: the Threeward window.
- **On Linux** there are two, and you can use either, or both:
  - **threeward-gui** — the window app. Open it from your menu, where it is called Threeward.
  - **threeward** — the terminal app. Type `threeward` for full screen in your terminal, or
    `threeward` followed by a command. See [The terminal app](#the-terminal-app-linux).

---

## What you need

- **A USB stick.** Any one. It does not need to be special, encrypted or expensive. Threeward
  uses about 50KB of it and leaves everything else on it alone.
- **A pen and paper**, for the 12 words. Not a photo, not a note on your phone — paper.

**On Windows:** Windows 10 or 11. Nothing else.

**On Linux:**

- **A 64-bit Intel or AMD PC** (x86-64 — there is no ARM build yet) with glibc 2.27 or newer.
  glibc is the core library every Linux system has; any current distribution is new enough.
  Threeward was tested on Ubuntu 24.04, Debian 13, Fedora 45, Arch, openSUSE Tumbleweed, and a
  real GNOME desktop with a TPM.
- **A desktop that opens USB sticks for you** when you plug them in, as GNOME, KDE and the others
  do. Threeward looks for sticks where they put them: `/media/you` and `/run/media/you` (with
  your user name for "you"). Discs — a CD, a DVD, an installer's ISO — are skipped. A stick
  opened anywhere else can be added with the setting `sticks.extra_places`.
- **To be in the `tss` group**, so you are allowed to reach your PC's TPM chip, which checks your
  PIN. Type this once, then log out and back in:

  ```
  sudo usermod -aG tss $USER
  ```

- **For copying passwords:** **wl-clipboard** if your desktop uses Wayland (most new ones do),
  or **xclip** if it uses X11. Install it the same way, for example `sudo apt install wl-clipboard`.

`install.sh` checks for the `tss` group and the clipboard tool, and tells you what is missing,
with the command for your system.

Nothing else is needed for the chip: Threeward speaks to it itself. (Threeward 1.1.0 needed
tpm2-tools. Newer versions do not use them, so you can keep them or remove them.)

**No TPM chip?** Threeward still works. This PC's secret is then kept in a file only you can
read. That is weaker — anyone who can read your files gets it, and only Threeward itself counts
wrong PINs — and Threeward says so when you set up and in `threeward status`.

---

## Installing

Both downloads are self-contained: .NET is inside them, so there is nothing else to install
first. Installing Threeward itself needs no admin or root. (On Linux, the system tools in
[What you need](#what-you-need) are installed with `sudo`, once.)

### On Windows

Download **`Threeward-1.1.0-setup.exe`** and run it.

- It installs for you alone, so Windows does not ask for an administrator.
- It puts **Threeward** and **Threeward (screen sharing allowed)** in your Start menu, and a
  desktop shortcut if you tick the box.
- **Installed over PassVault 1.0.2**, it takes its place: the old `PassVault.exe` and its
  shortcuts are removed. Your vault, your PIN and your licence carry on exactly as they were.

A Microsoft Store version is planned.

### On Linux

Download **`threeward-1.1.0-linux-x64.tar.gz`**, then in a terminal:

```
tar xzf threeward-1.1.0-linux-x64.tar.gz
cd threeward-1.1.0-linux-x64
./install.sh
```

`install.sh` installs Threeward **for you alone**, inside your home folder:

| Where | What |
|---|---|
| `~/.local/bin` | `threeward` (the terminal app) and `threeward-gui` (the window app) |
| `~/.local/share/applications` | the menu entry, called Threeward |
| `~/.local/share/icons` | the icon |

Then it tells you anything your system still needs — the `tss` group, wl-clipboard or xclip —
with the command to type. If `~/.local/bin` is not in your PATH yet (the list of
folders your terminal looks in for programs), it says so: log out and back in, and `threeward`
works from any terminal.

The download holds: `threeward`, `threeward-gui`, `threeward.png` (the icon),
`threeward.desktop` (the menu entry), `install.sh`, `uninstall.sh`, `README.txt` and `LICENSE`.
Keep the folder if you like — `uninstall.sh` is in it.

---

## Setting up, the first time

The steps are the same in the Windows app and the Linux window app. The terminal app shows the
same screens, driven from the keyboard.

### Step 1 — Open Threeward

It opens on the unlock screen. The band across the top tells you what it can see.

| The band says | What it means |
|---|---|
| **No stick plugged in** | Plug yours in. The screen notices on its own within 2 seconds. |
| **Empty stick found** | A stick is there with no vault on it. Ready to set up. |
| **Stick connected** | Your vault is on this stick. |

On Linux, if anything in your settings was wrong, or a protection could not be switched on, the
first screen says so. See [Linux's extra protections](#linuxs-extra-protections).

### Step 2 — Set up the stick

With an empty stick in, press **Set up this stick**.

Threeward creates your vault and shows you **12 words**.

### Step 3 — Write the 12 words down

This is the only time you will ever see them. They are not stored anywhere — not on the
stick, not on your PC, nowhere. If you lose them and your stick breaks, your passwords are
gone and nobody can recover them, including me.

Write them on paper, in order, numbered. Keep the paper somewhere you would keep a passport.

Tick **I have written them down**, then press **Continue**. (In the terminal app, press
**I have written them down**. Esc does nothing on this screen, so the words cannot vanish by
accident.)

### Step 4 — Choose a PIN

4 to 12 digits, typed twice. This is what you will use every day. **6 or more is much harder
to guess** — see [What it protects you from](#what-it-protects-you-from-and-what-it-does-not).
On Linux you can make Threeward insist on a longer one with the setting `pin.min_length`.

Press **Finish setting up**. There is a pause of about a second while your key is derived —
that pause is deliberate, and it is what makes the PIN safe. (The Windows app shows its lock
mechanism working while it happens.)

Your vault opens. You are done.

On Linux, if this PC has no TPM chip, or its chip has no lockout password, Threeward tells you
now. Both are explained in [What it protects you from](#what-it-protects-you-from-and-what-it-does-not).

---

## Every day after that

1. Plug your stick in
2. Open Threeward — on Linux, from your menu, or type `threeward` in a terminal
3. Type your PIN

It opens as soon as the last digit lands. No Enter needed.

**The four pins** (Windows app) are the four things being checked, and each one drops when that
thing is genuinely in hand: your stick, this PC's chip, your key, your vault. When you unlock
with your 12 words instead, the second pin stays up — because your phrase does not use this
PC's chip.

### If you type the PIN wrong

It tells you how many tries are left. After three wrong tries it starts making you wait
longer each time. After ten, the PIN switches off on that PC and you use your 12 words, which
switches it back on.

Your PC's chip counts wrong PINs too, on its own. After a lot of them — 32 on a normal Windows
PC, counting Windows Hello's as well — it rests, and forgives one wrong PIN every two hours.
On Linux the chip counts as well; how many it allows, and how long it rests, is up to the
chip's own settings. Threeward says so if that happens. Your 12 words still work straight away.

Nothing is deleted. Ever.

### Locking

- Press **Lock** any time (on Linux: **Ctrl+L**, in both apps)
- It locks itself after **5 minutes** of you not touching it

The band counts down — `locks in 4:12` — so it never surprises you. In the Windows app it is at
the bottom and turns brass in the last minute; in the Linux window app it is at the top.

**On Linux it also locks:**

- the moment you **pull the stick out**
- when your desktop **locks the screen** (GNOME and KDE both say when they do)

The time, and both of these, can be changed in the [settings](#settings-linux).

If you have changes you have not saved when it locks itself, it saves them first — as long as
your stick is still plugged in and the credential has a name. On Linux, if it could not save
them, the unlock screen says so.

### Screenshots and screen sharing

Threeward's windows on Windows show up as **black boxes** in screenshots, screen recordings and
screen sharing — Teams, Zoom, Discord, OBS, the Snipping Tool, Windows Recall — and in the Alt+Tab
and taskbar previews. On your own screen they look completely normal.

This is so a password you have revealed never ends up in a meeting or a recording by accident.

Some things cannot see Threeward while it does this:

- **Screen magnifiers** (Windows Magnifier's lens view, ZoomText, Fusion)
- **Someone helping you remotely** with TeamViewer, AnyDesk or similar
- **NVIDIA Instant Replay**, which pauses while Threeward is open

For any of those, close Threeward and open **Threeward (screen sharing allowed)** from the Start
menu instead. While it is running that way, the band at the bottom says *screenshots and
screen sharing can see this window*, so you do not forget.

Windows Remote Desktop is let through automatically — you do not need the other shortcut
for that.

**On Linux there are no black boxes.** A screenshot you take, or a screen you share, shows
Threeward like any other window — so hide a revealed password before you share. What Linux does
give you is Wayland: there, other programs cannot look at Threeward's window, or at the keys you
type into it, behind your back. See [`look.backend`](#settings-linux).

---

## Your credentials

This part is written for the Windows app. The Linux window app works the same way, with the
differences listed in [In the Linux window app](#in-the-linux-window-app) below. The terminal
app has [its own keys](#full-screen).

### Adding one

Press **Add credential**. Fill in what you have — you do not need all of it. A name is the
only thing required.

The little square next to the name becomes the site's real logo as soon as you type something
it recognises, like `github.com` or `steam`. Anything it does not recognise gets a coloured
letter instead, so every entry still has its own mark.

Press **Save**.

### Bringing them in from a browser or another password manager

1. In your browser or old password manager, **export your passwords as a CSV file** — the table
   below says where.
2. In Threeward, press **Import** and pick that file.
3. Look over the names it found, leave **Delete … afterwards** ticked, and press **Import**.

The Linux window app works the same way. In the terminal, type
`threeward import /media/you/STICK ~/Downloads/passwords.csv`: it shows what it found, asks
before it imports, then asks whether to delete the file.

Good to know:

- Nothing goes in until you press Import, and then it all goes in with one save.
- Anything already in your vault is skipped, so importing the same file twice is harmless.
- Threeward holds logins and notes. Cards, identities and folders stay behind — the window
  tells you how many.
- Nothing from a login is lost. The website address goes at the top of the notes. Two-factor
  secrets, extra usernames and custom fields go at the bottom.
- **The export file holds every password in plain text.** Leave the box ticked and Threeward
  deletes it once everything is safely saved. It does not go to the Recycle Bin (or the Linux
  Trash).
- Keep your old password manager until you have tried a few of your logins from Threeward.

| From | Where the export is |
|---|---|
| Chrome, Brave, Opera | Menu → Passwords and autofill → Google Password Manager → Settings → **Export passwords** |
| Edge | Menu → Passwords → **…** → **Export passwords** |
| Firefox | Menu → Passwords → **…** → **Export Passwords** |
| Safari / Apple Passwords (Mac) | Passwords app → File → **Export All Passwords to File** |
| Bitwarden | Web vault → Tools → **Export** → .csv |
| LastPass | Browser extension → Account → Fix a problem yourself → Export vault items → **Export data for use anywhere** |
| 1Password | **…** at the top of the sidebar → **Export** → CSV |
| KeePassXC | Database → Export → **CSV File** |
| KeePass 2 | File → Export → **KeePass CSV (1.x)** |
| Proton Pass | Settings → Export → **CSV** |
| Dashlane | Settings → Export data → **Export to CSV**. You get a ZIP — open it and pick `credentials.csv` |
| NordPass | Settings → Import and Export → **Export items** |

### Finding one

Type in the search box. It matches the site name, the username, the email **and** the notes —
so searching your email address finds every account using it.

### Changing one

Click it, change what you want, press **Save**. Save stays greyed out until you actually
change something.

To rename it, click the big title at the top of the panel and type.

### Copying a password

Press the **copy** button next to any field.

**The clipboard clears itself 20 seconds later.** You do not have to do anything. It only
clears if what is there is still what Threeward put there — anything you copied since is left
alone.

Every copy is also **marked as a secret**, so clipboard history keeps no copy of it: on Windows
it stays out of the clipboard history (Win+V) and the cloud clipboard.

**On Linux:**

- The window app marks every copy as a secret too, which KDE's and GNOME's clipboard managers
  respect by leaving it out of their history.
- The time is yours to choose: `clipboard.clear_after_seconds`, 20 unless you change it.
- **On Wayland, a window that is behind other windows is not allowed to clear the clipboard** —
  and after you copy, Threeward is behind, because you are pasting somewhere else. So Threeward
  uses wl-clipboard's tools, which can. Without wl-clipboard installed, the password is cleared
  the next time you click or press a key in Threeward, and the copy message tells you so.
- The terminal app always copies with `wl-copy` or `xclip`. Those cannot mark a copy as a
  secret, so a clipboard history tool, if you use one, may keep its own copy. It says so the
  first time you copy.
- Closing Threeward clears what it copied before it goes. Locking does not: copy a password,
  lock, then go and paste it — the timer carries on.

### Seeing a password

Press the **eye** button. The dots are always the same length, so nobody looking over your
shoulder can tell how long your password is.

### Making a strong password

Press the **circular arrow** next to the password. Threeward makes a new 20-character password
and shows it, so you can see it worked. Press it again for a different one.

**It is not kept until you press Save.** When you are changing a password on a website, copy the
new one, change it on the website, and only press Save once the website has accepted it. If the
website's change fails, click another credential and choose **Discard**: your old password is
still there.

The passwords use capitals, small letters, numbers and a few symbols that almost every site
accepts (`!#$%&*+-=?@_`). They leave out characters that are easy to mix up, like `0` and `O`,
or `1`, `l` and `I`. On Linux you can change the length (`generator.length`) and leave the
symbols out (`generator.symbols`).

### Deleting one

Press **Delete**. The footer asks you to confirm, right there. If you ignore it for 8 seconds
it backs out on its own.

### In the Linux window app

The same, with these differences:

| To | Do this |
|---|---|
| Search | Type in the search box at the top of the list, or press **Ctrl+F** |
| Add a credential | **Add credential**, or **Ctrl+N** |
| Save | **Save**, or **Ctrl+S** |
| Lock | **Lock**, or **Ctrl+L** |
| Copy | The **Copy** button by the username, email or password. **Ctrl+C** in one of those boxes copies the whole box, on the same timer. |
| See the password | **Show** (it becomes **Hide**) |
| Make a strong password | **Make a strong password**, under the password |
| Delete | **Delete**, then **Delete for good** — or **Keep it** |

- **The password box shows one dot per character**, so someone looking over your shoulder can
  see how long it is. (The terminal app's list always shows the same number of dots; its edit
  screen shows one per character too.)

- **There is no Discard.** Moving to another credential, locking, or closing the window saves
  what you typed — so a password you have just made is never lost, even if you forget to save.
  If an edit cannot be saved (it has no name, say), Threeward tells you and stays where you are;
  closing the window a second time throws that edit away. So make a new password only when you
  are ready to set it on the website. (The terminal app's **Cancel** does leave without saving.)
- There are no site logos yet.
- **Import** and **Back up** are at the top right, as on Windows — see
  [Bringing them in](#bringing-them-in-from-a-browser-or-another-password-manager) and
  [Backing up](#backing-up). Their file picker is Threeward's own, not your desktop's: the
  desktop's picker has to look inside a program to see who is asking, and Threeward does not let
  other programs look inside it.

---

## The terminal app (Linux)

`threeward` does everything from a terminal: full screen, driven from the keyboard, or one
command at a time.

### Full screen

Type `threeward` with nothing after it. It shows the same screens as the window app: plug in
your stick, set it up, write down your 12 words, set this PC up, type your PIN. **Tab** moves
between boxes and buttons, and **Enter** presses a button. The PIN opens your vault as soon as
its last digit lands (Enter works too).

With the vault open:

| Key | What it does |
|---|---|
| `/` | Search. Type, then **Enter**, the **down arrow** or **Esc** to go back to the list |
| `c` | Copy the password |
| `u` | Copy the username (or the email, when there is no username) |
| `r` | Show or hide the password |
| `n` | New credential |
| `e` | Edit the one you are on |
| `d` | Delete it — then `y` deletes, any other key keeps it |
| **Ctrl+L** | Lock |
| `q` or **Esc** | Quit |

The **up and down arrows** move through the list.

In the edit screen:

- **Ctrl+S** saves (or press **Save**)
- **Cancel** leaves without saving
- **Esc** does nothing — on purpose, so your typing is never lost by accident
- **Make a strong password** fills in a new one, and shows it
- **Show / hide** shows or hides the password
- **Ctrl+C** in the username, email or password box copies it, on the same timer as `c`

If it locks, or you quit, in the middle of an edit, what you typed is saved first, and it says
so. Quitting also clears anything it copied before it goes.

The vault locks after `lock.after_minutes` without a key pressed, when the stick is pulled out,
and when your desktop locks the screen — the same as the window app.

### Commands

Type `threeward` followed by one of these. The stick is the folder your desktop opened it at,
for example `/media/you/STICK` — `threeward find` shows it.

| Command | What it does |
|---|---|
| `threeward find` | Show every USB stick Threeward can see, and which one has Threeward on it |
| `threeward init <stick>` | Set up a fresh stick, and print your 12 words |
| `threeward enrol <stick>` | Set this PC up: your 12 words once, then choose a PIN |
| `threeward status <stick>` | What is on that stick, how this PC is set up, and how Threeward's [protections](#linuxs-extra-protections) stand |
| `threeward list <stick>` | Open the vault and show your credentials |
| `threeward add <stick>` | Open the vault and add one credential |
| `threeward import <stick> <file>` | Bring in a CSV exported from a browser or another password manager — see [Bringing them in](#bringing-them-in-from-a-browser-or-another-password-manager) |
| `threeward backup <stick> [folder]` | Save a backup file of your vault — into the folder you name (made if it is not there yet), or the one you are in. A name ending `.pv` is used as the file's own name. No PIN needed: the file is encrypted |
| `threeward forget` | Undo this PC's setup. The vault on your stick is untouched, and so is the spare copy here. |
| `threeward generate` | Print a new strong password |
| `threeward config` | Show every setting, where the file is, and anything wrong in it |
| `threeward config init` | Write a settings file with every setting explained |
| `threeward help` | Show this list |

Once this PC is set up, `list`, `add` and `import` ask for your PIN. Before that, and any time the PIN is
switched off, they ask for your 12 words.

Good to know:

- **`list` prints every password in plain text** in your terminal. Clear the screen afterwards.
- `add` shows what you type, the password too. The full-screen app hides it.
- `init` will not touch a stick that is already set up — that would throw its vault away.
- `forget` asks you to type `YES` first.

**Setting up from the terminal, start to finish:**

```
threeward find
threeward init /media/you/STICK
threeward enrol /media/you/STICK
```

Any setting can be changed for one run by adding `--set key=value`, as many times as you like:

```
threeward --set generator.length=32 generate
threeward-gui --set look.theme=dark
```

The terminal app runs on Windows too, if you build it yourself (the stick is then a drive, like
`"E:\"`). The Windows installer does not include it.

---

## Settings (Linux)

Both Linux programs read one plain text file: **`~/.config/threeward/config.toml`**. You do not
need it — without it, everything is at the values below.

- `threeward config` shows every setting, where the file is, and anything wrong in it.
- `threeward config init` writes the file, with every setting at its default and a line saying
  what it does. It never writes over a file that is already there.
- `--set key=value` on the command line changes a setting for that one run.
- Threeward reads the settings when it starts, so a change counts from the next start.

**A wrong value never stops Threeward starting.** A number outside its range is put back to the
nearest safe one, anything else wrong goes back to its default, and a name Threeward does not
know is pointed out as a likely typo. Each one is reported: in the terminal, and on the window
app's first screen.

The file looks like this — `[section]` lines, then `name = value`:

```toml
[lock]
after_minutes = 10

[look]
theme = "dark"
```

| Setting | Normally | Can be | What it does |
|---|---|---|---|
| `lock.after_minutes` | `5` | 1 to 240 | Lock after this many minutes without use |
| `lock.when_stick_removed` | `true` | `true`, `false` | Lock the moment the stick is pulled out |
| `lock.when_screen_locks` | `true` | `true`, `false` | Lock when your desktop locks the screen |
| `clipboard.clear_after_seconds` | `20` | 5 to 300 | Wipe a copied password after this many seconds |
| `generator.length` | `20` | 12 to 128 | How long a made password is |
| `generator.symbols` | `true` | `true`, `false` | Put `!#$%&*+-=?@_` in made passwords (a few sites refuse them) |
| `pin.min_length` | `4` | 4 to 12 | The shortest PIN set-up accepts |
| `sticks.extra_places` | `[]` | a list of folders | Folders to treat as a stick too, for example `["/mnt/usb"]` |
| `chip.use` | `"auto"` | `"auto"`, `"off"` | `"auto"`: this PC's TPM chip checks your PIN when there is one. `"off"`: never use it — your secret is then only as safe as your files |
| `look.theme` | `"system"` | `"system"`, `"dark"`, `"light"` | Colours of the window app. `"system"` follows your desktop |
| `look.font_size` | `13` | 9 to 32 | Text size in the window app |
| `look.backend` | `"auto"` | `"auto"`, `"wayland"`, `"x11"` | How the window app draws its window — see below |
| `linux.hide_memory` | `true` | `true`, `false` | Keep your other programs out of Threeward's memory — see below |
| `linux.block_network` | `true` | `true`, `false` | Stop Threeward opening network connections — see below |

**`look.backend` in plain words.** A Linux desktop draws windows one of two ways. **Wayland** is
the newer one, and keeps each program to itself: other programs cannot see Threeward's window,
or the keys you type into it. **X11** is the older one, and any program on the same screen can.
`"auto"` uses Wayland — unless a screen reader is on, because Threeward can only talk to screen
readers from X11. Then it uses X11, and tells you what that costs. `"wayland"` always uses
Wayland (the screen reader stays silent); `"x11"` always uses X11. On a desktop with no Wayland,
it uses X11 anyway.

**`linux.hide_memory` and `linux.block_network`** are Linux's extra protections. Both are on
unless you switch them off. What each one does, and what it does not do, is in
[Linux's extra protections](#linuxs-extra-protections).

The Windows app does not read these settings yet: there the clipboard always clears after 20
seconds, and it always locks after 5 minutes.

---

## Backing up

Press **Back up** (top right, once the vault is open) and save the file somewhere. In the
terminal: `threeward backup /media/you/STICK ~/Documents`.

That file **plus your 12 words** is a complete recovery. You do not need your stick or your
PC — just those two things.

**It is safe to put in OneDrive, Google Drive or Dropbox.** It is encrypted, and it does not
contain the USB secret, so a cloud breach gets a cloud provider nothing but noise.

> **Do not copy the whole stick to the cloud.** That would upload the USB secret along with
> the vault, which hands over one of your three guards. Use the Back up button, which writes
> only the safe part.

Threeward also keeps a **spare copy** of your vault on each PC automatically, updated every
time you unlock or save. That is what saves you if the stick snaps.


---

## When something goes wrong

### Threeward is a black box, or the person helping me cannot see it

That is the screen-capture protection working on Windows — see
[Screenshots and screen sharing](#screenshots-and-screen-sharing). Close Threeward and open
**Threeward (screen sharing allowed)** from the Start menu.

### "Your Threeward stick is not plugged in"

Plug it in. If it is already in, check it appears in File Explorer. A stick Windows cannot
read — one formatted for Linux or a Mac — gets no drive letter and Threeward cannot see it.

### On Linux, it keeps saying "Plug your Threeward stick in"

Threeward looks in `/media/you` and `/run/media/you`, where desktops open USB sticks, and in
`sticks.extra_places`. So:

- open the stick in your file manager once — some desktops only mount it then
- if you opened it somewhere else yourself (with `mount`, say), add that folder to
  `sticks.extra_places` in your settings
- `threeward find` shows exactly what Threeward can see

### "Threeward cannot reach this PC's TPM chip"

You are not in the `tss` group yet. Type `sudo usermod -aG tss $USER`, then log out and back in
(a new terminal is not enough). No PIN try was used.

If the message ends with another reason after a colon, or says Threeward "lost touch" with the
chip, Linux could not open the chip or the chip did not answer. No PIN try was used either. Try
again; if it keeps happening, restart the PC.

### "No TPM chip checks your PIN on this PC"

This PC has no TPM chip, or `chip.use` is `"off"`. Threeward works, but this PC's secret is kept
in a file only you can read, and only Threeward counts wrong PINs. If the PC does have a chip,
check it is switched on in the PC's firmware settings, set `chip.use = "auto"`, then
`threeward forget` and set this PC up again.

### "This PC's chip has no lockout password"

Usual on a PC that only ever ran Linux. Someone who boots another system on this PC could wipe
the chip's count of wrong PINs. A PIN of 6 or more digits protects you far better — see
[What it protects you from](#what-it-protects-you-from-and-what-it-does-not).

### On Linux, a copied password stays on the clipboard

You are on Wayland without wl-clipboard. Install it (`sudo apt install wl-clipboard`, or your
system's version). Until then, the password is cleared the next time you click or press a key in
Threeward.

### The terminal app says "No clipboard reachable from here"

Install wl-clipboard (Wayland) or xclip (X11). Over SSH there is no desktop clipboard to reach.

### On Linux, the first screen shows "Protection:" or "Settings:"

Something in your settings was wrong and was put back to a safe value, or one of
[Linux's extra protections](#linuxs-extra-protections) could not be switched on. It says which,
and why. Threeward works either way.

### I forgot my PIN

Press **Use my 12 words instead** on the unlock screen. Type them in. You are back in, and
the PIN is switched back on.

### I lost my stick / it broke / it was stolen

In the window app — Windows or Linux — press **Stick lost, stolen or broken?** at the bottom of
the unlock screen.

It walks you through five steps:

1. **Where your credentials come from** — your stick if it is here, otherwise the spare copy
   on this PC, or a backup file you point it at. It picks whichever is newest.
2. **Your current 12 words**
3. **Which stick to use from now on** — plug in a new one and pick it
4. **A PIN for this PC**
5. **Done** — you get **new** 12 words, and a list of every password that was on the old stick

**Write the new 12 words down. The old ones stop working.**

The old stick becomes a dead key the moment this finishes, even if somebody else has it.

The terminal app cannot do this. Use the window app, `threeward-gui`.

### Why does it want me to change my passwords after a theft?

Because whoever took your stick may have copied the encrypted file off it. They cannot open
it — but if they ever also got your PIN and your PC, those old passwords would be exposed.
Changing them closes that off for good. The list is there to tick off as you go.

### "The vault on this stick is older than the one this machine last saw"

Somebody has put an old copy of your vault back, which would quietly undo password changes.
Threeward refuses to open it.

If you did this yourself — restored an old backup on purpose — use your 12 words, which skips
the check.

### "This stick was re-keyed after this PC was set up"

The stick's keys are not the ones this PC was set up with. Type your 12 words to set this PC up
again — the newest ones you wrote down. There are two ways to get here:

- **You replaced the stick on a different PC.** Use the new 12 words you got then.
- **Replacing the stick stopped part-way** — the stick was pulled out, say. No new words were
  shown, so your old 12 words are still the right ones. Set this PC up with them, then press
  **Stick lost, stolen or broken?** again to finish the job.

### "This vault file is damaged, so it cannot be opened"

The part of the file that holds the way in for your 12 words cannot be read — the stick, or the
disk the file is on, has damaged it. Your passwords are not lost if you have another copy. Press
**Stick lost, stolen or broken?** and use the spare copy on this PC, or press **Use a backup file
instead**. No PIN try is used.

### I reinstalled Windows or Linux / replaced the motherboard / cleared the chip

The TPM secret was tied to that machine and is gone. Use your 12 words to set the PC up
again and choose a new PIN. Your vault is untouched.

### Threeward will not open at all

Your vault is still there. In order:

1. Try your **12 words** instead of the PIN
2. Try the **spare copy** — in the window app, press **Stick lost, stolen or broken?**, which
   finds it
3. Try a **backup file** — the same screen has **Use a backup file instead**

---

## Using a second PC

1. Plug your stick into the other PC
2. Open Threeward — it says **Set this PC up**
3. Type your 12 words once
4. Choose a PIN for that PC — it can be different

Each PC gets its own PIN and its own TPM secret. They do not share anything except the stick.
It does not matter whether the second PC runs Windows or Linux. On Linux you can also do it from
the terminal: `threeward enrol /media/you/STICK`.

If you only want to get in once, without setting that PC up, press **Just open my vault with my
12 words** on the **Set this PC up** screen.

---

## Updating and removing

**Threeward never checks for updates on its own, because it never contacts anything.** That
is the same promise that keeps your vault private, and it applies here too.

So updating is something you do, not something that happens to you.

**On Windows**, download the new setup file and run it. It installs over the top. You do
**not** need to uninstall first. (When the planned Microsoft Store version arrives, Windows will
keep that one up to date for you. The Store does the talking; Threeward still never opens a
connection itself.)

**On Linux**, download the new `.tar.gz`, unpack it, and run its `./install.sh`. It puts the new
programs over the old ones.

**Your vault, your PIN and your licence all survive an update.** Only the programs are
replaced. Your stick is never touched, and neither is this PC's set-up: `%USERPROFILE%\PassVault`
on Windows, `~/.local/share/threeward` and your settings on Linux.

To see which version you have on Windows, press the button in the top bar — the one showing
your name or "Free version". The version is on the right of the band at the top. On Linux, type
`threeward help` - it is on the first line.

### Removing it

- **On Windows**, uninstall Threeward as you would any program. It tells you where your data
  is, and leaves it.
- **On Linux**, run `./uninstall.sh` from the folder you unpacked (unpack the download again if
  you deleted it). It removes the two programs, the menu entry and the icon — nothing else.

**Removing Threeward never deletes your vault, this PC's set-up or your settings.** That is on
purpose — the spare copy is a backup, and an uninstaller should never quietly destroy a backup.
Delete those folders yourself only if you are sure you no longer need them.

### The honest part

Because nothing phones home, **there is no way to tell you about an important fix.** If a
security problem is ever found and fixed, you will only learn about it by looking.

That is a real cost of building it this way, and it is worth knowing rather than discovering.
Check for a new version now and then - once every few months is plenty.

---

## Screen readers

**On Windows**, Threeward works with screen readers, through Windows' own way of describing a
window to them. The 12 words are read one at a time, with their place: "Word 1 of 12: half".

**On Linux**, every box and button in the window app has a spoken name. But the toolkit it
is built with can talk to screen readers only from X11, not from Wayland (see
[`look.backend`](#settings-linux)). So when a screen reader is on, Threeward uses X11, and says
on its first screen what that costs: on X11, other programs can see its window and the keys you
type. If you would rather keep those hidden, set `look.backend = "wayland"` — the screen reader
will then not be able to read Threeward.

The terminal app's commands print plain text, so your screen reader reads them like anything
else in your terminal.

---

## The licence

**Threeward is free and open source**, under the GNU General Public License, version 3
(GPL-3.0), from version 1.1.0. Anyone can use it, read every line, build it, change it and share
it. The terms are in [LICENSE](LICENSE).

**The free version is complete and safe.** Unlimited credentials, the full encryption, your
12 words, backups, re-keying, importing from other password managers — none of that ever
costs money.

**A licence is one payment of £25.** Not a subscription. It buys the paid features and support:

- your name in the app, because you own it
- auto-type, more than one vault, the browser extension and sync — each as it is built
- help from me when something goes wrong

**On Windows**, press the button in the top bar — it says **Free version** until you own a copy,
then your name — and paste your licence in. **The Linux programs do not ask for a licence yet**:
there, the free version is all there is, and it is complete.

Your licence never expires, has no account, and is checked on your own machine. Nothing can
switch it off. It starts with `BEGIN PASSVAULT LICENCE` — Threeward's first name, kept so every
licence goes on working. See [LICENCE.md](LICENCE.md) for all of it, in plain words.

**Threeward has not had an independent security audit yet.** It has been built carefully, tested,
and its design attacked from several angles — but no outside expert has checked it so far. Found
a problem? [SECURITY.md](SECURITY.md) says how to tell me privately.

---

## Where your files live

**On your stick** (the folder is called `PassVault` — see the note at the top):

```
<stick>\PassVault\vault.pv       your encrypted vault
<stick>\PassVault\keyfile.pvk    the USB secret (52 bytes)
```

That is `E:\PassVault` on Windows, for example, and `/media/you/STICK/PassVault` on Linux.

**On each Windows PC:**

```
%USERPROFILE%\PassVault\machine.pvm   this PC's PIN setup, and its secret sealed by the TPM
%USERPROFILE%\PassVault\vault.pv      the spare copy of your vault
%USERPROFILE%\PassVault\licence.txt   your licence, if you have one
```

That is `C:\Users\<you>\PassVault`. Paste `%USERPROFILE%\PassVault` into File Explorer's
address bar to get there. Versions before 1.0.2 kept it in `%LOCALAPPDATA%\PassVault`,
with a `device.bin` beside it; Threeward moves it on its own the first time the new version
starts, and folds `device.bin` into `machine.pvm` the first time you type your PIN.

**On each Linux PC:**

```
~/.local/share/threeward/machine.pvm   this PC's PIN setup, and its secret sealed by the TPM
                                       (with no TPM, the secret itself)
~/.local/share/threeward/vault.pv      the spare copy of your vault
~/.config/threeward/config.toml        your settings, if you made the file
```

Only you can open `~/.local/share/threeward`. If you have set `XDG_DATA_HOME` or
`XDG_CONFIG_HOME`, they are there instead.

**Removing Threeward does not delete any of this.** See [Removing it](#removing-it).

---

## Linux's extra protections

Linux lets a program protect itself in ways Windows does not, so on Linux Threeward does two
more things. Both are on unless you switch them off in the [settings](#settings-linux). If Linux
will not do one of them, Threeward says so on its first screen (or in the terminal) and carries
on.

### `linux.hide_memory` — your other programs cannot read Threeward's memory

- **First, Threeward restarts itself, in place**, before anything else happens. .NET, which
  Threeward is built with, normally opens a debugging door through which any program of yours
  could load its own code into Threeward. Only a restart can shut it, so Threeward restarts with
  it shut. (Started from the menu, it is shut from the start.)
- **Then it marks itself "undumpable".** Your other programs cannot read its memory, or attach
  to it the way a debugger does, and Linux writes no crash dump of it — a crash dump would hold
  your passwords, in a folder you can read.
- It also warns you if a program is already attached to it, or if something was set up to load
  extra code into it as it started.

**What it does not cover:**

- **The clipboard tools Threeward starts** (wl-clipboard or xclip). They are ordinary programs.
  While one runs, your other programs could read what passes through it — a password on its way
  to the clipboard. Your PIN is not among them: Threeward speaks to your PC's chip itself, with
  no other program in between.
- **A program running as root.**
- **Anything that already controls your desktop session** — it can read your keys, your screen
  and your clipboard, whatever Threeward does.

### `linux.block_network` — Threeward cannot open network connections

Threeward never needs the network. So it puts a **seccomp filter** on itself — a list of rules
the Linux kernel checks every time a program asks it for something — and from then on it cannot
open a network connection. The clipboard tools it starts get the same rule.

**What it does not cover:** programs Threeward talks to on your own PC, through local
connections that never leave it (D-Bus, systemd, your desktop), could still reach the network. So this **stops mistakes, not
code set on stealing**.

It is left off, and Threeward says why, only when your screen really is reached over the
network: forwarded over SSH.

### Checking how it stands

`threeward status /media/you/STICK` starts with how things really are right now — asked of
Linux, not read from your settings:

- **memory** — hidden from your other programs, or readable
- **network** — blocked, or open
- **attaching** — whether your other programs may attach to programs of yours, from the Linux
  setting `kernel.yama.ptrace_scope`. At `0`, they may attach to any of them, Threeward's helper
  tools included. Above `0`, at most a program's own parent may.

---

## What it protects you from, and what it does not

**It protects you from:**

- Someone stealing your stick — it is useless without your PC and your PIN
- Someone stealing your laptop — useless without your stick
- Someone copying your vault file — it is encrypted, and the phrase behind it is 128-bit
- A cloud breach — there is no cloud
- Someone putting an old copy of your vault back to undo a password change
- Someone with your PC *and* your stick guessing your PIN — your PC's chip counts wrong PINs
  itself, so trying them all takes years
- A password turning up in a screen share, a recording or a screenshot by accident (Windows)
- Clipboard history keeping a copy of your passwords — on Windows, and with KDE's and GNOME's
  clipboard managers on Linux (but not for copies made by the Linux terminal app)
- On Linux, your other programs reading Threeward's memory, and Threeward itself reaching the
  network by mistake

**It does not protect you from:**

- Someone taking **your PC and your stick together** who also has **admin rights** on your PC
  (root on Linux). They can reset the chip's count of wrong PINs, and then only your PIN's length
  stands in the way. A 4-digit PIN falls quickly; 6 or more takes far longer. Or someone who
  simply learns your PIN.
- On Linux, the chip usually has **no lockout password**, so someone who boots another system on
  your PC could reset that count too. Threeward tells you when that is so. A longer PIN is the
  answer.
- On a PC **with no TPM chip** (or with `chip.use = "off"`), this PC's secret is only as safe as
  your files, and only Threeward counts wrong PINs. Threeward tells you.
- **Malware on your PC while the vault is open** — it can read everything on screen. Every
  password manager in the world shares this. That includes the screen-capture protection on
  Windows: it stops accidents, and a program already running on your PC can switch it off. On
  Linux, the [extra protections](#linuxs-extra-protections) keep your other programs out of
  Threeward's memory — but not out of the clipboard tools it starts, and not a program running
  as root or one that already controls your desktop.
- **On Linux with a screen reader on**, Threeward uses X11, where other programs can see its
  window and your keys — unless you choose `look.backend = "wayland"`.
- **Losing your 12 words and your stick at the same time.** Nobody can help you then. Not me,
  not anyone. That is the point.

**Nobody has audited Threeward yet.** It is open source, so anyone can check it — but no
independent security review has been done so far.

The full reasoning, including the things deliberately not built and why, is in
[DESIGN.md](DESIGN.md).
