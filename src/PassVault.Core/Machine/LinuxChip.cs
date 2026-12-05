using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace PassVault.Core.Machine;

/// <summary>
/// This PC's TPM chip on Linux. Same job as on Windows: the secret is sealed so the chip only gives
/// it back for the right PIN, and the chip counts wrong PINs itself.
///
/// Threeward speaks to the chip itself: TPM 2.0 commands written straight to /dev/tpmrm0. No other
/// program is started, so the PIN and the secret never pass through one - with linux.hide_memory on,
/// none of your other programs can read them on the way. (Up to 1.1.0 this went through tpm2-tools.)
///
/// The sealed object never names a key kept anywhere on disk. Its parent is made again from
/// the chip's own seed on every use (the same template always gives the same key), so all
/// there is to keep is what lands in machine.pvm. Clearing the chip changes the seed, and the
/// secret is gone - which is the point.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class LinuxChip
{
    public const byte Kind = 3;       // payload: pubLength(2) || public part || private part
    public const byte FileKind = 4;   // payload: the secret itself, kept in a file only you can read

    /// <summary>False when the user turned the chip off in the settings (chip.use = "off").</summary>
    public static bool Allowed { get; set; } = true;

    /// <summary>
    /// The chip: the kernel's resource manager for it, which several programs can share and which
    /// tidies up after each one. Tests point this at a software TPM's socket instead.
    /// </summary>
    public static string Device { get; set; } = "/dev/tpmrm0";

    /// <summary>A chip to use.</summary>
    public static bool HasChip => Allowed && File.Exists(Device);

    /// <summary>
    /// True when this chip has no lockout password - usual on a PC that only ever ran Linux. Then
    /// anyone who can reach the chip, root or someone booting another system on this PC, can wipe
    /// its count of wrong PINs, and the PIN's length is what is left. Windows sets that password;
    /// Linux distributions do not. Said to the user, never hidden.
    /// </summary>
    public static bool LockoutCanBeReset()
    {
        try
        {
            using var chip = Connect();
            // TPM_PT_PERMANENT, alone: moreData(1) capability(4) count(4) property(4) value(4).
            var said = Send(chip, GetCapability, [], null, [.. U32(TpmProperties), .. U32(PtPermanent), .. U32(1)]);
            return (BinaryPrimitives.ReadUInt32BigEndian(said.AsSpan(13)) & LockoutAuthSet) == 0;
        }
        catch (Exception ex) when (ex is ChipUnavailableException or CryptographicException)
        {
            return false;   // cannot tell - and set-up says what is wrong with the chip on its own
        }
    }

    /// <summary>
    /// Seal with the chip when there is one, proving the round trip before trusting it. Like
    /// Windows, a PC with a chip never falls back to something weaker: a failure is shown.
    /// </summary>
    public static DeviceSecret.Made Seal(byte[] secret, string pin)
    {
        if (!HasChip) return new(secret, DeviceProtection.UserFile, DeviceSecret.Pack(FileKind, secret));

        byte[] payload;
        using (var chip = Connect())
        {
            uint parent = MakeParent(chip);
            try
            {
                // TPM2_Create: the secret as the sealed object's data, the PIN as its own password.
                byte[] sensitive = [.. Sized(Encoding.ASCII.GetBytes(pin)), .. Sized(secret)];
                var made = Send(chip, Create, [parent], [], [.. Sized(sensitive), .. Sized(SealTemplate), 0, 0, 0, 0, 0, 0]);

                // parameterSize(4), then the private part and the public part, each with its length in front.
                int privateEnd = End(made, 4), publicEnd = End(made, privateEnd);
                var pub = made[privateEnd..publicEnd];
                payload = [(byte)pub.Length, (byte)(pub.Length >> 8), .. pub, .. made[4..privateEnd]];   // little-endian, as 1.1.0 wrote it
            }
            finally
            {
                Flush(chip, parent);
            }
        }

        if (!Open(Kind, payload, pin).Secret.AsSpan().SequenceEqual(secret))
            throw new CryptographicException("The chip did not give the secret back.");

        return new(secret, DeviceProtection.Tpm, DeviceSecret.Pack(Kind, payload));
    }

    public static (byte[] Secret, DeviceProtection Protection) Open(byte kind, byte[] payload, string pin)
    {
        if (kind == FileKind) return (payload, DeviceProtection.UserFile);
        if (kind != Kind)
            throw new InvalidDataException("This machine's own secret was made on another kind of PC. Set this machine up again with your 12 words.");

        int pubLength = BinaryPrimitives.ReadUInt16LittleEndian(payload);
        if (payload.Length < 2 + pubLength)
            throw new InvalidDataException("This machine's own secret is damaged.");

        using var chip = Connect();
        uint parent;
        try
        {
            parent = MakeParent(chip);
        }
        catch (ChipSaidNo)
        {
            // The parent is made from the chip's seed, even on a cleared chip - so failing here is
            // only ever "not now". Escaping as it was, it kept the PIN try it had been counted.
            throw new PinRefusedException(lockedOut: true);
        }

        try
        {
            uint sealedObject;
            try
            {
                // TPM2_Load takes the private part first.
                sealedObject = Handle(Send(chip, Load, [parent], [], [.. payload[(2 + pubLength)..], .. payload[2..(2 + pubLength)]]));
            }
            catch (ChipSaidNo no) when (no.NotNow)
            {
                throw new PinRefusedException(lockedOut: true);
            }
            catch (ChipSaidNo no)
            {
                // Only the chip that sealed it can load it: this one was cleared, or it is another PC.
                throw new CryptographicException(
                    "This PC's chip no longer knows this secret - it was cleared, or this is another PC.", no);
            }

            try
            {
                var said = Send(chip, Unseal, [sealedObject], Encoding.ASCII.GetBytes(pin), []);
                return (said[6..End(said, 4)], DeviceProtection.Tpm);   // parameterSize(4), then the secret with its length in front
            }
            catch (ChipSaidNo no)
            {
                // The object loaded, so the chip is the right one. A refusal is a wrong PIN - counted by
                // the chip - or "not now": resting after too many, or busy. Never "set this PC up again".
                throw new PinRefusedException(lockedOut: !no.WrongPassword);
            }
            finally
            {
                Flush(chip, sealedObject);
            }
        }
        finally
        {
            Flush(chip, parent);
        }
    }

    /// <summary>
    /// The parent key, made again from the chip's seed. A fast elliptic-curve key: an RSA one takes
    /// seconds on a real chip.
    ///
    /// Outside the chip's lockout ("noda"). It has no password, so lockout guards nothing on it -
    /// and when the chip rested, it refused to use the parent at all, which read as "the chip was
    /// cleared, set this PC up again". The secret under it, which needs the PIN, stays inside it.
    /// </summary>
    private static uint MakeParent(Stream chip)
        => Handle(Send(chip, CreatePrimary, [Owner], [], [0, 4, 0, 0, 0, 0, .. Sized(ParentTemplate), 0, 0, 0, 0, 0, 0]));

    /// <summary>
    /// Byte for byte what 1.1.0's "tpm2_createprimary -C o -G ecc -g sha256 -a restricted|decrypt|
    /// fixedtpm|fixedparent|sensitivedataorigin|userwithauth|noda" sent. The same template gives the
    /// same key, so set-ups made then still open - and a test seals with the tools to prove it.
    /// </summary>
    private static readonly byte[] ParentTemplate = Convert.FromHexString(
        "0023" + "000B" + "00030472" + "0000"   // ECC, SHA-256, those attributes, no policy
        + "0006" + "0080" + "0043"              // what it seals with: AES, 128 bits, CFB
        + "0010" + "0003" + "0010"              // no signing scheme, curve NIST P-256, no KDF
        + "0000" + "0000");                     // no point yet: the chip makes it

    /// <summary>
    /// Data kept as it is (keyedhash, no scheme), SHA-256, fixedtpm|fixedparent|userwithauth: the PIN
    /// is its password, and it is not noda, so the chip counts every wrong one. As tpm2_create made it.
    /// </summary>
    private static readonly byte[] SealTemplate = Convert.FromHexString("0008" + "000B" + "00000052" + "0000" + "0010" + "0000");

    /// <summary>Done with an object. /dev/tpmrm0 would also drop it when Threeward lets go; a software TPM would not.</summary>
    private static void Flush(Stream chip, uint handle) => Send(chip, FlushContext, [], null, U32(handle));

    private static Stream Connect()
    {
        try
        {
            if (Device.StartsWith("/dev/"))
                return new FileStream(Device, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, bufferSize: 0);
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);   // a software TPM
            socket.Connect(new UnixDomainSocketEndPoint(Device));
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch (UnauthorizedAccessException)
        {
            throw new ChipUnavailableException(
                "Threeward cannot reach this PC's TPM chip. Add yourself to the tss group (sudo usermod -aG tss $USER), then log out and back in.");
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            throw new ChipUnavailableException($"Threeward cannot reach this PC's TPM chip: {ex.Message}");
        }
    }

    /// <summary>
    /// One TPM 2.0 command, and what follows the 10-byte header of the chip's answer. Given a password -
    /// empty for the parent, which has none - the command carries it in a password session (TPM_RS_PW).
    /// </summary>
    private static byte[] Send(Stream chip, uint command, uint[] handles, byte[]? password, byte[] parameters)
    {
        byte[] session = password is null ? [] : [.. U32(9 + (uint)password.Length), .. U32(PasswordSession), 0, 0, 0, .. Sized(password)];
        byte[] body = [.. handles.SelectMany(U32), .. session, .. parameters];
        byte[] sent = [.. U16(password is null ? NoSessions : Sessions), .. U32(10 + (uint)body.Length), .. U32(command), .. body];

        var answer = new byte[4096];   // the most a TPM ever answers
        for (int tries = 1; ; tries++)
        {
            int got = 0;
            try
            {
                chip.Write(sent);   // in one piece: the device takes a command in a single write
                while (got < 10 || got < BinaryPrimitives.ReadUInt32BigEndian(answer.AsSpan(2)))
                {
                    int read = chip.Read(answer, got, answer.Length - got);
                    if (read == 0) throw new IOException("it stopped answering.");
                    got += read;
                }
            }
            catch (IOException ex)
            {
                throw new ChipUnavailableException($"Threeward lost touch with this PC's TPM chip: {ex.Message}");
            }

            uint code = BinaryPrimitives.ReadUInt32BigEndian(answer.AsSpan(6));
            if (code == 0) return answer[10..got];

            // Yielded, testing, retry: the chip did nothing and asks for the command again. The library
            // under tpm2-tools sent it again, up to five times in all - so swtpm's "retry" on the first
            // unseal after it starts never showed, and read as "not now" here until this did the same.
            if (code is not (Yielded or Testing or Retry) || tries == 5) throw new ChipSaidNo(command, code);
        }
    }

    private const ushort NoSessions = 0x8001, Sessions = 0x8002;
    private const uint CreatePrimary = 0x131, Create = 0x153, Load = 0x157, Unseal = 0x15E, FlushContext = 0x165, GetCapability = 0x17A;
    private const uint Owner = 0x40000001, PasswordSession = 0x40000009;
    private const uint TpmProperties = 6, PtPermanent = 0x200, LockoutAuthSet = 1 << 2;
    private const uint Yielded = 0x908, Testing = 0x90A, Retry = 0x922;

    private static byte[] U16(int value) => [(byte)(value >> 8), (byte)value];
    private static byte[] U32(uint value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
    private static byte[] Sized(byte[] data) => [.. U16(data.Length), .. data];   // a TPM2B: its length, then itself
    private static int End(byte[] data, int at) => at + 2 + BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(at));   // where the TPM2B at 'at' ends
    private static uint Handle(byte[] answer) => BinaryPrimitives.ReadUInt32BigEndian(answer);

    /// <summary>
    /// The chip refused. Carries the TPM's own response code. A kind of CryptographicException, so a
    /// failed set-up reaches the user as a message, not a crash.
    /// </summary>
    private sealed class ChipSaidNo(uint command, uint code)
        : CryptographicException($"This PC's TPM chip refused (command 0x{command:X}, response code 0x{code:X}).")
    {
        /// <summary>
        /// TPM_RC_AUTH_FAIL (counted towards lockout) or TPM_RC_BAD_AUTH. Both are format-one codes,
        /// so the low byte holds the error whichever session it was reported against.
        /// </summary>
        public bool WrongPassword => (code & 0xFF) is 0x8E or 0xA2;

        /// <summary>A TPM warning - lockout (0x921), busy, retry: the chip is fine and will answer later.</summary>
        public bool NotNow => (code & 0x80) == 0 && (code & 0xF00) == 0x900;
    }
}
