using PassVault.Core.Vault;

namespace PassVault.Core.Usb;

/// <summary>
/// Reading and writing the two files that live on the stick:
/// <c>&lt;drive&gt;\PassVault\keyfile.pvk</c> and <c>&lt;drive&gt;\PassVault\vault.pv</c>
///
/// Everything here works on any folder, so the same code handles a real stick, a stand-in
/// folder in a test, and later the mirror copy kept on each PC.
/// </summary>
public static class VaultStorage
{
    public const string FolderName = "PassVault";
    public const string KeyfileName = "keyfile.pvk";
    public const string VaultName = "vault.pv";

    public static string FolderOn(string root) => Path.Combine(root, FolderName);
    public static string KeyfilePathOn(string root) => Path.Combine(FolderOn(root), KeyfileName);
    public static string VaultPathOn(string root) => Path.Combine(FolderOn(root), VaultName);

    /// <summary>
    /// Only looks - it is asked every two seconds, so it must never finish another app's write.
    /// A copy under .bak counts, for the keyfile as for the vault: a stick pulled out between a
    /// write's two moves has no keyfile.pvk, and was called empty.
    /// </summary>
    public static bool IsSetUp(string root)
        => HasCopy(KeyfilePathOn(root)) && VaultExists(root);

    /// <summary>
    /// Set up a fresh stick: a new vault, a new keyfile, a new 12-word phrase.
    /// The phrase is returned once and never stored - write it down or lose it.
    /// Refuses to run if this stick is already set up.
    /// </summary>
    public static (string Phrase, Keyfile Keyfile) Initialise(string root)
    {
        if (IsSetUp(root))
            throw new InvalidOperationException(
                "This stick is already set up. Setting it up again would throw away the vault on it.");

        // A vault whose keyfile has gone missing is still somebody's vault, and its 12 words
        // still open it. IsSetUp wants both files, so it called this stick empty - and setting
        // it up moved that vault to .bak, where the very next save deleted it.
        if (VaultExists(root))
            throw new InvalidOperationException(
                "This stick already holds a Threeward vault, though its keyfile is missing. Setting it up "
                + "again would throw that vault away - and your 12 words still open it.");

        Directory.CreateDirectory(FolderOn(root));

        var (file, masterKey, phrase) = VaultFile.Create();
        var keyfile = Keyfile.Create();

        WriteFileSafely(VaultPathOn(root), file);
        WriteFileSafely(KeyfilePathOn(root), keyfile.ToBytes());

        Array.Clear(masterKey);
        return (phrase, keyfile);
    }

    /// <summary>
    /// Read the same way as the vault, because it is written the same way. Pulled out between the
    /// two moves, the new keyfile is put in place: Replace stick writes it before the vault, so the
    /// vault beside it is still the old one, the 12 words written down still open it, and a PC set
    /// up before sees a keyfile it does not know and asks to be set up again - no PIN try counted.
    /// </summary>
    public static Keyfile ReadKeyfile(string root)
        => Keyfile.FromBytes(ReadNewestCopy(KeyfilePathOn(root), "There is no Threeward keyfile on this drive."));

    public static bool VaultExists(string root) => HasCopy(VaultPathOn(root));

    private static bool HasCopy(string path) => File.Exists(path) || File.Exists(path + BackupSuffix);

    /// <summary>
    /// Read the vault. If the stick was pulled out mid-save, the main file can be missing
    /// while the previous copy is still there - so fall back to it rather than failing.
    /// </summary>
    public static byte[] ReadVault(string root)
        => ReadNewestCopy(VaultPathOn(root), "There is no vault on this drive.");

    /// <summary>
    /// Read a file that is only ever written through <see cref="WriteFileSafely"/>: finish an
    /// interrupted write first, then the file itself, then the copy it replaced.
    /// </summary>
    public static byte[] ReadNewestCopy(string path, string whenMissing)
    {
        FinishInterruptedWrite(path);

        if (File.Exists(path)) return File.ReadAllBytes(path);

        var backup = path + BackupSuffix;
        if (File.Exists(backup)) return File.ReadAllBytes(backup);

        throw new FileNotFoundException(whenMissing, path);
    }

    /// <summary>
    /// Pick up where WriteFileSafely was interrupted.
    ///
    /// If the stick was pulled between moving the old file aside and moving the new one into
    /// place, the newest save is sitting there complete, under .tmp. Putting it back is not
    /// just tidiness: falling through to the .bak instead hands back a vault one save older
    /// than this machine has already seen, and the rollback check then accuses the user of
    /// putting an old copy back. Two safety features were fighting each other.
    ///
    /// The .tmp is only ever consulted when the real file is missing, and it is written in
    /// full before either move happens - so it cannot be a half-written file.
    /// </summary>
    private static void FinishInterruptedWrite(string path)
    {
        var temp = path + TempSuffix;
        if (File.Exists(path) || !File.Exists(temp)) return;

        try { File.Move(temp, path); }
        catch (IOException) { /* Read-only stick. The .bak below still opens. */ }
        catch (UnauthorizedAccessException) { }
    }

    public static void WriteVault(string root, byte[] file) => WriteFileSafely(VaultPathOn(root), file);

    public const string BackupSuffix = ".bak";
    public const string TempSuffix = ".tmp";

    /// <summary>
    /// Never write straight over the vault. Write a new file first, move the old one aside,
    /// then put the new one in place - so pulling the stick out at the wrong moment leaves
    /// you with one good copy instead of half a file.
    /// </summary>
    public static void WriteFileSafely(string path, byte[] bytes)
    {
        var temp = path + TempSuffix;
        var backup = path + BackupSuffix;

        File.WriteAllBytes(temp, bytes);

        if (File.Exists(path))
        {
            if (File.Exists(backup)) File.Delete(backup);
            File.Move(path, backup);
        }

        File.Move(temp, path);
    }
}
