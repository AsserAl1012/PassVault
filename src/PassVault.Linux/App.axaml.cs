using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace PassVault.Linux;

public partial class App : Application
{
    private bool _failing;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        RequestedThemeVariant = Program.Settings.Theme switch
        {
            "dark" => ThemeVariant.Dark,
            "light" => ThemeVariant.Light,
            _ => ThemeVariant.Default,   // follows the desktop
        };

        Dispatcher.UIThread.UnhandledException += OnUnhandled;
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();   // it wipes the clipboard as it closes - see MainWindow
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// The last net under everything, as in the Windows app. A password manager that vanishes silently
    /// is worse than one that admits it broke: the user is left wondering whether their vault went with
    /// it. Everything on disk is written through WriteFileSafely, so it did not. What a button's handler
    /// throws lands here, from an async void one too: .NET hands that back to the dispatcher. Without
    /// this the process ended without a word - the window just vanished when the desktop's file picker
    /// refused Threeward.
    ///
    /// Then it ends the process rather than closing the window, which would first save what is being
    /// edited: nothing should be saved from a state nobody understands.
    /// </summary>
    private void OnUnhandled(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (_failing) return;   // a second one while the first is being told
        _failing = true;
        var wiping = GuiClipboard.Wipe();   // now, while the window is still in front: see GuiClipboard.Wipe

        // Avalonia calls a button's Click handler through reflection, which wraps what it throws: the
        // message said only "Exception has been thrown by the target of an invocation".
        var error = e.Exception is TargetInvocationException { InnerException: { } inner } ? inner : e.Exception;

        var ok = new Button { Content = "OK", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right };
        var message = new Window
        {
            Title = "Threeward", Width = 460, SizeToContent = SizeToContent.Height, CanResize = false,
            FontSize = Program.Settings.FontSize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(24, 16, 16, 16),
                Children =
                {
                    new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Text = "Threeward has hit a problem and has to close.\n\n" + error.Message
                               + "\n\nYour vault is safe. Nothing is ever written over in place, so the file on your "
                               + "stick is either the last good save or the one before it.",
                    },
                    ok,
                },
            },
        };
        ok.Click += (_, _) => message.Close();
        message.Closed += async (_, _) =>
        {
            await Task.WhenAny(wiping, Task.Delay(3000));   // a clipboard that does not answer never holds the exit
            Environment.Exit(1);
        };

        if ((ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is { IsVisible: true } main)
            _ = message.ShowDialog(main);
        else
            message.Show();
    }
}
