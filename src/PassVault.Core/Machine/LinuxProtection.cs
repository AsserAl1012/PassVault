using System.Runtime.InteropServices;
using PassVault.Core.Config;

namespace PassVault.Core.Machine;

/// <summary>
/// What Linux itself adds - settings [linux]:
///
///  - hide_memory: your other programs cannot read PassVault's memory or attach to it, and it never
///    leaves a crash dump - which would hold your passwords, in a folder you can read. Not covered:
///    the TPM and clipboard tools PassVault starts. While one runs, your other programs can read what
///    passes through it - the PIN on its way to the chip - and while this PC is being set up the PIN
///    sits for a moment in a file only you can read. Speaking to the chip directly, with no tool in
///    between, would close that; it is not done yet.
///  - block_network: PassVault cannot open network connections itself - it never needs to. Programs
///    it talks to over local sockets (D-Bus, systemd, your desktop, the name lookup service) still can,
///    so this stops mistakes and careless code, not code that sets out to steal.
///
/// Neither stops a program running as root, or one that already controls your desktop session.
/// </summary>
public static class LinuxProtection
{
    /// <summary>
    /// The very first thing PassVault does on Linux. .NET opens a socket through which any program of
    /// yours can load code into PassVault (a "profiler"), and only the environment turns it off - no
    /// setting built into the program does (tested). So PassVault starts itself again at once, in
    /// place, with it set; then hides its memory before anything else happens. hide_memory = false
    /// gives the memory back after the settings are read - the socket stays shut either way.
    /// </summary>
    public static void StartHidden()
    {
        if (!OperatingSystem.IsLinux()) return;
        if (Environment.GetEnvironmentVariable("DOTNET_EnableDiagnostics") != "0" && Environment.ProcessPath is { } self)
        {
            // Started as "dotnet passvault.dll", the dll is the first argument; started directly, it is the program itself.
            var given = Environment.GetCommandLineArgs();
            string?[] argv = Path.GetFileNameWithoutExtension(self) == "dotnet" ? [self, .. given, null] : [self, .. given[1..], null];
            var env = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
                .Select(e => $"{e.Key}={e.Value}").Where(e => !e.StartsWith("DOTNET_EnableDiagnostics="));
            execve(self, argv, [.. env, "DOTNET_EnableDiagnostics=0", null]);   // returns only if it failed
        }
        prctl(PR_SET_DUMPABLE, 0, 0, 0, 0);
    }

    /// <summary>Switch on what the settings ask for. What could not be done, said plainly - nothing here stops PassVault starting.</summary>
    public static List<string> Apply(Settings settings)
    {
        var problems = new List<string>();
        if (!OperatingSystem.IsLinux()) return problems;

        // What the first start left in the temp folder: nobody answers them now, but tools would list them.
        try
        {
            foreach (var pattern in new[] { "dotnet-diagnostic-{0}-*-socket", "clr-debug-pipe-{0}-*-in", "clr-debug-pipe-{0}-*-out" })
                foreach (var stale in Directory.GetFiles(Path.GetTempPath(), string.Format(pattern, Environment.ProcessId)))
                    File.Delete(stale);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        if (!settings.HideMemory) prctl(PR_SET_DUMPABLE, 1, 0, 0, 0);
        else
        {
            if (Environment.GetEnvironmentVariable("DOTNET_EnableDiagnostics") != "0")
                problems.Add("Other programs of yours could still load code into PassVault: it could not restart itself without .NET's debugging socket.");
            if (prctl(PR_GET_DUMPABLE, 0, 0, 0, 0) != 0)
                problems.Add("Linux refused to hide PassVault's memory from your other programs.");
            if (Tracer() is { } tracer)
                problems.Add($"Another program (process {tracer}) is attached to PassVault and can read everything in it. Close it, then start PassVault again.");
            foreach (var hook in new[] { "LD_PRELOAD", "DOTNET_STARTUP_HOOKS", "CORECLR_ENABLE_PROFILING" })
                if (Environment.GetEnvironmentVariable(hook) is { Length: > 0 })
                    problems.Add($"{hook} is set, so other code was loaded into PassVault when it started. Unset it unless you put it there.");
        }

        if (settings.BlockNetwork)
        {
            var why = NetworkNeeded(Environment.GetEnvironmentVariable("TPM2TOOLS_TCTI"),
                                    Environment.GetEnvironmentVariable("DISPLAY"), DesktopClipboard.Wayland);
            if (why is not null) problems.Add($"The network is left open: {why}");
            else if (!BlockSockets()) problems.Add("Linux refused to block PassVault's network access (no seccomp filters here).");
        }
        return problems;
    }

    /// <summary>How it stands right now - asked of Linux, not taken from the settings.</summary>
    public static string[] Describe()
    {
        if (!OperatingSystem.IsLinux()) return [];
        int fd = socket(AF_INET, SOCK_STREAM, 0);
        if (fd >= 0) close(fd);
        bool hidden = prctl(PR_GET_DUMPABLE, 0, 0, 0, 0) == 0 && Tracer() is null
                      && Environment.GetEnvironmentVariable("DOTNET_EnableDiagnostics") == "0";
        var scope = File.Exists(YamaScope) ? File.ReadAllText(YamaScope).Trim() : "missing";
        return
        [
            hidden
                ? "memory    hidden from your other programs; no crash dumps (not the TPM and clipboard tools it starts)"
                : "memory    readable by your other programs (linux.hide_memory is off, or Linux refused)",
            fd < 0
                ? "network   blocked - PassVault cannot open network connections itself"
                : "network   open (linux.block_network is off, or something here needs it)",
            scope == "0" || scope == "missing"
                ? $"attaching  your other programs may attach to any program of yours, PassVault's helpers too (kernel.yama.ptrace_scope is {scope})"
                : $"attaching  only allowed for a program's own parent (kernel.yama.ptrace_scope is {scope})",
        ];
    }

    private const string YamaScope = "/proc/sys/kernel/yama/ptrace_scope";

    /// <summary>The process attached to this one (a debugger, strace) - hiding the memory does not throw out one already in.</summary>
    private static string? Tracer()
        => File.ReadLines("/proc/self/status").FirstOrDefault(l => l.StartsWith("TracerPid:"))?[10..].Trim() is { } pid && pid != "0" ? pid : null;

    /// <summary>
    /// When the chip or the screen is reached over the network, blocking it would break PassVault:
    /// a TPM simulator over TCP (TPM2TOOLS_TCTI=swtpm:... or mssim:...), or an X display forwarded
    /// over SSH (DISPLAY=localhost:10.0) for the clipboard and the window.
    /// </summary>
    public static string? NetworkNeeded(string? tcti, string? display, bool wayland)
    {
        if (tcti is not null && (tcti.StartsWith("swtpm") || tcti.StartsWith("mssim")))
            return "TPM2TOOLS_TCTI reaches the chip over the network.";
        if (!wayland && display is not null && display.LastIndexOf(':') is var colon and > 0 && display[..colon] != "unix")
            return $"your X display is reached over the network (DISPLAY={display}).";
        return null;
    }

    /// <summary>
    /// A seccomp filter for every thread, now and later: socket() is refused for anything but local
    /// (AF_UNIX: the desktop, D-Bus, the TPM's resource manager) and kernel (AF_NETLINK) sockets, and
    /// io_uring, which can open sockets past the filter, is not there. Children - the TPM tools, the
    /// clipboard tools - inherit it.
    /// </summary>
    private static bool BlockSockets()
    {
        var (seccomp, socketCall) = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => (317, 41u),
            Architecture.Arm64 => (277, 198u),
            _ => (0, 0u),
        };
        if (seccomp == 0) return false;
        uint arch = RuntimeInformation.ProcessArchitecture == Architecture.X64 ? 0xC000003Eu : 0xC00000B7u;

        Filter[] filter =
        [
            Load(4),                               // 0  the processor the call is for
            Jump(arch, 0, 7),                      // 1  not ours (another ABI): refuse below
            Load(0),                               // 2  the call's number
            JumpAbove(0x3FFFFFFF, 6),              // 3  x32 calls on x86-64: refuse
            Jump(socketCall, 1, 0),                // 4  socket(): look at its kind
            Jump(425, 4, 5),                       // 5  io_uring_setup: "not there" / anything else: allow
            Load(16),                              // 6  socket()'s first argument, the kind
            Jump(AF_UNIX, 3, 0),                   // 7
            Jump(AF_NETLINK, 2, 0),                // 8
            Return(0x00050000 | 13),               // 9  refused: EACCES
            Return(0x00050000 | 38),               // 10 "not there": ENOSYS
            Return(0x7FFF0000),                    // 11 allowed
        ];

        var handle = GCHandle.Alloc(filter, GCHandleType.Pinned);
        try
        {
            var program = new FilterProgram { Length = (ushort)filter.Length, Filters = handle.AddrOfPinnedObject() };
            if (prctl(PR_SET_NO_NEW_PRIVS, 1, 0, 0, 0) != 0) return false;
            return syscall(seccomp, SECCOMP_SET_MODE_FILTER, SECCOMP_FILTER_FLAG_TSYNC, ref program) == 0;
        }
        finally
        {
            handle.Free();
        }
    }

    // ---- classic BPF, as seccomp reads it. A jump lands at: this line + 1 + its distance. ----

    [StructLayout(LayoutKind.Sequential)]
    private struct Filter { public ushort Code; public byte Jt, Jf; public uint K; }

    [StructLayout(LayoutKind.Sequential)]
    private struct FilterProgram { public ushort Length; public nint Filters; }

    private static Filter Load(uint offset) => new() { Code = 0x20, K = offset };                              // ld [offset]
    private static Filter Jump(uint value, byte ifEqual, byte ifNot) => new() { Code = 0x15, Jt = ifEqual, Jf = ifNot, K = value };
    private static Filter JumpAbove(uint value, byte ifAbove) => new() { Code = 0x25, Jt = ifAbove, K = value };   // jgt
    private static Filter Return(uint action) => new() { Code = 0x06, K = action };

    private const int PR_SET_DUMPABLE = 4, PR_GET_DUMPABLE = 3, PR_SET_NO_NEW_PRIVS = 38;
    private const int SECCOMP_SET_MODE_FILTER = 1, SECCOMP_FILTER_FLAG_TSYNC = 1;
    private const int AF_INET = 2, SOCK_STREAM = 1;
    private const uint AF_UNIX = 1, AF_NETLINK = 16;

    [DllImport("libc", SetLastError = true)] private static extern int prctl(int option, nint a2, nint a3, nint a4, nint a5);
    [DllImport("libc", SetLastError = true)] private static extern int syscall(nint number, nint a1, nint a2, ref FilterProgram a3);
    [DllImport("libc", SetLastError = true)] private static extern int socket(int domain, int type, int protocol);
    [DllImport("libc")] private static extern int close(int fd);
    [DllImport("libc", SetLastError = true)] private static extern int execve(string path, string?[] argv, string?[] envp);
}
