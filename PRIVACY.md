# Privacy

**Threeward collects nothing.** No account, no telemetry, no network. Your passwords stay on
your USB stick and on the PCs you set up, and nowhere else.

Last changed 4 December 2026. This covers Threeward 1.1.0 and later, on Windows and Linux.
Threeward was called PassVault up to version 1.0.2.

---

## What Threeward collects

Nothing at all.

- **No account.** There is no sign-up, no login and no profile.
- **No telemetry.** No usage counts, no crash reports of its own, no adverts, no tracking.
- **No network.** Threeward never connects to the internet or to any server — not to check your
  licence, not to look for updates, not for anything. It works with the network cable pulled
  out.
- **No icons fetched.** The little logos next to sites like GitHub are built into the app.
  Fetching them would tell someone which sites you have passwords for.
- **On Linux it blocks itself from the network.** The setting `linux.block_network` is on unless
  you switch it off: Threeward then cannot open a network connection even by mistake.
  `threeward status` shows whether the block is working.

There is no server, so nobody — including me, the developer — can see your passwords, your
vault, or even whether you use Threeward.

---

## What stays on your stick and your PC

Everything Threeward keeps is on your own things. Threeward keeps its files in a folder called
**PassVault** — its first name — so set-ups made before the new name keep working.

| Where | What |
|---|---|
| Your USB stick, in the `PassVault` folder | Your vault (`vault.pv`), encrypted. The stick's part of the key (`keyfile.pvk`). The previous save of the vault, kept in case a save is cut short, encrypted too. |
| Each PC you set up: `%USERPROFILE%\PassVault` on Windows, `~/.local/share/threeward` on Linux | This PC's set-up (`machine.pvm`: the PIN's lock, the count of wrong PINs, and a secret sealed by the PC's chip). A spare copy of your vault, encrypted, in case the stick dies. |
| Your PC's security chip (TPM) | A key that never leaves the chip. Without a TPM, this PC's secret is kept by Windows' own protection instead, or on Linux in a file only you can read. |
| Settings, only if you make the file | `~/.config/threeward/config.toml` on Linux. |
| Your licence, only if you buy one | `licence.txt` in `%USERPROFILE%\PassVault` on Windows. It holds the name you gave when you bought it. |
| Backups you make | Wherever you choose to save them. They are encrypted. |

Your vault is encrypted with keys only you hold: your stick, your PC's chip and your PIN, or your
12 words. Nobody else can open it.

**Uninstalling leaves these files alone, on purpose.** The spare copy may be the thing that
saves you one day. If you want them gone, delete the folders yourself.

**Copied passwords.** When you copy a password, Threeward marks it as secret, so clipboard
history tools do not keep it (on Windows, that includes Win+V history and the cloud clipboard).
It is wiped after 20 seconds, if it is still what Threeward copied — on Linux you can change the
time with `clipboard.clear_after_seconds`. The Linux terminal app cannot mark copies as secret,
so a clipboard history tool may keep them.

**Screenshots.** On Windows, Threeward's windows show as black boxes in screenshots, screen
recordings and screen sharing, so a password on screen does not end up in a recording or a call.

---

## If you buy a licence

You never have to. The free version is complete.

If you do buy one (£25, once), the payment is handled by the **seller of record**: a company
that is legally the seller, and takes care of the card payment and the tax. Their own privacy
policy is shown when you pay. I never see your card details.

From the sale I get only what I need to make and send your licence:

- **your email address**, to send the licence to;
- **the name to put in it**, which the app shows as the owner. Any name you like will do.

I use these to send your licence and to answer you when you write to me. Nothing else. They are
not sold, not shared, and not put on a mailing list. I keep a record of each sale because UK tax
rules ask for one.

Your licence is checked on your own PC, offline. Threeward never tells anyone it is installed,
or whether it is licensed.

Under UK data protection law you can ask me what I hold about you, and ask me to delete it
(except the sale record tax rules make me keep).

---

## Outside Threeward

A few things around Threeward are not Threeward, and have their own rules:

- **The Microsoft Store.** If you get Threeward from the Store, Microsoft handles the download
  and updates under its own privacy statement.
- **Windows itself**, depending on your Windows settings, may send Microsoft a report when any
  program crashes — Threeward included.
- **GitHub.** If you write to me there, GitHub's privacy statement covers it. Ordinary issues
  are public; security reports sent privately are not (see [SECURITY.md](SECURITY.md)).

---

## If this ever changes

It changes here first, where anyone can see the history. Threeward will never start collecting
anything quietly. The code is open source (GPL-3.0), so anyone can check that what this page says
is what the app does.

## Questions

Open an issue on Threeward's repository:
[github.com/AsserAl1012/PassVault](https://github.com/AsserAl1012/PassVault) (it will move to
the name Threeward; GitHub sends the old address on). For a security problem, please use the
private route in [SECURITY.md](SECURITY.md) instead. If you bought a licence, you can also reply
to the email your licence came in.
