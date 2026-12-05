# Security

Threeward is a password manager, so a security hole in it matters more than most bugs. If you
find one, thank you — please tell me privately first, so it can be fixed before anyone else
can use it.

Threeward has **not had an independent security audit yet**. I am one person. Outside eyes are
exactly what it needs.

---

## How to tell me, privately

Use GitHub's private reporting button:

1. Open Threeward's repository on GitHub (the one this file is in).
2. Go to the **Security** tab.
3. Press **Report a vulnerability**, and fill it in.

Only you and I can see the report. **Please do not open a public issue for a security problem**
— that tells everyone before there is a fix.

If you cannot see the button, open an ordinary issue that says only "I have a security problem
to report", with no details, and I will give you a private way to send it.

What helps:

- which version, and Windows or Linux. On Windows, press the button in the top bar that says
  "Free version" (or your name): the version is on the right of the band at the top. On Linux,
  `threeward status <stick>` or `threeward help` shows it on the first line; say which
  distribution, and the terminal app (`threeward`) or the window app (`threeward-gui`)
- the steps to make it happen
- what an attacker would need (the stick? the PC? the PIN? admin rights?) and what they would
  get

A short note with the right idea is better than a long one that comes a month later.

## What happens next

- I reply, tell you whether I can reproduce it, and keep you told as I fix it.
- We agree together when it is made public. Fix first, then tell people.
- The fix goes into a new version, and the release notes say what was wrong, plainly.
- If you want, your name goes in the release notes and in the [hall of fame](#thank-you) below.

Only the newest version gets fixes. If you are on 1.0.2 or older (still called PassVault),
please update.

---

## What counts

Threeward's promises are written down in [DESIGN.md](DESIGN.md). Anything that breaks one of
them counts. For example:

- **Opening a vault without all three guards** — the stick, this PC's chip and the PIN — or
  without the 12 words.
- **Guessing PINs faster than the chip allows** (on Windows' usual settings: 32 tries, then one
  every two hours), without admin or root rights.
- **Getting anything out of a stolen stick**, or a copied `vault.pv` or `keyfile.pvk`, without
  the 12 words.
- **Making Threeward accept an old vault** (putting back an old copy) or an edited header.
- **Mistakes in the encryption**: a reused nonce, a missing check, the wrong Argon2id
  settings, a key that is not wiped when it should be.
- **Anything Threeward leaves in the clear** — on disk, in a log, in a crash dump, in the
  clipboard after the wipe — or **anything it sends over the network**. It should send nothing,
  ever.
- **A protection that does not do what it says**: the black boxes in screenshots and screen
  sharing on Windows; on Linux, `linux.hide_memory` (your other programs cannot read
  Threeward's memory) and `linux.block_network` (Threeward cannot open network connections).
  `threeward status` shows how both stand.
- **The installer or `install.sh`** asking for more rights than they need, or putting files
  where other users can change them.

## What does not count

These are limits Threeward already tells you about, in DESIGN.md ("Honest limits", and the
Linux part) and in its settings. Reports that find a new way round them are still welcome.

- **Malware on your PC while the vault is unlocked.** It can read everything. Every password
  manager shares this.
- **Someone with admin rights (Windows) or root (Linux) on your PC.** They can reset the chip's
  count of wrong PINs; then only the PIN's length protects you. On a PC that only ever ran
  Linux, the chip usually has no lockout password, so someone who boots another system on it can
  do the same. Threeward checks for this and says so.
- **Someone attacking your 12 words** from a copy of the vault. 128 bits is beyond guessing.
- **A PC with no TPM, or `chip.use = "off"` on Linux.** The secret is then kept by Windows' own
  protection, or on Linux in a file only you can read. Weaker, and Threeward says so.
- **On Linux:**
  - the clipboard tools Threeward starts. While they run, a copied password passes through them
    and your other programs could read it. (The PIN does not: Threeward speaks to the chip
    itself. In 1.1.0 it went through tpm2-tools, and this covered the PIN too.)
  - programs Threeward talks to over local connections (D-Bus, systemd, your desktop). The
    network block stops Threeward itself, not them. It stops mistakes, not code set on
    stealing.
  - anything that already controls your desktop session.
  - X11 when a screen reader is on. Threeward has to use X11 then, and other programs can see
    its window and your keys. It says so; `look.backend` chooses.
  - the terminal app cannot mark copies as secret, so clipboard managers may keep them.
  - on Wayland without wl-clipboard, a copied password stays on the clipboard until your next
    click or key in Threeward. The copy message says so.
- **Screen protection on Windows** guards against accidents, not malware. A program already
  running on your PC can switch it off.
- **Clipboard managers that ignore the "secret" mark** Threeward puts on copies.
- **Getting round the licence check.** It is deliberately simple, and the code is open. See
  [LICENCE.md](LICENCE.md).
- **Things DESIGN.md explains we deliberately do not build**: wiping a stolen stick from afar,
  locking the keyfile to the stick's serial number, an expiry date on the stick.
- **The iPhone app.** It is not released yet. Reports are welcome, but nobody is using it.
- Reports from scanning tools with no working attack, and anything that needs you to hand over
  your stick, your PC and your PIN.

---

## Research in good faith

If you are trying to make Threeward safer, you are on my side. **I will not threaten you,
take legal action against you, or report you to anyone** for research done in good faith.

Good faith means:

- test on your own computers, sticks and vaults — never anyone else's
- do not read, keep or share other people's data
- tell me privately first, and give me a fair chance to fix it before you tell everyone

If you are unsure whether something is all right, ask me first in the report.

---

## No cash bounty

Threeward is one person's work, with no budget for cash rewards. What I can offer is credit:
your name, and what you found, here and in the release notes of the fix — if you want it.

## Thank you

The people who found and reported real security problems in Threeward:

| Who | What they found | Fixed in |
|---|---|---|
| *Nobody yet — this space is waiting for you.* | | |
