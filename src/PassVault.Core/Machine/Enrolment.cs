using System.Security.Cryptography;
using PassVault.Core.Crypto;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Core.Machine;

/// <summary>Something went wrong opening the vault, with a message meant for the user to read.</summary>
public sealed class UnlockException(string message) : Exception(message);

/// <summary>
/// The save reached the stick - it happened - but this PC's spare copy could not be brought up to
/// date. Not a failed save: the caller must not undo a change the stick already holds.
/// </summary>
public sealed class SpareCopyException(string message, Exception inner) : Exception(message, inner);

/// <summary>
/// Setting a machine up, and the two ways of opening the vault on it:
/// the daily one (stick + this machine + PIN) and the recovery one (12 words).
/// </summary>
public static class Enrolment
{
    /// <summary>After this many wrong PINs the PIN is switched off until the 12 words are used.</summary>
    public const int MaxAttempts = 10;

    /// <summary>
    /// 4 to 12 digits. The chip limits guessing either way, but someone with admin rights on
    /// the PC can reset the chip's count - and then only the length of the PIN is left.
    /// </summary>
    public const int MinPinLength = KeyWrap.MinPinLength;
    public const int MaxPinLength = KeyWrap.MaxPinLength;

    public static bool IsPin(string pin)
        => pin.Length is >= MinPinLength and <= MaxPinLength && pin.All(char.IsAsciiDigit);

    /// <summary>
    /// The stick's keys are not the ones this PC was set up with: re-keyed since, or a re-key cut short
    /// after the new keyfile was written. Cut short, no new words were ever shown and the old ones are
    /// still right - so "the newest ones you wrote down", not "the new ones", fits both.
    /// </summary>
    public const string Rekeyed =
        "This stick was re-keyed after this PC was set up, so the PIN here no longer fits. "
        + "Type your 12 words to set this PC up again - the newest ones you wrote down.";

    private const string ChipResting =
        "This PC's chip is not taking PINs just now - most likely it is resting after too many wrong "
        + "ones, Windows Hello's included. It forgives one every two hours on a normal Windows PC. "
        + "Your 12 words open your vault straight away.";

    /// <summary>
    /// Set this machine up. Needs the 12 words once, then a PIN of your choosing.
    /// Also drops a spare copy of the encrypted vault here, so a dead stick is not the end.
    /// </summary>
    /// <param name="sealedDevice">
    /// This PC's new secret, sealed (DeviceSecret.Create). Written in the same file as the PIN
    /// slot, and only once the 12 words have been checked - so typing the wrong words never
    /// touches a working set-up.
    /// </param>
    public static (MachineFile Machine, byte[] MasterKey) Enrol(
        string folder, string stickRoot, string phrase, string pin, byte[] deviceSecret, DeviceProtection protection,
        byte[]? sealedDevice = null)
    {
        var vault = VaultStorage.ReadVault(stickRoot);
        var keyfile = VaultStorage.ReadKeyfile(stickRoot);
        var header = VaultFile.ReadHeader(vault);

        var masterKey = OpenWithPhraseOrExplain(vault, phrase);
        RequireAuthentic(vault, masterKey);
        var machineId = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        var machine = new MachineFile
        {
            MachineId = machineId,
            VaultId = header.VaultId,
            StickShortId = keyfile.ShortId,
            Kdf = header.Kdf,
            PinSlot = KeyWrap.WrapWithPin(masterKey, keyfile.UsbSecret, deviceSecret, pin, header.VaultId, machineId, header.Kdf),
            EpochAtEnrolment = header.Epoch,
            HighestEpochSeen = header.Epoch,
            HighestRevisionSeen = header.Revision,
            Protection = protection,
            PinLength = pin.Length,
            Device = sealedDevice,
        };

        MachineStore.Write(folder, machine);
        MachineStore.WriteMirrorVault(folder, vault);

        return (machine, masterKey);
    }

    /// <summary>
    /// The daily unlock: the stick plugged in, this machine's own secret, and the PIN.
    /// All three or nothing.
    /// </summary>
    public static (byte[] MasterKey, MachineFile Machine) UnlockWithPin(
        string folder, string stickRoot, string pin, byte[] deviceSecret)
        => UnlockWithPin(folder, stickRoot, pin, _ => deviceSecret);

    /// <param name="openDeviceSecret">
    /// Opens this PC's secret with the PIN. On a TPM machine the chip checks the PIN here and
    /// throws <see cref="PinRefusedException"/>; that is what really limits guessing.
    /// </param>
    public static (byte[] MasterKey, MachineFile Machine) UnlockWithPin(
        string folder, string stickRoot, string pin, Func<string, byte[]> openDeviceSecret)
    {
        if (!MachineStore.IsEnrolled(folder))
            throw new UnlockException("This machine is not set up yet. Use your 12 words to set it up.");

        var machine = MachineStore.Read(folder);

        if (machine.PinDisabled)
            throw new UnlockException(
                $"The PIN is switched off on this machine after {MaxAttempts} wrong tries. Use your 12 words to switch it back on.");

        RequireStick(stickRoot, machine.StickShortId);

        var vault = VaultStorage.ReadVault(stickRoot);
        var keyfile = VaultStorage.ReadKeyfile(stickRoot);
        var header = VaultFile.ReadHeader(vault);

        if (header.VaultId != machine.VaultId)
            throw new UnlockException(
                $"That is not your stick. This machine is set up for a different vault - yours is stick {machine.StickShortId}.");

        if (VaultFile.IsRollback(header, machine.HighestEpochSeen, machine.HighestRevisionSeen))
            throw new UnlockException(
                "The vault on this stick is older than the one this machine last saw. Someone may have put an old copy back, "
                + "which would quietly undo password changes. Refusing to open it.");

        // A new keyfile beside the old vault is a re-key cut short - the stick pulled after the
        // keyfile was written, before the vault was. No PIN set up here fits that keyfile, so the
        // right PIN came back "Wrong PIN", each try counted, until the PIN switched itself off.
        if (header.Epoch != machine.EpochAtEnrolment || keyfile.ShortId != machine.StickShortId)
            throw new UnlockException(Rekeyed);

        // Count the try BEFORE checking it. Otherwise pulling the plug on a wrong guess
        // would rewind the counter and the "tries left" message would be a lie.
        machine.FailedAttempts++;
        if (machine.FailedAttempts >= MaxAttempts) machine.PinDisabled = true;
        MachineStore.Write(folder, machine);

        // Asked only after the try is counted, for the same reason. Anything else this throws -
        // the chip cleared, the file damaged - is left to the caller to explain.
        byte[] deviceSecret;
        try
        {
            deviceSecret = openDeviceSecret(pin);
        }
        catch (PinRefusedException refused) when (refused.LockedOut)
        {
            // The chip did not look at the PIN, so nothing was learned: give the try back. Kept,
            // ten tries with the right PIN while it rested switched the PIN off.
            GiveTryBack(folder, machine);
            throw new UnlockException(ChipResting);
        }
        catch (ChipUnavailableException)
        {
            // The PIN never reached the chip - no permission, or no answer. Same reasoning.
            GiveTryBack(folder, machine);
            throw;
        }
        catch (PinRefusedException)
        {
            throw WrongPin(machine);
        }

        byte[] masterKey;
        try
        {
            masterKey = KeyWrap.UnwrapWithPin(
                machine.PinSlot, keyfile.UsbSecret, deviceSecret, pin, machine.VaultId, machine.MachineId, machine.Kdf);
        }
        catch (CryptographicException)
        {
            throw WrongPin(machine);
        }
        catch (InvalidDataException)
        {
            // This PC's slot is damaged - it failed before the PIN was ever tried against it, so
            // nothing was learned. Kept, it switched the PIN off after ten tries with the right one.
            GiveTryBack(folder, machine);
            throw;
        }

        machine.FailedAttempts = 0;
        machine.PinDisabled = false;

        // The PIN was right - but the vault itself has not been checked yet. Until its body
        // opens under this key, the epoch and revision in its header are plain text anyone
        // holding the stick can edit. Recording them first let a damaged or doctored header
        // replace the good spare copy on this PC and wedge the rollback check for good.
        if (!VaultFile.IsAuthentic(vault, masterKey))
        {
            MachineStore.Write(folder, machine);
            CryptographicOperations.ZeroMemory(masterKey);
            throw new UnlockException(Damaged);
        }

        machine.HighestEpochSeen = header.Epoch;
        machine.HighestRevisionSeen = header.Revision;
        MachineStore.Write(folder, machine);
        MachineStore.WriteMirrorVault(folder, vault);

        return (masterKey, machine);
    }

    private static void GiveTryBack(string folder, MachineFile machine)
    {
        machine.FailedAttempts--;
        machine.PinDisabled = false;
        MachineStore.Write(folder, machine);
    }

    private static UnlockException WrongPin(MachineFile machine)
    {
        int left = MaxAttempts - machine.FailedAttempts;
        return new UnlockException(left > 0
            ? $"Wrong PIN. {left} {(left == 1 ? "try" : "tries")} left before the PIN is switched off on this machine."
            : "Wrong PIN. The PIN is now switched off on this machine - use your 12 words to switch it back on.");
    }

    /// <summary>
    /// The way back in. Works with no machine setup at all, and switches the PIN back on
    /// if it had been locked out.
    /// </summary>
    public static byte[] UnlockWithPhrase(string folder, string stickRoot, string phrase)
    {
        RequireStick(stickRoot, null);

        var vault = VaultStorage.ReadVault(stickRoot);
        var masterKey = OpenWithPhraseOrExplain(vault, phrase);
        RequireAuthentic(vault, masterKey);
        var header = VaultFile.ReadHeader(vault);

        // This machine's setup - its count of wrong PINs, its note of how new the vault is and
        // its spare copy - belongs to the one vault it is set up for. Some other vault's stick,
        // opened with that vault's own words, must not reset the count, move the note, or
        // replace the spare copy of a vault that is not even plugged in.
        bool ours = true;
        bool isOld = false;

        if (MachineStore.IsEnrolled(folder))
        {
            var machine = MachineStore.Read(folder);
            ours = machine.VaultId == header.VaultId;

            if (ours)
            {
                isOld = VaultFile.IsRollback(header, machine.HighestEpochSeen, machine.HighestRevisionSeen);

                machine.FailedAttempts = 0;
                machine.PinDisabled = false;
                if (!isOld)
                {
                    machine.HighestEpochSeen = header.Epoch;
                    machine.HighestRevisionSeen = header.Revision;
                }
                MachineStore.Write(folder, machine);
            }
        }

        // Never let an older vault overwrite the good spare copy on this PC.
        if (ours && !isOld) MachineStore.WriteMirrorVault(folder, vault);

        // The words open an older copy on purpose - that is how a restored backup is used. The
        // first save then makes it the current vault and writes it over the newer spare copy
        // here, so move that newer copy somewhere nothing writes over it first.
        if (ours && isOld) MachineStore.KeepSpareCopy(folder);

        return masterKey;
    }

    /// <summary>
    /// Save the vault everywhere it belongs: the stick, the spare copy on this PC, and the
    /// note of how new it is.
    ///
    /// Always save through here. Writing the stick directly leaves this machine still
    /// thinking the newest vault it has seen is the older one, and then putting that older
    /// copy back would slip past the rollback check.
    /// </summary>
    public static void SaveVault(string folder, string stickRoot, byte[] vault)
    {
        VaultStorage.WriteVault(stickRoot, vault);

        // From here on the save has happened - the stick holds it. What follows is this PC
        // catching up, and a failure in it used to be reported as a failed save: the app put
        // the old values back on screen over a change the stick already had, refused the next
        // save as "something else has changed", and never noted how new the vault now was.
        try
        {
            // The spare copy here belongs to the vault this PC is set up for, not to whichever
            // one happens to be open.
            var header = VaultFile.ReadHeader(vault);
            if (MachineStore.IsEnrolled(folder) && MachineStore.Read(folder).VaultId != header.VaultId) return;

            // The note first: it is what the rollback check reads, so it must not be the part
            // a full or locked disk leaves behind.
            NoteHowNew(folder, header);
            MachineStore.WriteMirrorVault(folder, vault);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SpareCopyException(
                "Saved to your stick, but the spare copy on this PC could not be updated. "
                + "It catches up the next time you unlock.", ex);
        }
    }

    /// <summary>Remember the newest vault this machine has seen. Never moves backwards.</summary>
    public static void NoteHowNew(string folder, VaultHeader header)
    {
        if (!MachineStore.IsEnrolled(folder)) return;

        var machine = MachineStore.Read(folder);

        // Another vault's epoch and revision mean nothing against this one's.
        if (machine.VaultId != header.VaultId) return;

        bool newer = header.Epoch > machine.HighestEpochSeen
                     || (header.Epoch == machine.HighestEpochSeen && header.Revision > machine.HighestRevisionSeen);
        if (!newer) return;

        machine.HighestEpochSeen = header.Epoch;
        machine.HighestRevisionSeen = header.Revision;
        MachineStore.Write(folder, machine);
    }

    /// <summary>
    /// The newest revision of this vault, at this epoch, that this machine has already seen -
    /// the number the next save has to land above (see <see cref="VaultFile.Save"/>). Zero when
    /// this machine is set up for no vault, another vault, or another epoch.
    /// </summary>
    public static long RevisionSeen(string folder, VaultHeader header)
    {
        if (!MachineStore.IsEnrolled(folder)) return 0;

        var machine = MachineStore.Read(folder);
        return machine.VaultId == header.VaultId && machine.HighestEpochSeen == header.Epoch
            ? machine.HighestRevisionSeen
            : 0;
    }

    /// <summary>
    /// How long to wait before letting the next PIN try through. The real protection is this
    /// machine's TPM secret, not this counter - the wait is just here to make guessing at
    /// the keyboard pointless.
    /// </summary>
    public static TimeSpan DelayBeforeNextTry(int failedAttempts)
    {
        if (failedAttempts < 3) return TimeSpan.Zero;
        return TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, failedAttempts - 3)));
    }

    /// <summary>
    /// The everyday mistake is the stick not being plugged in, so say that plainly rather
    /// than leaking a filename at the user.
    /// </summary>
    private static void RequireStick(string stickRoot, string? expectedShortId)
    {
        if (VaultStorage.IsSetUp(stickRoot)) return;

        var which = expectedShortId is null ? "Your Threeward stick" : $"Your Threeward stick ({expectedShortId})";
        throw new UnlockException(
            Directory.Exists(stickRoot)
                ? $"{which} is not at {stickRoot} - there is no vault there. Plug the right stick in."
                : $"{which} is not plugged in. Plug it in and try again.");
    }

    private const string Damaged =
        "The vault on this stick is damaged - it no longer matches its own seal - so it was not opened, "
        + "and the spare copy on this PC was left alone. That spare copy, or a backup file, plus your "
        + "12 words will get everything back.";

    /// <summary>Refuse a vault whose body does not open under the key its own slot just gave up.</summary>
    private static void RequireAuthentic(byte[] vault, byte[] masterKey)
    {
        if (VaultFile.IsAuthentic(vault, masterKey)) return;

        CryptographicOperations.ZeroMemory(masterKey);
        throw new UnlockException(Damaged);
    }

    internal static byte[] OpenWithPhraseOrExplain(byte[] vault, string phrase)
    {
        if (!Mnemonic.TryParse(phrase, out _, out var problem))
            throw new UnlockException(problem);

        try
        {
            return VaultFile.UnlockWithPhrase(vault, phrase);
        }
        catch (CryptographicException)
        {
            throw new UnlockException("Those 12 words are a valid phrase, but they do not open this vault.");
        }
    }
}
