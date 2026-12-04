using System.Diagnostics;
using PassVault.Core.Config;
using PassVault.Core.Machine;

namespace PassVault.Tests;

/// <summary>
/// The [linux] protections. They cannot be undone once on, so they are tried in a PassVault of its
/// own - the terminal app, run as a program - and it is asked how it stands.
/// </summary>
public class LinuxProtectionTests
{
    /// <summary>"passvault status" in a fresh home folder, with no chip and no desktop to reach. Null off Linux.</summary>
    private static string? Status(params string[] settings)
    {
        if (!OperatingSystem.IsLinux()) return null;
        var home = Directory.CreateTempSubdirectory("pv-home-").FullName;
        var config = AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar)[^3];   // Debug or Release
        var cli = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "PassVault.Cli", "bin", config, "net10.0", "passvault.dll"));
        try
        {
            var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { cli, "status", home }.Concat(settings.SelectMany(s => new[] { "--set", s }))) start.ArgumentList.Add(a);
            start.Environment["HOME"] = home;
            foreach (var v in new[] { "XDG_DATA_HOME", "XDG_CONFIG_HOME", "TPM2TOOLS_TCTI", "DOTNET_EnableDiagnostics", "PASSVAULT_CONFIG", "DISPLAY", "WAYLAND_DISPLAY" })
                start.Environment.Remove(v);
            using var p = Process.Start(start)!;
            var said = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            return said;
        }
        finally
        {
            Directory.Delete(home, recursive: true);
        }
    }

    /// <summary>Memory needs the restart too: without it, .NET's debugging socket lets any program of yours load code in.</summary>
    [Fact]
    public void A_running_PassVault_hides_its_memory_and_cannot_reach_the_network()
    {
        if (Status() is not { } said) return;
        Assert.Contains("memory    hidden from your other programs", said);
        Assert.Contains("network   blocked", said);
        Assert.DoesNotContain("protection:", said);
    }

    [Fact]
    public void Each_protection_can_be_switched_off()
    {
        if (Status("linux.hide_memory=false", "linux.block_network=false") is not { } said) return;
        Assert.Contains("memory    readable", said);
        Assert.Contains("network   open", said);
    }

    [Theory]
    [InlineData("swtpm:host=127.0.0.1,port=2321", null, false, true)]   // a TPM simulator over TCP
    [InlineData("mssim:port=2321", null, true, true)]
    [InlineData("device:/dev/tpmrm0", null, false, false)]
    [InlineData("tabrmd:bus_type=session", null, false, false)]          // D-Bus: a local socket
    [InlineData(null, "localhost:10.0", false, true)]                     // X forwarded over SSH
    [InlineData(null, "localhost:10.0", true, false)]                     // ...but the window is on Wayland
    [InlineData(null, ":0", false, false)]
    [InlineData(null, "unix:0", false, false)]
    public void The_network_is_left_open_only_when_the_chip_or_the_screen_is_reached_over_it(string? tcti, string? display, bool wayland, bool needed)
        => Assert.Equal(needed, LinuxProtection.NetworkNeeded(tcti, display, wayland) is not null);

    [Fact]
    public void Both_are_on_unless_switched_off()
    {
        var s = Settings.Load(Path.Combine(Path.GetTempPath(), "no-such-config.toml"));
        Assert.True(s.HideMemory);
        Assert.True(s.BlockNetwork);
    }
}
