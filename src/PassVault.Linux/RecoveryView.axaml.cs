using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using PassVault.Core.Crypto;
using PassVault.Core.Machine;
using PassVault.Core.Model;
using PassVault.Core.Usb;
using PassVault.Core.Vault;

namespace PassVault.Linux;

/// <summary>
/// Replacing a stick that was stolen, lost or broken. All three end the same way - a new stick
/// with new keys, the old one a dead key - so this is one walk-through, as in the Windows app.
/// </summary>
public partial class RecoveryView : UserControl
{
    private readonly string _folder = MachineStore.DefaultFolder;
    private readonly DispatcherTimer _watchDrives = new() { Interval = TimeSpan.FromSeconds(2) };

    private byte[]? _vault;
    private string _oldPhrase = "";
    private string? _target;
    private bool _busy;

    /// <summary>Back to the unlock screen: cancelled, or finished with the new stick.</summary>
    public event Action? Done;

    public RecoveryView()
    {
        InitializeComponent();
        _watchDrives.Tick += (_, _) => RefreshDrives();
        AttachedToVisualTree += (_, _) => LookForVault();
        DetachedFromVisualTree += (_, _) => _watchDrives.Stop();
    }

    // ---- 1. where the credentials come from ----

    private void LookForVault()
    {
        try
        {
            var stick = UsbDetect.Find().FirstOrDefault(s => s.IsSetUp);
            var found = Recovery.FindVault(_folder, stick?.Root);
            (_vault, SourceText.Text, SourceDetail.Text) = (found.Vault, found.Where, Describe(found.Vault));
            SourceNext.IsEnabled = true;
        }
        catch (Exception ex) when (ex is UnlockException or IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            _vault = null;
            SourceText.Text = "Nothing found";
            SourceDetail.Text = ex is UnlockException ? ex.Message : "The vault files this PC can see are damaged. Use a backup file instead.";
            SourceNext.IsEnabled = false;
        }
        Show(SourcePanel);
    }

    private static string Describe(byte[] vault)
    {
        var header = VaultFile.ReadHeader(vault);
        return $"epoch {header.Epoch}, save {header.Revision}";
    }

    private async void OnPickBackupFile(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage) { Say("This desktop offers no way to choose a file."); return; }
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Pick your Threeward backup file",
            FileTypeFilter = [new FilePickerFileType("Threeward backup") { Patterns = ["*.pv"] }, FilePickerFileTypes.All],
        });
        if (files.Count == 0) return;

        try
        {
            await using var stream = await files[0].OpenReadAsync();
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            var bytes = copy.ToArray();
            var header = VaultFile.ReadHeader(bytes);   // really one of ours?

            (_vault, SourceText.Text, SourceDetail.Text) = (bytes, files[0].Name, Describe(bytes));
            SourceNext.IsEnabled = true;
            Say("");

            // "The newest copy" only ever compared the stick with the spare copy. A file picked by hand
            // skipped it, and recovering from an old backup quietly wiped everything saved since.
            if (Newest() is { } n && (header.Epoch < n.Epoch || (header.Epoch == n.Epoch && header.Revision < n.Revision)))
                Say($"Careful: this backup is older (epoch {header.Epoch}, save {header.Revision}) than the vault this PC can "
                    + $"already see (epoch {n.Epoch}, save {n.Revision}). Going on with it loses everything saved since it was made.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            Say("That file is not a Threeward backup, or it is damaged.");
        }
    }

    /// <summary>How new the newest vault this PC can see is - to warn when a backup file is older.</summary>
    private (int Epoch, long Revision)? Newest()
    {
        try
        {
            var header = VaultFile.ReadHeader(Recovery.FindVault(_folder, UsbDetect.Find().FirstOrDefault(s => s.IsSetUp)?.Root).Vault);
            return (header.Epoch, header.Revision);
        }
        catch (Exception ex) when (ex is UnlockException or IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    private void OnSourceNext(object? sender, RoutedEventArgs e) => Show(PhrasePanel, PhraseBox);

    // ---- 2. the 12 words you have now ----

    private void OnPhraseNext(object? sender, RoutedEventArgs e)
    {
        var phrase = PhraseBox.Text ?? "";
        if (!Mnemonic.TryParse(phrase, out _, out var problem)) { Say(problem); return; }
        _oldPhrase = phrase;
        PhraseBox.Text = "";
        Show(StickPanel);
        RefreshDrives();
        _watchDrives.Start();
    }

    // ---- 3. the new stick ----

    private void RefreshDrives()
    {
        var chosen = (DriveList.SelectedItem as UsbStick)?.Root;
        var drives = UsbDetect.Find();
        DriveList.ItemsSource = drives;
        NoDrives.IsVisible = drives.Count == 0;
        if (chosen is not null) DriveList.SelectedItem = drives.FirstOrDefault(d => d.Root == chosen);
    }

    private void OnDriveChosen(object? sender, SelectionChangedEventArgs e)
    {
        _target = (DriveList.SelectedItem as UsbStick)?.Root;
        StickNext.IsEnabled = _target is not null;
    }

    private void OnStickNext(object? sender, RoutedEventArgs e)
    {
        _watchDrives.Stop();
        PinRule.Text = $"The new keys mean this PC is set up again. {Program.Settings.MinPinLength} to 12 digits - 6 or more is much harder to guess.";
        Show(PinPanel, NewPinBox);
    }

    // ---- 4. the PIN, then do it ----

    private void OnPinKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) OnGo(sender, e);
    }

    private async void OnGo(object? sender, RoutedEventArgs e)
    {
        var pin = NewPinBox.Text ?? "";
        int shortest = Program.Settings.MinPinLength;
        if (_busy) return;
        if (!Enrolment.IsPin(pin) || pin.Length < shortest) { Say($"A PIN here is {shortest} to 12 digits, 0 to 9."); return; }
        if (pin != NewPinAgainBox.Text) { Say("Those two PINs are not the same."); return; }
        if (_vault is not { } vault || _target is not { } target) { Say("Something went wrong - cancel and start again."); return; }

        _busy = true;
        NewPinBox.Text = NewPinAgainBox.Text = "";
        Show(BusyPanel);
        var oldPhrase = _oldPhrase;

        // Step one: the new stick. After this the old words are dead and the new ones are the only
        // way in, so they have to reach the screen whatever happens next.
        string newPhrase;
        List<Entry> toChange;
        try
        {
            (_, newPhrase, toChange) = await Task.Run(() => Recovery.ReplaceStick(vault, oldPhrase, target));
        }
        catch (Exception ex)
        {
            // Every failure, as on Windows: until the words have opened the vault nothing is written, and a
            // vault damaged past its header (a broken recovery slot) threw FormatException - the app vanished
            // on the screen for when things broke. (A write failing between the new vault and the new keyfile
            // is a known gap, on Windows too: the words for that new vault are never shown.)
            _busy = false;
            Show(PinPanel, NewPinBox);
            Say(ex.Message);
            return;
        }
        _oldPhrase = "";

        // Step two: set this PC up with a PIN. If this fails the new stick is still fine - it just needs
        // the new words typed in once - so whatever went wrong, the words are shown. Going back to the
        // PIN screen instead was what lost the only words for a stick already rewritten (Windows).
        string? notice;
        try
        {
            var (key, protection) = await Task.Run(() => Unlocker.SetUpThisPc(_folder, target, newPhrase, pin));
            CryptographicOperations.ZeroMemory(key);
            notice = Unlocker.Weakness(protection);
        }
        catch (Exception ex)
        {
            notice = $"Your new stick is ready and the words below are the only way into it - write them down now. "
                     + $"Setting a PIN on this PC did not work ({ex.Message}), so open the vault with the 12 words and choose a PIN then.";
        }

        _busy = false;
        _notice = notice;
        ShowDone(newPhrase, toChange);
        if (notice is not null) Say(notice);
    }

    /// <summary>What the Done screen had to say - a weak chip, or why no PIN was set. Kept for HoldClose.</summary>
    private string? _notice;

    // ---- 5. done ----

    private void ShowDone(string newPhrase, List<Entry> toChange)
    {
        StepTitle.Text = "Done - your new stick is ready";
        StepSub.Text = "The old stick is a dead key from this moment.";
        WordsGrid.Children.Clear();
        var words = newPhrase.Split(' ');
        for (int i = 0; i < words.Length; i++)
            WordsGrid.Children.Add(new TextBlock { Text = $"{i + 1,2}. {words[i]}", FontFamily = "monospace", FontSize = 16, Margin = new(0, 4, 24, 4) });
        ChangeList.ItemsSource = toChange;
        NewWordsWritten.IsChecked = false;
        FinishButton.IsEnabled = false;
        Show(DonePanel);
    }

    private void OnWrittenChanged(object? sender, RoutedEventArgs e) => FinishButton.IsEnabled = NewWordsWritten.IsChecked == true;

    private void OnFinish(object? sender, RoutedEventArgs e)
    {
        WordsGrid.Children.Clear();   // stop showing them
        Done?.Invoke();
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _oldPhrase = "";
        PhraseBox.Text = "";
        Done?.Invoke();
    }

    /// <summary>
    /// Why the window may not close yet, or null. While the new stick is made, closing killed the work
    /// and could leave the stick re-keyed to words nobody saw - so it waits, a few seconds. On the new
    /// words the first close is stopped once, as an edit that cannot be saved is: they are the only way in.
    /// </summary>
    internal string? HoldClose()
    {
        if (_busy) return "The new stick is being made - wait a few seconds, then close.";
        if (!DonePanel.IsVisible || _closeWarned) return null;
        _closeWarned = true;
        return "Write your new 12 words down first - they are the only way into the new stick. Close again to leave anyway."
               + (_notice is null ? "" : $" {_notice}");   // replacing it lost a warning shown nowhere else
    }

    private bool _closeWarned;

    // ---- plumbing ----

    private void Show(Panel panel, Control? focus = null)
    {
        foreach (var p in new Panel[] { SourcePanel, PhrasePanel, StickPanel, PinPanel, BusyPanel, DonePanel })
            p.IsVisible = p == panel;
        Say("");
        if (focus is not null) Dispatcher.UIThread.Post(() => focus.Focus(), DispatcherPriority.Input);
    }

    internal void Say(string text)
    {
        Message.Text = text;
        Message.IsVisible = text.Length > 0;
    }
}
