using System.Diagnostics;
using Avalonia;
using Avalonia.Dialogs;
using PassVault.Core.Config;
using PassVault.Core.Machine;
using PassVault.Core.Usb;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]

namespace PassVault.Linux;

internal static class Program
{
    /// <summary>The settings for this run: config.toml, then any --set key=value given on the command line.</summary>
    public static Settings Settings { get; private set; } = Settings.Load("");

    /// <summary>What Linux would not do of the [linux] protections - shown on the first screen.</summary>
    public static List<string> ProtectionProblems { get; private set; } = [];

    [STAThread]
    public static void Main(string[] args)
    {
        LinuxProtection.StartHidden();   // before anything else: see there

        var overrides = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--set" && i + 1 < args.Length) overrides.Add(args[++i]);
            else if (args[i].StartsWith("--set=")) overrides.Add(args[i][6..]);
        }

        Settings = Settings.Load(overrides: overrides);
        foreach (var problem in Settings.Problems) Console.Error.WriteLine($"settings: {problem}");
        ProtectionProblems = LinuxProtection.Apply(Settings);
        UsbDetect.ExtraPlaces.AddRange(Settings.ExtraStickPlaces);
        if (!OperatingSystem.IsWindows()) LinuxChip.Allowed = Settings.UseChip;

        // Only where there is an X display to go to: a desktop without one (no XWayland) failed to open at all.
        var reader = Settings.Backend == "auto" && Environment.GetEnvironmentVariable("DISPLAY") is { Length: > 0 } && ScreenReaderOn();
        X11 = Settings.Backend == "x11" || reader;
        if (reader) ProtectionProblems.Add("A screen reader is on, so Threeward uses X11 - where other programs can see "
                                           + "its window and your keys. Set look.backend = \"wayland\" to keep them hidden.");
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Asked for X11: by the settings, or because a screen reader is on.</summary>
    public static bool X11 { get; private set; }

    /// <summary>
    /// Wayland where there is one - it keeps other programs from seeing this window or its keys. X11
    /// where there is not, or when asked for: Avalonia speaks to screen readers (AT-SPI) only from
    /// X11, and on Wayland PassVault was silent to them.
    /// </summary>
    /// Avalonia's own file chooser, not the desktop's: the desktop portal must look into /proc/PID/root
    /// to see who is asking, the hidden start (no dumping) shuts it out, and Back up crashed the app.
    /// This way no other program learns which file was picked either.
    public static AppBuilder BuildAvaloniaApp()
    {
        var app = AppBuilder.Configure<App>().UsePlatformDetect().UseManagedSystemDialogs().LogToTrace();
        return X11 ? app : app.UseWaylandWithFallback();   // the fallback goes after the platform detection
    }

    /// <summary>What the desktop tells every app (org.a11y.Status) - GNOME's Orca and KDE's alike.</summary>
    private static bool ScreenReaderOn()
    {
        try
        {
            using var busctl = Process.Start(new ProcessStartInfo("busctl", "--user get-property org.a11y.Bus /org/a11y/bus org.a11y.Status ScreenReaderEnabled")
                { RedirectStandardOutput = true, RedirectStandardError = true })!;
            var said = busctl.StandardOutput.ReadToEnd();
            busctl.WaitForExit(2000);
            return said.Trim() == "b true";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;   // no systemd: nothing to ask
        }
    }
}
