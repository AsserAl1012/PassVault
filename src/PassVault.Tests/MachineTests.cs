using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;
using PassVault.Core.Crypto;
using PassVault.Core.Machine;
using PassVault.Core.Model;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Tests;

/// <summary>
/// A temp folder stands in for the stick, another for this PC's local app data, and random
/// bytes stand in for the machine secret. The real TPM is exercised separately below.
/// </summary>
public class MachineTests : IDisposable
{
    private readonly string _stick = NewFolder("stick");
    private readonly string _pc = NewFolder("pc");
    private readonly byte[] _deviceSecret = RandomNumberGenerator.GetBytes(32);
    private readonly string _phrase;

    private const string Pin = "4821";

    public MachineTests()
    {
        (_phrase, _) = VaultStorage.Initialise(_stick);
    }

    public void Dispose()
    {
        foreach (var folder in new[] { _stick, _pc })
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static string NewFolder(string tag)
    {
        var path = Path.Combine(Path.GetTempPath(), $"pv-{tag}-{Guid.NewGuid().ToString("N")[..8]}");
        Directory.CreateDirectory(path);
        return path;
    }

    private MachineFile Enrol() =>
        Enrolment.Enrol(_pc, _stick, _phrase, Pin, _deviceSecret, DeviceProtection.Tpm).Machine;

    // ---- setting a machine up ----

    [Fact]
    public void Enrolling_writes_the_machine_file_and_a_spare_vault()
    {
        var machine = Enrol();

        Assert.True(MachineStore.IsEnrolled(_pc));
        Assert.True(MachineStore.HasMirrorVault(_pc));
        Assert.Equal(KeyWrapNames.Pin, machine.PinSlot.Name);
        Assert.NotEmpty(machine.MachineId);
    }

    [Fact]
    public void The_spare_vault_on_the_pc_opens_with_the_phrase()
    {
        Enrol();

        // This is the whole point: a dead stick must not mean losing everything.
        var spare = MachineStore.ReadMirrorVault(_pc);
        Assert.NotNull(VaultFile.UnlockWithPhrase(spare, _phrase));
    }

    [Fact]
    public void Enrolling_with_the_wrong_phrase_is_refused()
    {
        var wrong = PassVault.Core.Crypto.Mnemonic.Generate();

        var error = Assert.Throws<UnlockException>(
            () => Enrolment.Enrol(_pc, _stick, wrong, Pin, _deviceSecret, DeviceProtection.Tpm));

        Assert.Contains("do not open this vault", error.Message);
        Assert.False(MachineStore.IsEnrolled(_pc));
    }

    [Fact]
    public void A_typo_in_the_phrase_says_which_word()
    {
        var words = _phrase.Split(' ');
        words[4] = "nonsenseword";

        var error = Assert.Throws<UnlockException>(
            () => Enrolment.Enrol(_pc, _stick, string.Join(' ', words), Pin, _deviceSecret, DeviceProtection.Tpm));

        Assert.Contains("Word 5", error.Message);
    }

    // ---- the daily unlock ----

    [Fact]
    public void Stick_plus_machine_plus_pin_opens_the_vault()
    {
        Enrol();

        var (masterKey, _) = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret);

        Assert.Equal(32, masterKey.Length);
        Assert.Equal(masterKey, VaultFile.UnlockWithPhrase(VaultStorage.ReadVault(_stick), _phrase));
    }

    [Fact]
    public void A_different_machine_secret_does_not_open_it()
    {
        Enrol();

        Assert.Throws<UnlockException>(
            () => Enrolment.UnlockWithPin(_pc, _stick, Pin, RandomNumberGenerator.GetBytes(32)));
    }

    [Fact]
    public void A_different_stick_does_not_open_it()
    {
        Enrol();

        // Another stick, set up properly, but holding a different vault.
        var otherStick = NewFolder("other");
        try
        {
            VaultStorage.Initialise(otherStick);

            var error = Assert.Throws<UnlockException>(
                () => Enrolment.UnlockWithPin(_pc, otherStick, Pin, _deviceSecret));

            Assert.Contains("not your stick", error.Message);
        }
        finally
        {
            Directory.Delete(otherStick, recursive: true);
        }
    }

    [Fact]
    public void An_unplugged_stick_says_so_in_plain_words()
    {
        Enrol();

        var error = Assert.Throws<UnlockException>(
            () => Enrolment.UnlockWithPin(_pc, "Z:\\", Pin, _deviceSecret));

        Assert.Contains("not plugged in", error.Message);
        Assert.DoesNotContain("keyfile", error.Message);
    }

    [Fact]
    public void A_drive_with_no_vault_on_it_says_so_too()
    {
        Enrol();
        var empty = NewFolder("empty");
        try
        {
            var error = Assert.Throws<UnlockException>(
                () => Enrolment.UnlockWithPin(_pc, empty, Pin, _deviceSecret));

            Assert.Contains("no vault there", error.Message);
        }
        finally
        {
            Directory.Delete(empty, recursive: true);
        }
    }

    [Fact]
    public void An_unenrolled_machine_says_to_use_the_phrase()
    {
        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret));

        Assert.Contains("not set up", error.Message);
    }

    // ---- getting the PIN wrong ----

    [Fact]
    public void A_wrong_pin_says_how_many_tries_are_left()
    {
        Enrol();

        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, "0000", _deviceSecret));

        Assert.Contains("Wrong PIN", error.Message);
        Assert.Contains("9 tries left", error.Message);
        Assert.Equal(1, MachineStore.Read(_pc).FailedAttempts);
    }

    [Fact]
    public void The_count_is_written_down_before_the_pin_is_checked()
    {
        // Otherwise yanking the power on a wrong guess would rewind the counter.
        Enrol();
        Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, "0000", _deviceSecret));
        Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, "1111", _deviceSecret));

        Assert.Equal(2, MachineStore.Read(_pc).FailedAttempts);
    }

    [Fact]
    public void The_right_pin_clears_the_count()
    {
        Enrol();
        Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, "0000", _deviceSecret));

        Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret);

        Assert.Equal(0, MachineStore.Read(_pc).FailedAttempts);
    }

    [Fact]
    public void The_pin_switches_itself_off_after_ten_wrong_tries()
    {
        Enrol();

        // Wind the counter to one short, rather than burning ten real attempts.
        var machine = MachineStore.Read(_pc);
        machine.FailedAttempts = Enrolment.MaxAttempts - 1;
        MachineStore.Write(_pc, machine);

        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, "0000", _deviceSecret));
        Assert.Contains("switched off", error.Message);
        Assert.True(MachineStore.Read(_pc).PinDisabled);

        // Even the right PIN is no good now.
        Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret));
    }

    [Fact]
    public void The_phrase_switches_the_pin_back_on()
    {
        Enrol();
        var machine = MachineStore.Read(_pc);
        machine.FailedAttempts = Enrolment.MaxAttempts;
        machine.PinDisabled = true;
        MachineStore.Write(_pc, machine);

        Enrolment.UnlockWithPhrase(_pc, _stick, _phrase);

        Assert.False(MachineStore.Read(_pc).PinDisabled);
        Assert.Equal(0, MachineStore.Read(_pc).FailedAttempts);
        Assert.NotNull(Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(5, 4)]
    [InlineData(7, 16)]
    [InlineData(9, 30)]
    [InlineData(50, 30)]
    public void The_wait_between_tries_grows_then_stops_growing(int failed, int expectedSeconds)
    {
        Assert.Equal(expectedSeconds, Enrolment.DelayBeforeNextTry(failed).TotalSeconds);
    }

    // ---- putting an old vault back ----

    [Fact]
    public void Saving_and_then_putting_the_old_copy_straight_back_is_refused()
    {
        // The real shape of the attack: you unlock once, save some changes, and someone
        // swaps the old file back while you are still logged in. There is no second unlock
        // in between, so saving MUST be what records how new the vault is.
        Enrol();
        var original = VaultStorage.ReadVault(_stick);
        var masterKey = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey;

        Enrolment.SaveVault(_pc, _stick, VaultFile.Save(original, masterKey, [new Entry { Name = "bank.com", Password = "rotated" }]));

        VaultStorage.WriteVault(_stick, original);

        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret));
        Assert.Contains("older than", error.Message);
    }

    [Fact]
    public void Saving_records_how_new_the_vault_is()
    {
        Enrol();
        var masterKey = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey;
        var before = MachineStore.Read(_pc).HighestRevisionSeen;

        Enrolment.SaveVault(_pc, _stick, VaultFile.Save(VaultStorage.ReadVault(_stick), masterKey, [new Entry { Name = "a.com" }]));

        Assert.Equal(before + 1, MachineStore.Read(_pc).HighestRevisionSeen);
    }

    [Fact]
    public void The_note_of_how_new_the_vault_is_never_moves_backwards()
    {
        Enrol();
        var machine = MachineStore.Read(_pc);
        machine.HighestEpochSeen = 3;
        machine.HighestRevisionSeen = 40;
        MachineStore.Write(_pc, machine);

        Enrolment.NoteHowNew(_pc, new VaultHeader { VaultId = machine.VaultId, Epoch = 2, Revision = 9 });

        Assert.Equal(3, MachineStore.Read(_pc).HighestEpochSeen);
        Assert.Equal(40, MachineStore.Read(_pc).HighestRevisionSeen);
    }

    [Fact]
    public void An_older_vault_on_the_stick_is_refused()
    {
        Enrol();
        var original = VaultStorage.ReadVault(_stick);
        var masterKey = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey;

        // Save twice so the machine has seen a higher revision...
        VaultStorage.WriteVault(_stick, VaultFile.Save(original, masterKey, [new Entry { Name = "bank.com", Password = "new-one" }]));
        Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret);

        // ...then someone puts the old copy back.
        VaultStorage.WriteVault(_stick, original);

        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret));
        Assert.Contains("older than", error.Message);
    }

    [Fact]
    public void An_older_vault_never_overwrites_the_good_spare_copy()
    {
        Enrol();
        var original = VaultStorage.ReadVault(_stick);
        var masterKey = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey;
        VaultStorage.WriteVault(_stick, VaultFile.Save(original, masterKey, [new Entry { Name = "bank.com" }]));
        Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret);

        VaultStorage.WriteVault(_stick, original);
        Enrolment.UnlockWithPhrase(_pc, _stick, _phrase);

        // The spare must still be the newer one, not the old copy just plugged in.
        var spare = MachineStore.ReadMirrorVault(_pc);
        Assert.Equal(2, VaultFile.ReadHeader(spare).Revision);
    }

    [Fact]
    public void A_doctored_header_is_refused_before_anything_is_recorded()
    {
        // Anyone with the stick for twenty seconds can edit the plain-text header. The PIN slot
        // lives on this PC, so the PIN still unwraps the key - which is exactly why nothing in
        // that header may be believed until the body has opened under it.
        Enrol();
        var original = VaultStorage.ReadVault(_stick);
        VaultStorage.WriteVault(_stick, Swap(original, "\"revision\":1", "\"revision\":9"));

        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret));
        Assert.Contains("damaged", error.Message);

        Assert.Equal(1, MachineStore.Read(_pc).HighestRevisionSeen);
        Assert.Equal(1, VaultFile.ReadHeader(MachineStore.ReadMirrorVault(_pc)).Revision);
        Assert.Equal(0, MachineStore.Read(_pc).FailedAttempts);

        // Put the real one back and the PIN opens it - it is not "older than this machine saw".
        VaultStorage.WriteVault(_stick, original);
        Assert.NotNull(Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey);
    }

    [Fact]
    public void Another_vaults_stick_opened_with_its_own_words_leaves_this_pcs_setup_alone()
    {
        Enrol();
        var otherStick = NewFolder("other");
        try
        {
            var (otherPhrase, _) = VaultStorage.Initialise(otherStick);
            var other = VaultStorage.ReadVault(otherStick);
            var otherKey = VaultFile.UnlockWithPhrase(other, otherPhrase);
            for (int i = 0; i < 5; i++) other = VaultFile.Save(other, otherKey, []);
            VaultStorage.WriteVault(otherStick, other);

            Enrolment.UnlockWithPhrase(_pc, otherStick, otherPhrase);

            var machine = MachineStore.Read(_pc);
            Assert.Equal(1, machine.HighestRevisionSeen);
            Assert.Equal(machine.VaultId, VaultFile.ReadHeader(MachineStore.ReadMirrorVault(_pc)).VaultId);
            Assert.NotNull(Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey);
        }
        finally
        {
            Directory.Delete(otherStick, recursive: true);
        }
    }

    [Fact]
    public void A_save_on_top_of_a_restored_older_copy_still_opens_with_the_pin()
    {
        // MANUAL.md: restored an old copy on purpose? Use your 12 words. That has to be the
        // end of it - not a PIN that refuses every save until the revision catches up.
        Enrol();
        var original = VaultStorage.ReadVault(_stick);
        var masterKey = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey;
        for (int i = 0; i < 3; i++)
            Enrolment.SaveVault(_pc, _stick, VaultFile.Save(VaultStorage.ReadVault(_stick), masterKey, [new Entry { Name = $"e{i}" }]));

        VaultStorage.WriteVault(_stick, original);
        Enrolment.UnlockWithPhrase(_pc, _stick, _phrase);

        var onDisk = VaultStorage.ReadVault(_stick);
        var saved = VaultFile.Save(onDisk, masterKey, [new Entry { Name = "kept" }],
                                   Enrolment.RevisionSeen(_pc, VaultFile.ReadHeader(onDisk)));
        Enrolment.SaveVault(_pc, _stick, saved);

        Assert.NotNull(Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey);

        // And the newer copy the restore replaced is still on this PC, somewhere no save reaches.
        var kept = File.ReadAllBytes(MachineStore.KeptSparePathIn(_pc, MachineStore.Read(_pc).VaultId));
        Assert.Equal(4, VaultFile.ReadHeader(kept).Revision);
    }

    [Fact]
    public void Setting_up_a_new_vault_on_this_pc_keeps_the_spare_copy_of_the_old_one()
    {
        // The stick is lost, a new one goes in, and "Set up this stick" is the button on screen.
        // The spare copy on this PC is then the only copy of the old vault left anywhere.
        Enrol();
        var oldId = MachineStore.Read(_pc).VaultId;
        var newStick = NewFolder("new");
        try
        {
            var (newPhrase, _) = VaultStorage.Initialise(newStick);
            Enrolment.Enrol(_pc, newStick, newPhrase, Pin, _deviceSecret, DeviceProtection.Tpm);
            Enrolment.UnlockWithPin(_pc, newStick, Pin, _deviceSecret);
            Enrolment.UnlockWithPin(_pc, newStick, Pin, _deviceSecret);

            var kept = File.ReadAllBytes(MachineStore.KeptSparePathIn(_pc, oldId));
            Assert.Equal(oldId, VaultFile.ReadHeader(kept).VaultId);
            Assert.NotNull(VaultFile.UnlockWithPhrase(kept, _phrase));
        }
        finally
        {
            Directory.Delete(newStick, recursive: true);
        }
    }

    [Fact]
    public void A_save_the_stick_took_is_not_reported_as_failed_when_the_spare_copy_cannot_follow()
    {
        Enrol();
        var masterKey = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey;

        // Something on this PC holds the spare copy's temp file - here, a folder in its way.
        Directory.CreateDirectory(MachineStore.MirrorVaultPathIn(_pc) + VaultStorage.TempSuffix);

        var saved = VaultFile.Save(VaultStorage.ReadVault(_stick), masterKey, [new Entry { Name = "kept.com" }]);
        Assert.Throws<SpareCopyException>(() => Enrolment.SaveVault(_pc, _stick, saved));

        // The stick has the save, and this PC has noted how new it is - so the old copy
        // cannot be slipped back in while the spare copy is behind.
        Assert.Equal(2, VaultFile.ReadHeader(VaultStorage.ReadVault(_stick)).Revision);
        Assert.Equal(2, MachineStore.Read(_pc).HighestRevisionSeen);
    }

    internal static byte[] Swap(byte[] file, string find, string replaceWith)
    {
        var needle = System.Text.Encoding.UTF8.GetBytes(find);
        var replacement = System.Text.Encoding.UTF8.GetBytes(replaceWith);
        Assert.Equal(needle.Length, replacement.Length);

        var at = file.AsSpan().IndexOf(needle);
        Assert.True(at >= 0, $"Could not find {find}.");

        var copy = (byte[])file.Clone();
        replacement.CopyTo(copy, at);
        return copy;
    }

    /// <summary>
    /// Each way a key slot can be damaged while the file around it still reads - salt, blob, the slot
    /// itself, the Argon2 settings. Every edit keeps the length, so a vault's header still fits.
    /// </summary>
    public static TheoryData<string> SlotDamage =>
        ["salt not base64", "blob not base64", "salt the wrong size", "blob too short", "no such slot", "unknown kdf", "no argon2 passes"];

    internal static byte[] Damage(byte[] file, KeySlot slot, string how)
    {
        // Found as the file spells it - JSON writes a base64 '+' as + - and replaced by a
        // stand-in padded with spaces to the same length. Base64 skips spaces.
        byte[] Replace(string value, string with)
        {
            var spelt = JsonSerializer.Serialize(value);
            return Swap(file, spelt, JsonSerializer.Serialize(with.PadRight(spelt.Length - 2)));
        }

        return how switch
        {
            "salt not base64" => Replace(slot.Salt, "*"),
            "blob not base64" => Replace(slot.Blob, "*"),
            "salt the wrong size" => Replace(slot.Salt, new string('A', 24)),   // 18 bytes, not 16
            "blob too short" => Replace(slot.Blob, "AAAA"),                     // 3 bytes: not even a nonce
            "no such slot" => Replace(slot.Name, slot.Name[..^1] + "_"),
            "unknown kdf" => Replace("argon2id", "argon2xx"),
            // The machine file is written indented, the vault header is not.
            "no argon2 passes" => file.AsSpan().IndexOf("\"iterations\": 3"u8) >= 0
                ? Swap(file, "\"iterations\": 3", "\"iterations\": 0")
                : Swap(file, "\"iterations\":3", "\"iterations\":0"),
            _ => throw new ArgumentException(how),
        };
    }

    /// <summary>
    /// The slot breaks before the PIN is ever tried against it, so the try is given back - kept, the
    /// right PIN switched the PIN off after ten. And it reads as damage, never as a wrong PIN.
    /// </summary>
    [Theory, MemberData(nameof(SlotDamage))]
    public void A_damaged_pin_slot_never_counts_as_a_wrong_try(string how)
    {
        Enrol();
        var machine = MachineStore.Read(_pc);
        machine.FailedAttempts = Enrolment.MaxAttempts - 1;
        MachineStore.Write(_pc, machine);
        File.WriteAllBytes(MachineStore.PathIn(_pc), Damage(File.ReadAllBytes(MachineStore.PathIn(_pc)), machine.PinSlot, how));

        var error = Assert.Throws<InvalidDataException>(() => Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret));

        Assert.Equal(KeyWrap.DamagedSetUp, error.Message);
        var after = MachineStore.Read(_pc);
        Assert.Equal((Enrolment.MaxAttempts - 1, false), (after.FailedAttempts, after.PinDisabled));
    }

    // ---- after a re-key ----

    [Fact]
    public void A_rekeyed_stick_tells_you_to_set_the_machine_up_again()
    {
        Enrol();
        var masterKey = Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret).MasterKey;

        var (fresh, _, _) = VaultFile.ReKey(VaultStorage.ReadVault(_stick), masterKey);
        VaultStorage.WriteVault(_stick, fresh);

        var error = Assert.Throws<UnlockException>(() => Enrolment.UnlockWithPin(_pc, _stick, Pin, _deviceSecret));
        Assert.Equal(Enrolment.Rekeyed, error.Message);
    }

    // ---- the machine file itself ----

    [Fact]
    public void The_machine_file_never_holds_the_usb_secret_or_the_pin()
    {
        Enrol();

        var text = File.ReadAllText(MachineStore.PathIn(_pc));
        var keyfile = VaultStorage.ReadKeyfile(_stick);

        Assert.DoesNotContain(Pin, text);
        Assert.DoesNotContain(Convert.ToBase64String(keyfile.UsbSecret), text);
        Assert.DoesNotContain(Convert.ToBase64String(_deviceSecret), text);
    }

    [Fact]
    public void Forgetting_a_machine_leaves_the_vault_alone()
    {
        Enrol();
        MachineStore.Forget(_pc);

        Assert.False(MachineStore.IsEnrolled(_pc));
        Assert.NotNull(Enrolment.UnlockWithPhrase(_pc, _stick, _phrase));
    }
}

internal static class KeyWrapNames
{
    public const string Pin = "pin";
}

/// <summary>The real TPM on this machine. Uses its own key name so it cannot disturb a real setup.</summary>
[SupportedOSPlatform("windows")]
/// <summary>
/// Against this PC's real TPM. There is deliberately no wrong-PIN test here: the chip counts
/// every wrong PIN, the count is shared with Windows Hello, and after 32 both lock. A test that
/// ran on every build would walk the owner towards that. The wrong-PIN path was checked by hand
/// once (the chip refused with NTE_PERM and its counter went up by one), and ChipPinTests
/// covers what the app does with a refusal.
/// </summary>
[Collection("chip")]
public class DeviceSecretTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pv-dev-" + Guid.NewGuid().ToString("N")[..8]);
    private const string Pin = "482917";

    /// <summary>
    /// Whether this PC has a TPM, asked of Windows' own TPM service. Not DeviceSecret.TpmIsUsable:
    /// when that probe broke, these tests asked it, heard "no chip", and passed on the fallback.
    /// </summary>
    private static bool ChipPresent()
        => OperatingSystem.IsWindows() && Tbsi_GetDeviceInfo(Marshal.SizeOf<TpmInfo>(), out var info) == 0 && info.TpmVersion == 2;

    [DllImport("tbs.dll")] private static extern int Tbsi_GetDeviceInfo(int size, out TpmInfo info);
    [StructLayout(LayoutKind.Sequential)] private struct TpmInfo { public int StructVersion, TpmVersion, TpmInterfaceType, TpmImpRevision; }

    // Plain deletes, not DeviceSecret.Forget: Forget also removes the old-style named key,
    // which on a real PC belongs to the owner's own set-up.
    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void The_same_secret_comes_back_with_the_same_PIN()
    {
        var made = DeviceSecret.Create(Pin);

        var (secret, protection) = DeviceSecret.Open(made.Sealed, Pin);

        Assert.Equal(32, secret.Length);
        Assert.Equal(made.Secret, secret);
        Assert.Equal(made.Protection, protection);
    }

    [Fact]
    public void The_secret_is_not_sitting_in_the_sealed_bytes_in_the_clear()
    {
        var made = DeviceSecret.Create(Pin);
        if (made.Protection == DeviceProtection.UserFile) return;   // Linux with no chip: only the file's permissions protect it, as the app says
        Assert.DoesNotContain(Convert.ToHexString(made.Secret), Convert.ToHexString(made.Sealed));
    }

    /// <summary>
    /// The chip's key travels inside the sealed bytes, so they open from wherever they are kept -
    /// a moved folder, or out of a Store app's AppData. The old way kept the key in Windows' own
    /// files, which the Store deletes on uninstall.
    /// </summary>
    [Fact]
    public void Nothing_is_left_behind_in_Windows_key_folder()
    {
        if (!ChipPresent()) return;   // a PC without a TPM uses Windows' own protection instead
        var keys = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Crypto", "PCPKSP");
        int Count() => Directory.Exists(keys) ? Directory.GetFiles(keys, "*", SearchOption.AllDirectories).Length : 0;

        int before = Count();
        DeviceSecret.Open(DeviceSecret.Create(Pin).Sealed, Pin);

        Assert.Equal(before, Count());
    }

    /// <summary>
    /// 1.0.1 failed to use the chip on some PCs that had one and sealed with Windows' own
    /// protection instead. The first unlock after the update must move that to the chip, into
    /// machine.pvm, and leave no copy behind that opens without the chip.
    /// </summary>
    [Fact]
    public void A_set_up_that_Windows_sealed_moves_to_the_chip_on_the_first_unlock()
    {
        if (!ChipPresent()) return;

        // The upgrade ends by deleting 1.0.1's no-PIN chip key. On a PC where that belongs to a
        // real 1.0.1 set-up, this test must not be what deletes it.
        if (CngKey.Exists(DeviceSecret.LegacyTpmKeyName, new CngProvider("Microsoft Platform Crypto Provider"))) return;

        var secret = RandomNumberGenerator.GetBytes(32);
        MachineStore.Write(_folder, new MachineFile { Protection = DeviceProtection.Dpapi });
        File.WriteAllBytes(Path.Combine(_folder, DeviceSecret.FileName),
                           [.. "PVDS"u8, 1, .. ProtectedData.Protect(secret, null, DataProtectionScope.CurrentUser)]);

        DeviceSecret.UpgradeIfOld(_folder, Pin);

        var machine = MachineStore.Read(_folder);
        Assert.Equal(DeviceProtection.Tpm, machine.Protection);
        Assert.Equal(2, machine.Device![4]);   // "PVDS" then kind 2: the chip checks the PIN
        Assert.Equal(secret, DeviceSecret.Open(_folder, Pin).Secret);
        Assert.False(File.Exists(Path.Combine(_folder, DeviceSecret.FileName)));
    }

    /// <summary>
    /// The other tests would all pass if the chip step quietly fell back to Windows' own
    /// protection - which it once did. On a PC with a chip, the chip must be what is used.
    /// </summary>
    [Fact]
    public void On_a_PC_with_a_chip_the_chip_is_what_seals_it()
    {
        if (!ChipPresent()) return;

        Assert.True(DeviceSecret.TpmIsUsable(), "Windows says there is a TPM, but PassVault could not use it");

        var made = DeviceSecret.Create(Pin);

        Assert.Equal(DeviceProtection.Tpm, made.Protection);
        Assert.Equal(2, made.Sealed[4]);   // "PVDS" then kind 2
        Assert.Equal(DeviceProtection.Tpm, DeviceSecret.Open(made.Sealed, Pin).Protection);
    }

    [Fact]
    public void A_missing_secret_says_so()
        => Assert.Throws<InvalidOperationException>(() => DeviceSecret.Open(_folder, Pin));

    /// <summary>The upgrade runs after the vault has opened, and nothing it hits may undo that.</summary>
    [Fact]
    public void An_upgrade_that_cannot_happen_never_throws()
        => DeviceSecret.UpgradeIfOld(_folder, Pin);   // no set-up here at all
}
