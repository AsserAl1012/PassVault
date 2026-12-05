# Threeward — how it works

Plain-words spec. Every app — Windows, Linux and the iPhone — must follow the file format here
exactly, or a vault saved on one won't open on another. **The file format is frozen** — changing
it later means breaking every app at once, at the worst possible moment (someone's recovery).
The Linux part near the end describes how this PC's side works there; that can change with the
code, as long as the format does not.

---

## The name

Threeward was called **PassVault** until version 1.0.2. Version 1.1.0 is the first under the new
name. Threeward means "three guards": your USB stick, your PC's security chip (TPM) and your PIN.

Only what people see changed. **Threeward keeps its files in a folder called PassVault — its
first name** — so nothing breaks for anyone who already uses it:

- the `PassVault` folder on every stick, and the file names inside it;
- `%USERPROFILE%\PassVault` on Windows — this PC's set-up and the spare copy of the vault;
- the chip key names on Windows (`PassVault.DeviceKey`, `PassVault.Making.…`);
- the licence's text markers (`-----BEGIN PASSVAULT LICENCE-----`), so every licence already
  issued still verifies;
- the magic bytes (`PVLT`, `PVKF`, `PVDS`) and the `pv1:` strings below — they are the format;
- the code's own name: namespaces (`PassVault.Core`…), project folders (`src/PassVault.*`),
  `PassVault.sln`, `installer/PassVault.iss`, the brand files (`brand/passvault*`), and the
  variables `PASSVAULT_CONFIG` and `PASSVAULT_STICKS`.

Linux was not released before the new name, so its folders use it: `~/.config/threeward` and
`~/.local/share/threeward`.

---

## The short version

There is one **master key**. The vault of passwords is encrypted with it. The master key
itself is never stored in the clear — it's locked away twice, so there are two ways in:

1. **Daily way**: your USB stick + a secret held by your PC's chip + your PIN (4 to 12 digits).
2. **Recovery way**: your 12-word phrase. Works on any machine, even with the stick gone.

Lose the stick, use the words. Lose the PC, use the words. Lose the words *and* the stick,
you lose everything — that's the whole point.

Nothing is ever sent anywhere. No accounts, no telemetry, no cloud. The vault lives on your stick
and on the PCs you set up, and nowhere else.

---

## The three ingredients for the daily unlock

| Ingredient | Size | Where it lives | Can a thief get it? |
|---|---|---|---|
| USB secret | 32 bytes | plain file on the stick | Yes, if they hold the stick |
| Device secret | 32 bytes | sealed in your PC's TPM chip | No — it can't leave that machine |
| PIN | 4 to 12 digits | your head | No |

All three are needed. The USB secret is stored in plain sight on the stick on purpose —
we assume a thief who holds the stick for one minute has it. It's a *token you carry*,
not a secret. The real protection is that it's useless without the other two.

**Why the TPM matters:** without it, a thief who steals your laptop bag (stick *and* PC
together) only needs to guess 4 digits — 10,000 tries, done offline, same afternoon. With
the TPM, the unlock can only happen on that physical machine, so copying the folder or
imaging the disk gets them nothing.

**The chip also checks the PIN** (since 1.0.2). The device secret is sealed with a chip key
that will only work when given the PIN, and the chip counts wrong PINs itself — on a normal
Windows PC, 32, then one more every two hours. So even with the PC and the stick in hand, a
thief cannot just try the 10,000 PINs: that takes years. Before 1.0.2 the chip released the
secret without asking and only the app counted wrong tries, so skipping the app made it a few
hours' work. The limit that remains: someone with admin rights on that PC can reset the chip's
count, and then only the PIN's length stands in their way — which is why it can be up to 12
digits.

**On Linux the chip does the same job** (since 1.1.0), and Threeward speaks to it directly — see
[Linux](#linux) below. One difference: Windows gives the chip a lockout password, and Linux
distributions do not. So on a PC that only ever ran Linux, anyone who can reach the chip (root,
or someone who boots another system on that PC) can wipe its count of wrong PINs. Threeward
checks for this and says so.

**The cost:** if the TPM is cleared, the motherboard is replaced, or Windows (or Linux) is
reinstalled, that machine's PIN slot is dead. You then use your 12 words to set the machine up again.

---

## Files

### `vault.pv` — the vault itself

Lives on the USB stick **and** is mirrored onto every PC you set up. Also exportable as a
backup file. It's encrypted, so extra copies are safe copies.

```
"PVLT"            4 bytes, magic
formatVersion     uint16, little-endian, = 1
headerLength      uint32, little-endian
header            headerLength bytes of UTF-8 JSON
body              nonce(12) || ciphertext || tag(16)
```

The header JSON:

```json
{
  "formatVersion": 1,
  "vaultId": "<base64, 16 random bytes, never changes>",
  "epoch": 1,
  "revision": 1,
  "kdf": { "algo": "argon2id", "iterations": 3, "memoryKiB": 65536, "parallelism": 1, "outputBytes": 32 },
  "slots": [ { "name": "recovery", "salt": "<base64, 16 bytes>", "blob": "<base64>" } ]
}
```

- **epoch** goes up by 1 every time you re-key after a theft.
- **revision** goes up by 1 every time you save.
- Every PC and phone remembers the highest epoch and revision it has ever seen, and
  **refuses anything lower**. Without this, anyone with 20 seconds at your stick can put
  an old vault back — and the password you rotated after a breach is quietly the old one again.

### `keyfile.pvk` — on the USB stick

```
"PVKF" (4) || stickId (16 random bytes) || usbSecret (32 random bytes)
```

Not encrypted. The stick ID is only used to print a friendly "that is not your stick"
message — **never** as key material.

### `machine.pvm` — on each PC (never on the stick, never in the cloud)

In `%USERPROFILE%\PassVault` on Windows and `~/.local/share/threeward` on Linux, next to the
spare copy of the vault. Holds that machine's PIN slot, the failed-attempt count, the PIN's
length (so the unlock screen opens on the last digit), the highest epoch/revision seen, and the
device secret, sealed (`device`, base64). Keeping this off the stick is what makes stick-theft safe: the
thief has no blob to test PIN guesses against.

The PIN slot and the sealed secret it needs are in **one file, written in one go**. Until
1.0.2 the secret had a file of its own, `device.bin`: a crash between writing the two could
leave them from two different set-ups, and then no PIN would ever open.

### The sealed device secret

`"PVDS" || kind(1) || payload`:

| kind | payload | |
|---|---|---|
| 2 | keyLength(2) \|\| chip-wrapped key \|\| sealed secret | 1.0.2 on: the chip's key travels with it and needs the PIN |
| 1 | the secret sealed by Windows (DPAPI) for this account | a PC with no TPM 2.0 |
| 0 | the secret sealed with the named key `PassVault.DeviceKey`, no PIN | before 1.0.2 only |
| 3 | pubLength(2) \|\| public part \|\| private part | Linux, 1.1.0 on: an object sealed by this PC's chip; it needs the PIN |
| 4 | the secret itself | Linux with no TPM, or `chip.use = "off"`: kept in a folder only you can read |

Lengths are little-endian, as everywhere else. Kinds 3 and 4 are explained under [Linux](#linux).
A sealed secret made on one kind of PC does not open on the other — and never has to, because
`machine.pvm` never leaves the PC it was made on.

The chip-wrapped key (`OpaqueKeyBlob`) only loads on the chip that made it. Keeping it here,
not in Windows' own key folder under AppData, is what lets a Microsoft Store install survive
uninstalling: the Store deletes an app's AppData on uninstall.

**Set-ups from before 1.0.2** keep it in `device.bin`, as kind 0 — or kind 1 where 1.0.1 failed
to use a chip that was there. The first right PIN moves it into `machine.pvm`, seals it with
the chip if the PC has one, deletes `device.bin`, and deletes the no-PIN key
`PassVault.DeviceKey`. While that key exists, any old `device.bin` — in the old folder, or in a
backup — still opens without a PIN. If any step fails, the vault opens anyway and the next
unlock tries again.

**When the chip says no.** A wrong PIN comes back as `NTE_PERM`, and the chip counts it. Any
other refusal *after the key has loaded* means the chip is there but will not check just now
(resting after too many wrong PINs, or busy): the app gives that try back and suggests the
12 words. Only a key that will not load at all (chip cleared, board replaced) or a damaged
secret means "set this PC up again".

The files live in `%USERPROFILE%\PassVault` — not AppData, for the same reason, and not
Documents, which Windows 11 backs up to OneDrive. Versions before 1.0.2 used
`%LOCALAPPDATA%\PassVault`; the app moves it across once. While this PC is still set up only
in the old folder (the move failed, or a folder with the new name was already there), the old
one is used.

On Linux the files live in `~/.local/share/threeward` (`$XDG_DATA_HOME`), where Linux keeps each
program's data. Linux never had an old place, so nothing moves. Linux makes a new folder
readable by everyone unless told otherwise, so Threeward makes this one yours alone (`0700`) —
and puts it right if it already exists.

---

## Encryption

**AES-256-GCM**, always. Every sealed blob is `nonce(12) || ciphertext || tag(16)` —
this matches Apple CryptoKit's combined format, so iOS needs no byte-shuffling.

- A **fresh random 12-byte nonce on every single encryption.** Never a counter. A counter
  plus any backup or restore repeats a nonce, and a repeated nonce with the same key leaks
  the contents of both files and lets someone forge a fake vault.
- On .NET 9 and later, always `new AesGcm(key, tagSizeInBytes: 16)`.

### What gets authenticated alongside what (the "AAD")

| Sealed thing | AAD |
|---|---|
| vault body | the exact header bytes, as read from the file |
| recovery slot | `pv1:slot:recovery:<vaultId>` |
| PIN slot | `pv1:slot:pin:<vaultId>:<machineId>` |

The header is authenticated **as the exact bytes on disk**, never re-encoded — .NET and
Swift do not write identical JSON. This is what stops someone editing `memoryKiB` from
65536 down to 8 and making your PIN guessable at a speed we assumed was impossible.

Each unlock path opens **exactly one named slot**. We never loop over slots trying each
one until something works — that's how wrong-key-still-decrypts bugs get in.

---

## Key derivation — Argon2id

Settings are read from the header, not from constants in the code:

```
algo = argon2id, iterations = 3, memory = 65536 KiB (64 MiB), parallelism = 1,
salt = 16 bytes, output = 32 bytes
```

> **Watch the units.** Konscious on Windows and Linux takes memory in **KiB** (65536).
> libsodium on iOS takes it in **bytes** (67108864). Get this wrong and both sides still
> "work" while one is a thousand times weaker. `parallelism` must be 1 and the salt
> exactly 16 bytes, or libsodium can't reproduce the key at all.

### Recovery slot

```
key   = Argon2id(password = UTF-8 of the normalised phrase, salt = slot salt)
blob  = Seal(key, masterKey, aad = "pv1:slot:recovery:<vaultId>")
```

### PIN slot

```
input = usbSecret(32) || deviceSecret(32) || pin as 4 to 12 ASCII digits   <- 68 to 76 bytes, plain concatenation
key   = Argon2id(password = input, salt = slot salt)
blob  = Seal(key, masterKey, aad = "pv1:slot:pin:<vaultId>:<machineId>")
```

Plain concatenation still reads back only one way: both secrets are always exactly 32 bytes, so
the PIN is everything after them. A 4-digit PIN gives exactly the 68 bytes it always did, so
every PIN slot made before longer PINs, and `tests/vectors.json`, are unchanged.

Plain concatenation of fixed-length parts, **not** Argon2's "secret" parameter —
libsodium on iOS doesn't have that parameter, so it isn't portable.

---

## The 12-word phrase

Standard **BIP-39, 12 words, English**. 128 bits of entropy. The app generates it —
**the user never picks their own words**, because twelve self-chosen English words are
weak enough to guess.

The phrase is turned into a key from **the typed text**, not from the raw bits:

```
lowercase -> trim -> collapse runs of whitespace to one space -> NFKD normalise -> UTF-8
```

Example: `abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about`

**Why 12 and not 10:** BIP-39 only defines 12/15/18/21/24 words. At 12 there's a built-in
checksum, so if you mistype one word the app can tell you *"word 7 isn't a real word"*.
At 10 there is no checksum — a typo and a wrong phrase look identical, so the app can only
say "wrong", and you'd give up on a vault that was perfectly recoverable. Also 12 words
means standard test vectors and a ready-made library on both platforms instead of
hand-rolled bit-packing written twice.

---

## Things we deliberately do NOT build

These sound protective and aren't. Each was considered and dropped on purpose:

- **Deleting a stolen USB's contents remotely.** A USB stick has no processor, no clock
  and no radio. Nothing runs on it. This is not possible for anyone, at any price.
- **Locking the keyfile to the drive's serial number.** The serial is readable by anyone
  holding the drive and sits in any disk image, so it hides nothing. Meanwhile cheap sticks
  ship with blank or duplicate serials, so it would push real owners into recovery.
- **An expiry date on the stick ("dead-man switch").** We'd check it inside our own app,
  against a clock the thief controls. A thief simply never runs our app — he reads the
  bytes directly. The only person it ever locks out is you, back from a long trip.
- **Wiping a revoked stick on sight.** It can only ever fire on *your* machines, never the
  thief's, and it destroys data on a trigger an attacker can pull.
- **"Securely erasing" anything on disk.** Wear levelling, the NTFS journal, shadow copies,
  File History, and on Linux the file system's journal and snapshots all make that claim false.
  Destruction only means something when it's a key the hardware really erases — which is what
  the TPM gives us.

### What we do instead when a stick is stolen: re-key

Enter your 12 words on a machine you still have. The app mints a brand-new master key, a
new USB secret and a new 12-word phrase, writes them to a fresh stick, and bumps the epoch.
The new keyfile goes on first and the new vault last: a stick pulled out in between still holds
the old vault, which the 12 words already written down still open. The old stick is a dead key
from the moment the new vault lands. The app then shows you every entry that was
on the stolen stick with a tick-box, so you can work through changing those passwords —
because the honest truth is a thief who held your stick may have copied the ciphertext,
and if he ever gets your PIN and your PC, those old passwords are exposed.

---

## Linux

New in 1.1.0. Two programs, both built on the same core as the Windows app
(`src/PassVault.Core`), so the vault, the stick, the crypto and the 12 words above are the very
same code. A stick set up on Windows opens on Linux and back, as long as both can read its file
system. Only this PC's side is different: the chip, the folders, the clipboard and the
protections.

| Program | Project | What it is |
|---|---|---|
| `threeward` | `src/PassVault.Cli` | The terminal app. Commands (`init`, `enrol`, `status`, `list`, `add`, `find`, `forget`, `generate`, `config`, `config init`, `--set key=value`), and full screen (Terminal.Gui) when run with nothing after it. Also runs on Windows. |
| `threeward-gui` | `src/PassVault.Linux` | The window app. Avalonia, on Wayland first. |

Both need the user in the `tss` group to reach the chip, and wl-clipboard (Wayland) or xclip
(X11) for the clipboard.

### Where things live

| | |
|---|---|
| `~/.local/share/threeward/` (`$XDG_DATA_HOME`) | This PC's set-up (`machine.pvm`) and the spare copy of the vault. Yours alone (`0700`). |
| `~/.config/threeward/config.toml` (`$XDG_CONFIG_HOME`) | The settings, if you made the file. `PASSVAULT_CONFIG` points elsewhere. |
| `PassVault/` on the stick | Exactly as on Windows. |

**Finding sticks.** Windows says which drives are removable. Linux does not, reliably — but
desktops mount USB sticks under `/media/USER` (Ubuntu, Debian) or `/run/media/USER` (Fedora,
Arch), and that is what their file managers show as removable, so that is what counts. Discs
are skipped: a CD, a DVD or an installer's ISO is mounted there too, and was once offered as an
empty stick to set up. Anything else — a stick mounted somewhere unusual, a test folder — goes
in `sticks.extra_places` (or `PASSVAULT_STICKS`, folders separated by `:`).

### The chip: `LinuxChip`, spoken to directly

Same job as on Windows: the secret is sealed so the chip only gives it back for the right PIN,
and the chip counts wrong PINs itself. Threeward **speaks to the chip itself**: it opens
`/dev/tpmrm0` and writes TPM 2.0 commands to it — six kinds, built by a few dozen lines in
`LinuxChip`. No other program is started, so the PIN and the secret pass through nothing but
Threeward and the chip.

Up to 1.1.0 this went through tpm2-tools, the standard command-line tools. While one of them
ran, your other programs could read the PIN passing through it — `hide_memory` covered Threeward,
not the programs it started — and while a PC was being set up, the PIN sat for a moment in a
private file. Both are gone.

**Setting up (sealing):**

1. **Make the parent key.** `TPM2_CreatePrimary` under the owner hierarchy: an elliptic-curve
   key (ECC, curve NIST P-256), SHA-256, with these attributes:
   `restricted|decrypt|fixedtpm|fixedparent|sensitivedataorigin|userwithauth|noda`.
   - It is **made again from the chip's own seed every time**. The same template always gives
     the same key, so nothing has to be kept for it — no key file on disk, no key stored in the
     chip. Clearing the chip changes the seed, and everything sealed under the old one is gone,
     which is the point.
   - The template is **byte for byte the one tpm2-tools sent** for 1.1.0, so set-ups made then
     still open. A test seals with the tools and opens with Threeward to prove it.
   - **ECC, not RSA**, because an RSA parent takes seconds to make on a real chip.
   - **`noda`** ("no dictionary attack") puts the parent outside the chip's lockout. The parent
     has no password, so lockout guards nothing on it. Without `noda`, a chip resting after too
     many wrong PINs refused to make the parent at all — and that read as "the chip was cleared,
     set this PC up again". The secret under it, which needs the PIN, stays inside the lockout.
2. **Seal the secret.** `TPM2_Create` under that parent, with the 32-byte secret as the object's
   data and **the PIN as the sealed object's own password** (its "auth value"). Its attributes
   are `fixedtpm|fixedparent|userwithauth`, as tpm2-tools made it. It is not `noda`, so every
   wrong PIN given to it is counted by the chip.
3. **Keep the two halves.** The chip hands back a public part and a private part. The private
   part is encrypted by the parent, so only this chip can load it. Both go into `machine.pvm` as
   kind 3: `pubLength(2) || public part || private part` — the same bytes tpm2-tools wrote to its
   two files, so the format did not change.
4. **Prove it.** The secret is opened again with the PIN before it is trusted. As on Windows, a
   PC with a chip never falls back to something weaker: a failure is an error to show.

**Every unlock (opening):** make the parent again, `TPM2_Load` the two halves under it, then
`TPM2_Unseal` with the PIN. Then `TPM2_FlushContext` for both. `/dev/tpmrm0` would drop them anyway
when Threeward lets go of it; a chip with no resource manager in front — the tests' software
TPM — would not.

**The PIN goes in a password session** (`TPM_RS_PW`): inside the command itself, from Threeward's
memory straight to the chip. tpm2-tools sent it the same way.

**What the chip's answers mean.** Every answer carries the TPM's own response code. Three
warnings — yielded (`0x908`), testing (`0x90A`) and retry (`0x922`) — mean "I did nothing, send it
again", so Threeward does, up to five times in all, as the library under tpm2-tools did. (swtpm
answers "retry" to the first unseal after it starts; before Threeward sent it again, that read as
"not now".) Any other code decides:

| Where it stops | What it means | What the user gets |
|---|---|---|
| Making the parent | The chip will not answer just now. Never "cleared": the parent is made from the seed even on a cleared chip. | "Not now" — the PIN try is given back |
| `TPM2_Load`, a TPM warning (`0x9xx` — lockout `0x921`, busy) | The chip is fine and will answer later | "Not now" — try given back |
| `TPM2_Load`, any other refusal | Only the chip that sealed it can load it. This one was cleared, or it is another PC. | "Set this PC up again with your 12 words" |
| `TPM2_Unseal`, `TPM_RC_AUTH_FAIL` (`0x8E`) or `TPM_RC_BAD_AUTH` (`0xA2`) | A wrong PIN, counted by the chip | "Wrong PIN", with the tries left |
| `TPM2_Unseal`, anything else | Resting after too many wrong PINs, or busy. The object loaded, so it is the right chip — never "set up again". | "Not now" — try given back |
| `/dev/tpmrm0` will not open: permission denied | You are not in the `tss` group | `sudo usermod -aG tss $USER`, then log out and in — no try spent |
| `/dev/tpmrm0` will not open for another reason, or stops answering | Nothing reached the chip, or it did not answer | What Linux said — no try spent |

The two wrong-PIN codes are "format-one" codes (bit 7 set), where the low byte holds the error
whichever session or handle it was reported against — so only the low byte is compared.

**Nothing on disk.** There are no working files: each command is built in Threeward's memory,
written to the chip in one piece, and the answer read back the same way.

**Why `/dev/tpmrm0`.** It is the kernel's resource manager for the chip: several programs can
share it, and it tidies up after each one. Threeward opens it and nothing else. tpm2-tools, left
to themselves, tried one place after another — after this PC's chip, a software TPM on
`127.0.0.1:2321`, where any other account on the PC could listen — so 1.1.0 had to pin them to
the device with `TPM2TOOLS_TCTI`. That setting means nothing to Threeward now.

**The lockout password.** Threeward asks the chip (`TPM2_GetCapability`, property
`TPM_PT_PERMANENT`, its `lockoutAuthSet` bit) whether it has one. With none — usual on a PC that only ever ran Linux — it says so after set-up and in
`threeward status`: someone who boots another system on this PC could wipe the count of wrong
PINs, and a PIN of 6 or more digits protects far better. Said, never hidden.

**No chip.** With no `/dev/tpmrm0`, or with `chip.use = "off"`, the secret is kept as it is
(kind 4) in `machine.pvm`, in the folder only you can read. Anyone who can read your files —
logged in as you, or holding your disk — gets it, and nothing but the app limits PIN guesses.
That is weaker, and Threeward says so at set-up and in `status`.

Set-ups made on Linux start out in today's format, so there is nothing to upgrade.

### One set of unlock rules: `Unlocker`

Both Linux programs — and the terminal app on Windows — decide the way into a vault with the
same code, `Unlocker` in `src/PassVault.Core/Machine/Unlocker.cs`. Each front end once had its
own copy of these rules, and each copy missed something: the re-keyed stick, the second stick,
which failures mean "set this PC up again". (The Windows window app still has its own, apart
from the re-key check and the damaged PIN slot check.)

- **What to offer.** `Look` checks what is plugged in and how this PC is set up, and answers one
  of: no stick, a new stick, set this PC up, the set-up is damaged, the stick was re-keyed since,
  the PIN is switched off, or ask for the PIN. A second stick with a vault on it is named, so the
  screen can say which one is in use. "Damaged" covers a PIN slot that cannot even be read, too
  (`KeyWrap.CanTry`, which needs no PIN): no PIN opens it, so the PIN box was a dead end, and on
  Windows, which has no `forget`, the PC could never be set up again.
- **The re-key check reads the vault file's header and the keyfile, and nothing else.** Reading
  the vault the full way also finishes a save left half-done — and asked every two seconds, it
  finished another app's save in the middle of it, which that app then reported as failed. A
  keyfile that is not the one this PC was set up with counts as re-keyed too: a re-key stopped
  between its two writes leaves that, and the PIN unlock refuses it before a try is counted.
- **The PIN.** `WithPin` counts the try before asking the chip (pulling the plug cannot rewind
  the count), then sorts out what came back. A wrong PIN says how many tries are left. "Not now"
  and "the chip cannot be reached" give the try back. Only what the chip's own step throws means
  the secret is gone for good, and only that says "set this PC up again" — a missing tool or a
  vault from a newer version once said it too, and setting up again then failed the same way,
  round and round. A key slot that cannot even be read says its file is damaged — never wrong
  words or a wrong PIN — and a damaged PIN slot gives the try back.
- **The honest notice.** `Weakness` says what the user should know about how well this PC
  guards the PIN: no chip, or a chip without a lockout password.
- **The screen lock.** GNOME and KDE tell logind when they lock the screen. Threeward asks about
  your desktop session — the one with the display — not whatever session started it. One started
  from SSH used to watch that session, and the vault stayed open behind a locked screen.

### Settings

One plain text file, `config.toml`, plus `--set key=value` on the command line for one run. The
terminal app (on both systems) and the Linux window app read it. The Windows window app does not
read it yet: there the clipboard always clears after 20 seconds and the other values are fixed.

- **Where:** `~/.config/threeward/config.toml` on Linux; next to this PC's set-up on Windows
  (`%USERPROFILE%\PassVault\config.toml`); or wherever `PASSVAULT_CONFIG` says.
- **Read as simple TOML** — `[sections]`, `key = value`, text, numbers, true/false and lists of
  text — by Threeward's own small reader. That is all these settings need, and it keeps
  third-party code away from them.
- **Nothing in it ever stops Threeward starting.** Every setting has a default and a safe range.
  A value outside the range is put back to the nearest safe one, a key Threeward does not know
  is pointed out as a likely typo, a key set twice says which line wins — and each is reported.
- `threeward config` shows every setting, where the file is, and anything wrong in it.
  `threeward config init` writes the file with every setting at its default and explained, and
  never writes over one that is there. The exact wording is `Settings.Template` in
  `src/PassVault.Core/Config/Settings.cs`.

| Setting | Default | Allowed | What it does |
|---|---|---|---|
| `lock.after_minutes` | 5 | 1 to 240 | Lock after this long without use |
| `lock.when_stick_removed` | true | true/false | Lock the moment the stick is pulled out |
| `lock.when_screen_locks` | true | true/false | Lock when your desktop locks the screen |
| `clipboard.clear_after_seconds` | 20 | 5 to 300 | Wipe a copied password after this long |
| `generator.length` | 20 | 12 to 128 | Length of a made password |
| `generator.symbols` | true | true/false | Include `!#$%&*+-=?@_` (a few sites refuse them) |
| `pin.min_length` | 4 | 4 to 12 | The shortest PIN set-up accepts — it can only ask for longer |
| `sticks.extra_places` | `[]` | list of folders | Folders to treat as a stick too, e.g. `["/mnt/usb"]` |
| `chip.use` | `"auto"` | `"auto"`, `"off"` | `"off"` never uses the chip — weaker |
| `look.theme` | `"system"` | `"system"`, `"dark"`, `"light"` | |
| `look.font_size` | 13 | 9 to 32 | |
| `look.backend` | `"auto"` | `"auto"`, `"wayland"`, `"x11"` | The Linux window app — see below |
| `linux.hide_memory` | true | true/false | See Linux protections |
| `linux.block_network` | true | true/false | See Linux protections |

### Linux protections: `LinuxProtection`

What Linux itself can add, both on unless switched off in `[linux]`. What could not be done is
said plainly on the first screen (or in the terminal) — none of it stops Threeward starting.

**`hide_memory`** — your other programs cannot read Threeward's memory or attach to it, and it
never leaves a crash dump (which would hold your passwords, in a folder you can read).

1. .NET opens a debugging socket, through which any program of yours can load code into a .NET
   program (a "profiler"). Only the environment turns it off (`DOTNET_EnableDiagnostics=0`) — no
   setting built into the program does (tested). So the very first thing both programs do is
   **start themselves again, in place**, with that set. The menu entry sets it from the start,
   so started from there no restart is needed.
2. Then Threeward **marks itself undumpable** (`prctl(PR_SET_DUMPABLE, 0)`): your other
   programs cannot read its memory or attach a debugger, and Linux writes no crash dump.
   The desktop's file picker (the XDG portal) is shut out too — it opens `/proc/PID/root` to
   see who is asking, and refuses when it cannot. So the window app uses Avalonia's own file
   picker, drawn inside Threeward: nothing outside learns which file was picked either.
3. Once the settings are read it tidies away the socket files the first start left behind, and
   reports anything that went wrong: the restart failed, Linux refused, a program is already
   attached (hiding does not throw out one that is already in), or `LD_PRELOAD`,
   `DOTNET_STARTUP_HOOKS` or `CORECLR_ENABLE_PROFILING` is set, which loads other code at start.

`hide_memory = false` gives the memory back after the settings are read. The debugging socket
stays shut either way.

**`block_network`** — Threeward cannot open network connections itself. It never needs to.
A seccomp filter (a list of rules the kernel checks on every system call) goes on every thread,
now and later, and the clipboard tools Threeward starts inherit it:

- `socket()` is refused for anything but local sockets (`AF_UNIX`: the desktop, D-Bus) and kernel
  ones (`AF_NETLINK`);
- `io_uring`, which can open sockets past the filter, answers "not there";
- calls made the 32-bit or x32 way, which would get round the rules, are refused.

It works on x86-64 and ARM64. It is left off, with the reason, when the screen is really reached
over the network: an X display forwarded over SSH (`DISPLAY=localhost:10.0`).

**What they do not cover — said in the settings file, in `status` and here:**

- **The clipboard tools Threeward starts** (wl-clipboard or xclip). They are ordinary programs.
  While one runs, your other programs can read what passes through it — the password on its way
  to the clipboard. The PIN is not among them: Threeward speaks to the chip itself (see
  [The chip](#the-chip-linuxchip-spoken-to-directly)). Up to 1.1.0 it went through tpm2-tools,
  and this gap covered the PIN too.
- **A program running as root**, or one that **already controls your desktop session** — it can
  read your keys, your screen and your clipboard whatever Threeward does.
- **`block_network` stops mistakes, not theft.** Programs Threeward talks to over local sockets
  (D-Bus, systemd, your desktop, the name lookup service) can still make connections for it.
  It stops careless code and accidents, not code that sets out to steal.

**`threeward status`** shows how it stands right now — asked of Linux, not taken from the
settings: whether the memory is hidden, whether a network socket can be opened, and whether your
other programs may attach to programs of yours (`kernel.yama.ptrace_scope`; at `0` they may
attach to any of them, Threeward's helper tools included).

### The clipboard

The promise is the same everywhere: what Threeward copies is gone after
`clipboard.clear_after_seconds`, and nothing else you copied is touched.

- **Only Threeward's copy is wiped.** At the set time the clipboard is read back, and cleared
  only if it still holds exactly what Threeward put there.
- **Cleared by copying nothing.** `wl-copy --clear` did nothing under WSL, whose bridge to the
  Windows clipboard kept the text; an empty copy works on every desktop.
- **The timer lives on the application, not the vault screen.** Copy a password, lock, go and
  paste it is the normal way to work. Closing the window waits for the wipe. A newer copy's timer
  replaces an older one's, so an old timer never wipes a new copy early.
- **Marked as a secret.** The window app marks every copy with `x-kde-passwordManagerHint`, which
  KDE's Klipper and GNOME's clipboard managers honour by not keeping it in their history. (The
  Windows app does the same with Windows' own three formats, which also keep it out of Win+V
  history and the cloud clipboard.) The terminal app always copies with `wl-copy` or `xclip`,
  which cannot mark it, and says once that a clipboard history tool may keep its own copy.

**The Wayland rule.** Under Wayland a window can change the clipboard only while it is in front
*and* has had a click or key since it came there (GNOME ignored a change made right after the
user came back with Alt+Tab). After a copy, Threeward is not in front — you are pasting somewhere
else. And Avalonia does not say so: it reads back its own copy, "clears" it, and the desktop goes
on handing the password out. Tested on GNOME, it stayed pasteable until Threeward was closed.

So when the time is up:

1. **In front, and clicked or typed in since** — Threeward clears it itself.
2. **Otherwise, the desktop's own tools** — `wl-paste` and `wl-copy` on Wayland, `xclip` on X11 —
   which can do it from behind. On Wayland, if they are there but fail (behind the lock screen,
   say), it tries again every few seconds. On X11, if `xclip` fails, Avalonia's own clear takes
   over, which works from behind there.
3. **On Wayland without wl-clipboard**, nothing can clear it from behind. The wipe waits for your
   next click or key in Threeward, and the copy message says so and suggests installing
   wl-clipboard.
4. **On X11 without xclip**, Avalonia's own clear works from behind.

Two details: "on Wayland" means `WAYLAND_DISPLAY` is set *and* its socket is really there — under
WSL with systemd the variable is set while the socket is hidden, and the window app runs on X11.
And the tools run through `sh -c "exec …"`, two seconds at most, so `wl-copy`'s background copy
(it stays running to hand the text over) does not hold a pipe Threeward is waiting on.

### Wayland first, X11 for screen readers

`look.backend = "auto"` uses Wayland when there is one. Wayland keeps other programs from seeing
Threeward's window or the keys you type; on X11, any program on the same display can.

But Avalonia talks to screen readers (through AT-SPI) only from X11 — on Wayland, Threeward was
silent to them. So when a screen reader is on (the desktop's `org.a11y.Status`, which GNOME's
Orca and KDE's alike set) and there is an X display to go to, `"auto"` uses X11 and says on the
first screen what that costs: other programs can see its window and your keys. `"wayland"` keeps
them hidden (and the screen reader silent); `"x11"` always uses X11. With no Wayland at all,
Threeward runs on X11 anyway.

In the Linux window app every box and button has a spoken name, and the app announces itself as
Threeward (unset, screen readers said "Avalonia Application"). On Windows, screen readers work
through UI Automation; the 12-word lists read "Word 1 of 12: half".

### Tested on

Ubuntu 24.04, Debian 13, Fedora 45, Arch, openSUSE Tumbleweed, and a real GNOME desktop with a
TPM. The Linux chip tests run against swtpm, a software TPM, which can be given wrong PINs,
locked out and cleared as often as a test likes — sent the very commands Threeward writes to
`/dev/tpmrm0`, over a socket. No test ever gives a real chip a wrong PIN.
How to run them is in [DEVELOPING.md](DEVELOPING.md#the-tests-on-linux).

---

## Honest limits

1. A thief who takes **your PC and your stick together** can try PINs — but only as fast as the
   chip allows (on Windows, 32, then one every two hours), which is years for 4 digits. Someone
   with admin rights on that PC can reset the chip's count; then only the PIN's length protects
   you. On Linux the chip usually has no lockout password, so anyone who can reach it can reset
   the count — Threeward tells you, and a longer PIN is the answer.
2. **Malware on your machine while the vault is unlocked** reads everything. Every password
   manager on earth shares this. On Linux, `hide_memory` keeps your *other* programs out of
   Threeward's memory — but not out of the clipboard tools it starts, and not a program
   running as root or one that already controls your desktop.
3. Anyone holding the stick can copy the encrypted vault and attack the 12-word phrase
   forever. 128 bits means "forever" is the right word — but re-keying after a theft is
   still the correct move.
4. **No chip, no chip-counted PINs.** On a PC without a TPM (or with `chip.use = "off"`), this
   PC's secret is only as safe as your files, and only the app counts wrong PINs. Threeward says
   so.
5. **`block_network` stops mistakes, not theft.** Local services Threeward talks to can still
   reach the network for it.
6. **With a screen reader on Linux, Threeward runs on X11**, where other programs can see its
   window and your keys — unless you choose `look.backend = "wayland"`.
7. **On Wayland without wl-clipboard**, a copied password stays on the clipboard until your next
   click or key in Threeward. The terminal app's copies are never marked secret, so a clipboard
   history tool may keep them.
8. **Nobody has audited Threeward yet.** It is open source (GPL-3.0) from 1.1.0, so anyone can
   check this file against the code — but no independent review has been done so far.

---

## Cross-platform notes

- **iOS never touches a USB stick.** An iPhone can only read a USB drive at all if it's a
  keypad-unlock model. On iOS the master key is held in the Keychain with access control
  `.biometryCurrentSet` and accessibility `WhenPasscodeSetThisDeviceOnly`, sync off. The
  PIN path uses a second 32-byte device secret in its own Keychain item.
- **The phone's PIN slot is its own thing, and that's fine.** It lives only on the phone and
  never goes into the vault file, so it doesn't have to match the Windows PIN slot — and it
  can't, because there's no USB secret on a phone. It is:

  ```
  name  = "ios-pin"
  input = deviceSecret(32) || pin as 4 ASCII digits(4)   <- 36 bytes, plain concatenation
  key   = Argon2id(password = input, salt = slot salt)
  blob  = Seal(key, masterKey, aad = "pv1:slot:ios-pin:<vaultId>:<deviceId>")
  ```

  Only the **recovery slot** travels inside `vault.pv`, so both platforms agree on the one
  thing that has to be shared and nothing more.
- **iOS ships read-only in v1.** It shows credentials; it doesn't edit them. That skips
  the whole merge problem until real sync is built.
- Every entry carries a UUID, a last-changed time in milliseconds, and deletions are kept
  as tombstones rather than removed — so sync can be added later without a format change.
- `tests/vectors.json` holds fixed inputs and expected outputs. Both the C# tests and the
  Swift tests read that same file. If the two platforms ever drift apart, that file catches it.
