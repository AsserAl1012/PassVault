using System.Security.Cryptography;
using System.Text;

namespace PassVault.Core.Crypto;

/// <summary>
/// One locked-away copy of the master key - one per way in. The name is stored in the
/// vault header and is authenticated, so each unlock opens exactly the slot it expects.
/// We never loop over slots trying each one until something works.
/// </summary>
public sealed class KeySlot
{
    public string Name { get; set; } = "";

    /// <summary>Base64, 16 bytes.</summary>
    public string Salt { get; set; } = "";

    /// <summary>Base64 of nonce(12) || ciphertext || tag(16).</summary>
    public string Blob { get; set; } = "";
}

public static class KeyWrap
{
    public const string RecoverySlot = "recovery";
    public const string PinSlot = "pin";
    /// <summary>A PIN is 4 to 12 digits. The one check lives here, where the PIN becomes key material.</summary>
    public const int MinPinLength = 4;
    public const int MaxPinLength = 12;
    public const int SecretSize = 32;

    // ---- recovery phrase ----

    public static KeySlot WrapWithPhrase(byte[] masterKey, string phrase, string vaultId, KdfSettings kdf)
    {
        var salt = RandomNumberGenerator.GetBytes(KdfSettings.SaltSize);
        var key = Kdf.Derive(Mnemonic.Normalise(phrase), salt, kdf);
        var blob = Aead.Seal(key, masterKey, PhraseAad(vaultId));
        CryptographicOperations.ZeroMemory(key);

        return new KeySlot
        {
            Name = RecoverySlot,
            Salt = Convert.ToBase64String(salt),
            Blob = Convert.ToBase64String(blob),
        };
    }

    public static byte[] UnwrapWithPhrase(KeySlot slot, string phrase, string vaultId, KdfSettings kdf)
        => Unwrap(slot, RecoverySlot, Encoding.UTF8.GetBytes(Mnemonic.Normalise(phrase)), PhraseAad(vaultId), kdf, DamagedVault);

    // ---- USB stick + this machine's chip + PIN ----

    public static KeySlot WrapWithPin(
        byte[] masterKey, byte[] usbSecret, byte[] deviceSecret, string pin,
        string vaultId, string machineId, KdfSettings kdf)
    {
        var salt = RandomNumberGenerator.GetBytes(KdfSettings.SaltSize);
        var key = Kdf.Derive(PinInput(usbSecret, deviceSecret, pin), salt, kdf);
        var blob = Aead.Seal(key, masterKey, PinAad(vaultId, machineId));
        CryptographicOperations.ZeroMemory(key);

        return new KeySlot
        {
            Name = PinSlot,
            Salt = Convert.ToBase64String(salt),
            Blob = Convert.ToBase64String(blob),
        };
    }

    public static byte[] UnwrapWithPin(
        KeySlot slot, byte[] usbSecret, byte[] deviceSecret, string pin,
        string vaultId, string machineId, KdfSettings kdf)
        => Unwrap(slot, PinSlot, PinInput(usbSecret, deviceSecret, pin), PinAad(vaultId, machineId), kdf, DamagedSetUp);

    // ---- a slot that cannot even be read ----

    public const string DamagedVault =
        "This vault file is damaged, so it cannot be opened. Another copy of it - the spare copy on this PC, "
        + "or a backup file - plus your 12 words will get everything back.";

    public const string DamagedSetUp =
        "This PC's setup file is damaged, so no PIN can open your vault here. Your 12 words still open it.";

    /// <summary>
    /// Whether a key could open this slot at all: the right kind, a base64 salt of 16 bytes, a base64
    /// blob long enough for a nonce and a tag, settings Argon2 can run that give an AES key. Asks for
    /// no key, so the start screens ask it before showing a PIN box - no PIN opens a slot that fails it,
    /// and only setting the PC up again with the 12 words writes a new one.
    /// </summary>
    public static bool CanTry(KeySlot slot, string expected, KdfSettings kdf)
        => slot is { Salt: { } salt, Blob: { } blob } && slot.Name == expected
           && kdf is { Algo: "argon2id", Parallelism: 1, Iterations: >= 1, MemoryKiB: >= 8, OutputBytes: Aead.KeySize }
           && Convert.TryFromBase64String(salt, new byte[KdfSettings.SaltSize], out var saltSize) && saltSize == KdfSettings.SaltSize
           && Convert.TryFromBase64String(blob, new byte[blob.Length], out var blobSize) && blobSize >= Aead.NonceSize + Aead.TagSize;

    /// <summary>
    /// A slot that fails CanTry is a damaged file, not a wrong key, so it says so in plain words
    /// (InvalidDataException) before any key is made. Never as CryptographicException, which is what a
    /// wrong PIN or wrong words throw - and the PIN unlock counts those as wrong tries.
    /// </summary>
    private static byte[] Unwrap(KeySlot slot, string expected, byte[] secret, byte[] aad, KdfSettings kdf, string damaged)
    {
        if (!CanTry(slot, expected, kdf)) throw new InvalidDataException(damaged);

        var key = Kdf.Derive(secret, Convert.FromBase64String(slot.Salt), kdf);
        try
        {
            return Aead.Open(key, Convert.FromBase64String(slot.Blob), aad);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    /// <summary>
    /// The bytes fed to Argon2id: usbSecret(32) || deviceSecret(32) || PIN as 4 to 12 ASCII digits.
    /// Plain concatenation, because Argon2's own "secret" parameter does not exist in libsodium on
    /// iOS. It still reads back only one way: both secrets are always exactly 32 bytes, so the PIN
    /// is simply everything after them. A 4-digit PIN gives exactly the 68 bytes it always did,
    /// so every existing PIN slot, and the test vectors shared with the Swift code, are unchanged.
    /// </summary>
    public static byte[] PinInput(byte[] usbSecret, byte[] deviceSecret, string pin)
    {
        if (usbSecret.Length != SecretSize)
            throw new ArgumentException($"USB secret must be {SecretSize} bytes.", nameof(usbSecret));
        if (deviceSecret.Length != SecretSize)
            throw new ArgumentException($"Device secret must be {SecretSize} bytes.", nameof(deviceSecret));
        if (pin.Length is < MinPinLength or > MaxPinLength || !pin.All(char.IsAsciiDigit))
            throw new ArgumentException($"The PIN must be {MinPinLength} to {MaxPinLength} digits.", nameof(pin));

        var input = new byte[SecretSize * 2 + pin.Length];
        usbSecret.CopyTo(input, 0);
        deviceSecret.CopyTo(input, SecretSize);
        Encoding.ASCII.GetBytes(pin).CopyTo(input, SecretSize * 2);
        return input;
    }

    private static byte[] PhraseAad(string vaultId) => Encoding.UTF8.GetBytes($"pv1:slot:recovery:{vaultId}");

    private static byte[] PinAad(string vaultId, string machineId) => Encoding.UTF8.GetBytes($"pv1:slot:pin:{vaultId}:{machineId}");
}
