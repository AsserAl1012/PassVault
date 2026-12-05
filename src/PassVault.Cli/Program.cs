using PassVault.Core.Config;
using PassVault.Core.Crypto;
using PassVault.Core.Import;
using PassVault.Core.Machine;
using PassVault.Core.Model;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

// The console tool: everything the app does, without a window - for scripts, for testing, and
// for people who would rather type.

LinuxProtection.StartHidden();   // on Linux, before anything else: see there

// "--set key=value" can go anywhere, any number of times; what is left is the command.
var overrides = new List<string>();
var rest = new List<string>();
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--set" && i + 1 < args.Length) overrides.Add(args[++i]);
    else if (args[i].StartsWith("--set=")) overrides.Add(args[i][6..]);
    else rest.Add(args[i]);
}
args = [.. rest];

try
{
    MachineStore.MoveFromOldPlace();
    Current.Settings = Settings.Load(overrides: overrides);
    foreach (var problem in Current.Settings.Problems) Console.Error.WriteLine($"settings: {problem}");
    foreach (var problem in LinuxProtection.Apply(Current.Settings)) Console.Error.WriteLine($"protection: {problem}");
    UsbDetect.ExtraPlaces.AddRange(Current.Settings.ExtraStickPlaces);
    if (!OperatingSystem.IsWindows()) LinuxChip.Allowed = Current.Settings.UseChip;

    // On its own, in a terminal, passvault opens full screen. Piped or scripted, it explains itself.
    if (args.Length == 0)
        return Console.IsInputRedirected || Console.IsOutputRedirected ? Help() : PassVault.Cli.Tui.Run(Current.Settings);

    return args[0].ToLowerInvariant() switch
    {
        "config" => Config(args.Length > 1 ? args[1] : ""),
        "generate" => Generate(),
        "find" => Find(),
        "init" => Init(Drive(args)),
        "enrol" or "enroll" => Enrol(Drive(args)),
        "status" => Status(Drive(args)),
        "list" => List(Drive(args)),
        "add" => Add(Drive(args)),
        "backup" => Backup(Drive(args), args.Length > 2 ? args[2] : null),
        "import" => Import(Drive(args), args.Length > 2 ? args[2]
                       : throw new ArgumentException("Which file? For example:  threeward import /media/you/STICK ~/Downloads/passwords.csv")),
        "forget" => Forget(),
        _ => Help(),
    };
}
catch (UnlockException ex)
{
    Console.WriteLine($"\n{ex.Message}");
    return 1;
}
catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or InvalidDataException
                               or ArgumentException or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException
                               or PinRefusedException or ChipUnavailableException or ChipLostException or SaveRefusedException)
{
    Console.WriteLine($"\n{ex.Message}");
    return 1;
}

static int Help()
{
    Console.WriteLine($"""
        Threeward {Current.Version}, in the console

          (nothing)         open Threeward full screen in this terminal

          find              show every USB stick Threeward can see
          init   <drive>    set up a fresh stick, prints your 12 words
          enrol  <drive>    set this PC up: 12 words once, then choose a PIN
          status <drive>    what is on that stick, and how this PC is set up
          list   <drive>    open the vault and show your credentials
          add    <drive>    open the vault and add one credential
          backup <drive> [folder] save a copy of the encrypted vault - no PIN needed
          import <drive> <file>   bring in a .csv from a browser or another password manager
          forget            undo this PC's setup (the vault is untouched)
          generate          print a new strong password
          config            show every setting, where the file is, and anything wrong in it
          config init       write a settings file with every setting explained

          --set key=value   change a setting for this run only, e.g. --set generator.length=32

        Once this PC is set up, list and add ask for your PIN.
        Before that, and any time the PIN is locked out, they ask for your 12 words.

        Example:  threeward enrol "E:\"      on Linux:  threeward enrol "/media/you/STICK"
        """);
    return 0;
}

static int Config(string what)
{
    var path = Settings.DefaultPath;
    if (what == "init")
    {
        if (File.Exists(path))
        {
            Console.WriteLine($"There is a settings file already - left alone:\n  {path}");
            return 1;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Settings.Template.Replace("\r\n", "\n") + "\n");
        Console.WriteLine($"Written, with every setting at its default and explained:\n  {path}");
        return 0;
    }

    var s = Current.Settings;
    Console.WriteLine($"settings file   {path}{(File.Exists(path) ? "" : "   (not there - all defaults; 'config init' writes one)")}");
    Console.WriteLine($"""

        lock.after_minutes            = {s.LockAfterMinutes}
        lock.when_stick_removed       = {Bool(s.LockWhenStickRemoved)}
        lock.when_screen_locks        = {Bool(s.LockWhenScreenLocks)}
        clipboard.clear_after_seconds = {s.ClearClipboardAfterSeconds}
        generator.length              = {s.GeneratorLength}
        generator.symbols             = {Bool(s.GeneratorSymbols)}
        pin.min_length                = {s.MinPinLength}
        sticks.extra_places           = [{string.Join(", ", s.ExtraStickPlaces.Select(p => $"\"{p}\""))}]
        chip.use                      = "{(s.UseChip ? "auto" : "off")}"
        look.theme                    = "{s.Theme}"
        look.font_size                = {s.FontSize}
        look.backend                  = "{s.Backend}"
        linux.hide_memory             = {Bool(s.HideMemory)}
        linux.block_network           = {Bool(s.BlockNetwork)}
        """);
    if (s.Problems.Count > 0) Console.WriteLine($"\n{s.Problems.Count} problem(s) - listed above.");
    return s.Problems.Count == 0 ? 0 : 1;

    static string Bool(bool b) => b ? "true" : "false";
}

static int Generate()
{
    Console.WriteLine(PasswordGenerator.Make(Current.Settings.GeneratorLength, Current.Settings.GeneratorSymbols));
    return 0;
}

static int Find()
{
    var sticks = UsbDetect.Find();
    if (sticks.Count == 0)
    {
        Console.WriteLine("No USB stick found that this PC can read.");
        Console.WriteLine("If one is plugged in, this PC may not understand its filesystem");
        Console.WriteLine("(a Linux drive, for example) - it gets no drive letter and cannot be used.");
        return 1;
    }

    foreach (var stick in sticks)
        Console.WriteLine($"  {stick}{(stick.IsSetUp ? "   <- Threeward is set up here" : "")}");

    return 0;
}

static int Init(string root)
{
    if (VaultStorage.IsSetUp(root))
    {
        Console.WriteLine($"{root} is already set up. Setting it up again would throw away the vault on it.");
        return 1;
    }

    var (phrase, keyfile) = VaultStorage.Initialise(root);

    Console.WriteLine($"Set up {root}  (stick {keyfile.ShortId})\n");
    Console.WriteLine("YOUR 12-WORD RECOVERY PHRASE - write it down now, on paper:\n");
    PrintPhrase(phrase);
    Console.WriteLine("""

        This is shown once and is not stored anywhere. It is the only way back in
        if the stick is lost or broken. Anyone who reads it owns your passwords.

        Next:  threeward enrol <drive>
        """);
    return 0;
}

static int Enrol(string root)
{
    var folder = MachineStore.DefaultFolder;

    if (MachineStore.IsEnrolled(folder))
    {
        Console.WriteLine("This PC is already set up. Run 'forget' first if you want to start again.");
        return 1;
    }
    if (!VaultStorage.IsSetUp(root))
    {
        Console.WriteLine($"{root} has no Threeward on it. Run:  threeward init {root}");
        return 1;
    }

    Console.Write("Your 12 words: ");
    var phrase = Console.ReadLine() ?? "";

    var pin = NewPin();

    var (_, protection) = Unlocker.SetUpThisPc(folder, root, phrase, pin);

    Console.WriteLine($"\nThis PC is set up. From now on: stick in, PIN, done.");
    Console.WriteLine($"  machine secret   {Describe(protection)}");
    Console.WriteLine($"  spare vault      {MachineStore.MirrorVaultPathIn(folder)}");
    if (Unlocker.Weakness(protection) is { } weakness) Console.WriteLine($"\nHeads up: {weakness}");
    return 0;
}

static int Status(string root)
{
    Console.WriteLine($"Threeward {Current.Version}" + Environment.NewLine);
    if (LinuxProtection.Describe() is { Length: > 0 } protection)
        Console.WriteLine($"THIS PROGRAM\n  {string.Join("\n  ", protection)}\n");

    if (VaultStorage.IsSetUp(root))
    {
        var keyfile = VaultStorage.ReadKeyfile(root);
        var header = VaultFile.ReadHeader(VaultStorage.ReadVault(root));

        Console.WriteLine("STICK");
        Console.WriteLine($"  stick      {keyfile.ShortId}");
        Console.WriteLine($"  vault      {header.VaultId}");
        Console.WriteLine($"  epoch      {header.Epoch}   (goes up when you re-key after a theft)");
        Console.WriteLine($"  revision   {header.Revision}   (goes up on every save)");
        Console.WriteLine($"  ways in    {string.Join(", ", header.Slots.Select(s => s.Name))}");
    }
    else
    {
        Console.WriteLine($"STICK\n  {root} has no Threeward on it.");
    }

    var folder = MachineStore.DefaultFolder;
    Console.WriteLine("\nTHIS PC");

    if (!MachineStore.IsEnrolled(folder))
    {
        Console.WriteLine("  not set up. Run:  threeward enrol <drive>");
        return 0;
    }

    var machine = MachineStore.Read(folder);
    Console.WriteLine($"  set up for      vault {machine.VaultId}, stick {machine.StickShortId}");
    Console.WriteLine($"  machine secret  {Describe(machine.Protection)}");
    Console.WriteLine($"  PIN             {(machine.PinDisabled ? "switched off - use your 12 words" : "on")}");
    Console.WriteLine($"  wrong tries     {machine.FailedAttempts} of {Enrolment.MaxAttempts}");
    Console.WriteLine($"  last seen       epoch {machine.HighestEpochSeen}, revision {machine.HighestRevisionSeen}");
    Console.WriteLine($"  spare vault     {(MachineStore.HasMirrorVault(folder) ? "yes" : "MISSING")}");
    if (Unlocker.Weakness(machine.Protection) is { } weakness) Console.WriteLine($"  heads up        {weakness}");
    return 0;
}

static int List(string root)
{
    var (vault, masterKey) = Open(root);
    var entries = VaultFile.ReadEntries(vault, masterKey).Where(e => !e.Deleted).ToList();

    if (entries.Count == 0)
    {
        Console.WriteLine("\nNothing saved yet.");
        return 0;
    }

    Console.WriteLine();
    foreach (var e in entries.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase))
    {
        // Quoted, and shown whenever the value is not null rather than not blank. This is
        // the tool the app gets checked against, so it has to show exactly what is stored -
        // a password of nothing but spaces used to be invisible here too.
        Console.WriteLine($"  \"{e.Name}\"");
        Show("username", e.Username);
        Show("email", e.Email);
        Show("password", e.Password);
        Show("notes", e.Notes);
    }

    var deleted = VaultFile.ReadEntries(vault, masterKey).Count(e => e.Deleted);
    Console.WriteLine($"\n{entries.Count} shown, {deleted} deleted");
    return 0;

    static void Show(string label, string? value)
    {
        if (value is not null) Console.WriteLine($"      {label,-8}  \"{value}\"");
    }
}

static int Add(string root)
{
    var (_, masterKey) = Open(root);

    Console.WriteLine();
    var entry = new Entry
    {
        Name = Required("Website or app"),
        Username = Optional("Username"),
        Email = Optional("Email"),
        Password = Optional("Password"),
        Notes = Optional("Notes"),
    };

    // The stick is read again only now, after the questions - saving the copy read before them wrote
    // over anything the app had saved in the meantime. OpenVault checks and saves the safe way.
    var vault = new OpenVault(MachineStore.DefaultFolder, root, masterKey);
    var warning = vault.Add(entry);
    if (warning is not null) Console.WriteLine($"\n{warning}");   // saved all the same - the stick has it

    Console.WriteLine($"\nSaved. {vault.Living.Count()} credential(s), "
                      + (warning is null ? "on the stick and in the spare copy here." : "on the stick."));
    return 0;
}

/// <summary>
/// The encrypted vault, copied where you say. That file plus your 12 words gets everything back
/// with no stick and no PC - and making one needs no PIN, so a scheduled job can keep one fresh.
/// </summary>
static int Backup(string root, string? where)
{
    var vault = VaultStorage.ReadVault(root);
    var name = Recovery.SuggestBackupName(vault, DateTime.Now);
    // A name ending .pv is the file itself; anything else is a folder, made if missing. A folder that
    // did not exist yet became the backup, with no .pv - hidden by the recovery picker, and written
    // over by every run after.
    var path = where is null ? name
        : where.EndsWith(".pv", StringComparison.OrdinalIgnoreCase) ? where
        : Path.Combine(Directory.CreateDirectory(where).FullName, name);
    Recovery.ExportBackup(vault, path);
    Console.WriteLine($"Backup saved: {Path.GetFullPath(path)}");
    Console.WriteLine("That file plus your 12 words gets everything back, with no stick and no PC.");
    return 0;
}

/// <summary>
/// A CSV exported from a browser or another password manager: one look first - how many, and
/// which - then everything goes in with one save, or none of it does. The file is read before the
/// PIN is asked for, so a wrong file costs no try.
/// </summary>
static int Import(string root, string file)
{
    var found = CsvImport.Read(File.ReadAllText(file));
    var (_, masterKey) = Open(root);
    var vault = new OpenVault(MachineStore.DefaultFolder, root, masterKey);
    try
    {
        var fresh = CsvImport.NotAlreadyIn(found.Entries, vault.Living);
        int already = found.Entries.Count - fresh.Count;
        Console.WriteLine($"\nFound {found.Entries.Count} in {Path.GetFileName(file)}"
                          + (already > 0 ? $" - {already} already in your vault, left out." : "."));
        if (found.LeftOut > 0)
            Console.WriteLine($"{found.LeftOut} other item(s) stay behind - cards, identities, folders or deleted items. Threeward holds logins and notes.");
        if (fresh.Count == 0)
        {
            Console.WriteLine($"Nothing new to import. Delete {file} when you can - it holds every password in plain text.");
            return 0;
        }

        var names = fresh.Select(e => e.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var n in names.Take(12)) Console.WriteLine($"  {n}");
        if (names.Count > 12) Console.WriteLine($"  and {names.Count - 12} more");

        Console.Write($"\nImport {fresh.Count}? Type y: ");
        if (ReadLineOrStop().Trim().ToLowerInvariant() != "y")
        {
            Console.WriteLine("Nothing imported.");
            return 1;
        }

        var warning = vault.Add([.. fresh]);
        if (warning is not null) Console.WriteLine($"\n{warning}");   // saved all the same - the stick has it
        Console.WriteLine($"\nImported {fresh.Count}. {vault.Living.Count()} credential(s) now.");

        // Only once the import is safely saved, so a failed save never costs the file too. The import
        // is done whatever happens from here: a file that will not go is said plainly, not an error.
        Console.Write($"{file} holds every password in plain text. Delete it now? Type y: ");
        if (Console.ReadLine()?.Trim().ToLowerInvariant() != "y")
        {
            Console.WriteLine("Left where it is - delete it when you can.");
            return 0;
        }
        try
        {
            File.Delete(file);
            Console.WriteLine("Deleted.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Could not delete it ({ex.Message}) - delete it yourself: it holds every password in plain text.");
        }
        return 0;
    }
    finally
    {
        vault.Close();
    }
}

static int Forget()
{
    var folder = MachineStore.DefaultFolder;
    if (!MachineStore.IsEnrolled(folder))
    {
        Console.WriteLine("This PC is not set up.");
        return 0;
    }

    Console.Write("This undoes the PIN setup on this PC. The vault on your stick is untouched. Type YES: ");
    if (Console.ReadLine()?.Trim() != "YES")
    {
        Console.WriteLine("Left alone.");
        return 1;
    }

    MachineStore.Forget(folder);
    DeviceSecret.Forget(folder);
    Console.WriteLine("Done. Set this PC up again whenever you like, with your 12 words.");

    // Deliberately kept: it is a backup, and "undo my PIN" must never throw away a backup.
    if (MachineStore.HasMirrorVault(folder))
        Console.WriteLine($"\nThe spare copy of your vault is still here, and still needs your 12 words:\n  {MachineStore.MirrorVaultPathIn(folder)}");

    return 0;
}

// ---- opening the vault ----

static (byte[] Vault, byte[] MasterKey) Open(string root)
{
    var folder = MachineStore.DefaultFolder;

    if (MachineStore.IsEnrolled(folder) && !MachineStore.Read(folder).PinDisabled)
    {
        var wait = Enrolment.DelayBeforeNextTry(MachineStore.Read(folder).FailedAttempts);
        if (wait > TimeSpan.Zero)
        {
            Console.WriteLine($"Waiting {wait.TotalSeconds:0} seconds after earlier wrong tries...");
            Thread.Sleep(wait);
        }

        var pin = AskPin("PIN");
        var masterKey = Unlocker.WithPin(folder, root, pin);
        return (VaultStorage.ReadVault(root), masterKey);
    }

    Console.WriteLine("This PC has no working PIN, so we need your 12 words.");
    Console.Write("Your 12 words: ");
    var phrase = Console.ReadLine() ?? "";
    return (VaultStorage.ReadVault(root), Enrolment.UnlockWithPhrase(folder, root, phrase));
}

// ---- little helpers ----

static string Describe(DeviceProtection protection) => protection switch
{
    DeviceProtection.Tpm => "sealed in this PC's TPM chip - it cannot leave this machine",
    DeviceProtection.UserFile => "kept in a file only you can read (no TPM found) - weaker",
    _ => "tied to your Windows account (no TPM found) - weaker",
};

static void PrintPhrase(string phrase)
{
    var words = phrase.Split(' ');
    for (int i = 0; i < words.Length; i += 4)
        Console.WriteLine("   " + string.Join("  ", words.Skip(i).Take(4).Select((w, j) => $"{i + j + 1,2}. {w,-9}")));
}

static string NewPin()
{
    while (true)
    {
        int shortest = Current.Settings.MinPinLength;
        var first = AskPin($"Choose a PIN, {shortest} to 12 digits");
        if (first.Length < shortest)
        {
            Console.WriteLine($"  Your settings ask for at least {shortest} digits (pin.min_length).");
            continue;
        }
        var again = AskPin("Type it again");
        if (first == again) return first;
        Console.WriteLine("  Those did not match. Try again.");
    }
}

static string AskPin(string label)
{
    while (true)
    {
        Console.Write($"{label}: ");
        var pin = ReadHidden();
        if (Enrolment.IsPin(pin)) return pin;
        Console.WriteLine("  A PIN is 4 to 12 digits, 0 to 9.");
    }
}

// Hide the PIN as it is typed, unless input is being piped in (a script or a test).
static string ReadHidden()
{
    if (Console.IsInputRedirected) return ReadLineOrStop();

    var typed = "";
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return typed; }
        if (key.Key == ConsoleKey.Backspace)
        {
            if (typed.Length > 0) { typed = typed[..^1]; Console.Write("\b \b"); }
        }
        else if (!char.IsControl(key.KeyChar))
        {
            typed += key.KeyChar;
            Console.Write('*');
        }
    }
}

static string Drive(string[] args)
    => args.Length > 1 ? args[1] : throw new ArgumentException(OperatingSystem.IsWindows()
        ? "Which drive? For example:  E:\\"
        : "Which stick? For example:  /media/you/STICK");

static string Required(string label)
{
    while (true)
    {
        Console.Write($"  {label}: ");
        var value = ReadLineOrStop();
        if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
    }
}

// Piped input can run out. Asking again then looped for ever, printing the question until the disk filled.
static string ReadLineOrStop()
    => Console.ReadLine() ?? throw new InvalidOperationException("The input ended before everything was answered.");

static string? Optional(string label)
{
    Console.Write($"  {label} (leave blank to skip): ");
    var value = Console.ReadLine() ?? "";
    return value.Length == 0 ? null : value;   // exactly as typed: spaces in a password are part of it
}

/// <summary>The settings for this run - read once at the start, used by the commands above.</summary>
static class Current
{
    public static Settings Settings { get; set; } = Settings.Load("");

    /// <summary>"1.1.0" - for bug reports: the Linux programs show it nowhere else.</summary>
    public static string Version => (System.Reflection.Assembly.GetEntryAssembly()?.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)?.InformationalVersion.Split('+')[0] ?? "?";
}
