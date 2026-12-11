using System.Diagnostics;
using VolumeTray.Core;
using VolumeTray.Services;

namespace VolumeTray;

/// <summary>
/// Application context without a main window: owns the tray icon, its context menu and the
/// services, and wires hotkeys to volume changes.
/// </summary>
internal sealed class VolumeTrayContext : ApplicationContext
{
    public const string AppName = "VolumeTray";
    private const int NotifyIconTextMaxLength = 127;

    private readonly AppSettings _settings;
    private readonly AudioService _audio;
    private readonly HotkeyService _hotkeys;
    private readonly AutostartService _autostart;
    private readonly MediaService _media;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _volumeItem;
    private readonly ToolStripMenuItem _muteItem;
    private readonly ToolStripMenuItem _autostartItem;
    private readonly Icon _icon;

    private bool _audioWarningShown;
    private bool _exiting;
    private bool _released;

    public VolumeTrayContext(AppSettings settings)
    {
        _settings = settings;
        _audio = new AudioService();
        _hotkeys = new HotkeyService();
        _autostart = new AutostartService();
        _media = new MediaService();

        _volumeItem = new ToolStripMenuItem("Lautstärke: –") { Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold) };
        _volumeItem.Click += (_, _) => RunSafely(ShowVolumeInfo);

        var upItem = new ToolStripMenuItem($"Lauter (+{settings.StepPercent} %)")
        {
            ShortcutKeyDisplayString = settings.VolumeUpHotkey.DisplayName,
        };
        upItem.Click += (_, _) => RunSafely(() => ChangeVolume(+settings.StepPercent));

        var downItem = new ToolStripMenuItem($"Leiser (−{settings.StepPercent} %)")
        {
            ShortcutKeyDisplayString = settings.VolumeDownHotkey.DisplayName,
        };
        downItem.Click += (_, _) => RunSafely(() => ChangeVolume(-settings.StepPercent));

        _muteItem = new ToolStripMenuItem("Stumm")
        {
            ShortcutKeyDisplayString = settings.MuteHotkey?.DisplayName,
        };
        _muteItem.Click += (_, _) => RunSafely(ToggleMute);

        var playPauseItem = new ToolStripMenuItem("Wiedergabe/Pause")
        {
            ShortcutKeyDisplayString = settings.PlayPauseHotkey?.DisplayName,
            ToolTipText = "Startet oder pausiert die aktuelle Medienwiedergabe (z. B. Spotify).",
        };
        playPauseItem.Click += (_, _) => RunSafely(TogglePlayPause);

        _autostartItem = new ToolStripMenuItem("Autostart aktivieren");
        _autostartItem.Click += (_, _) => RunSafely(ToggleAutostart);

        var exitItem = new ToolStripMenuItem("Beenden");
        exitItem.Click += (_, _) => RunSafely(ExitThread);

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange(
        [
            _volumeItem,
            new ToolStripSeparator(),
            upItem,
            downItem,
            _muteItem,
            new ToolStripSeparator(),
            playPauseItem,
            new ToolStripSeparator(),
            _autostartItem,
            new ToolStripSeparator(),
            exitItem,
        ]);
        _menu.Opening += (_, _) => RunSafely(RefreshMenu);

        _icon = LoadTrayIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = AppName,
            ContextMenuStrip = _menu,
            Visible = false,
        };

        _hotkeys.HotkeyPressed += (_, action) => RunSafely(() => OnHotkey(action));
        _audio.StateChanged += (_, state) => RunSafely(() => UpdateTooltip(state));
    }

    /// <summary>
    /// Registers the hotkeys and shows the tray icon. Returns false (after informing the user)
    /// if the application cannot run, e.g. because a hotkey is already in use.
    /// </summary>
    public bool Start()
    {
        var bindings = new List<HotkeyBinding>
        {
            new(HotkeyAction.VolumeUp, _settings.VolumeUpHotkey, AllowRepeat: true),
            new(HotkeyAction.VolumeDown, _settings.VolumeDownHotkey, AllowRepeat: true),
        };
        if (_settings.MuteHotkey is { } mute)
        {
            bindings.Add(new(HotkeyAction.Mute, mute, AllowRepeat: false));
        }

        if (_settings.PlayPauseHotkey is { } playPause)
        {
            bindings.Add(new(HotkeyAction.PlayPause, playPause, AllowRepeat: false));
        }

        var failure = _hotkeys.RegisterAll(bindings);

        if (failure is not null)
        {
            var purpose = failure.Action switch
            {
                HotkeyAction.VolumeUp => "Lauter",
                HotkeyAction.VolumeDown => "Leiser",
                HotkeyAction.Mute => "Stumm",
                _ => "Wiedergabe/Pause",
            };
            MessageBox.Show(
                $"Die Tastenkombination {failure.Hotkey.DisplayName} ({purpose}) konnte nicht registriert werden.\n\n" +
                $"{failure.Reason}\n\n" +
                $"Bitte beenden Sie das andere Programm oder wählen Sie in der Datei\n{SettingsService.SettingsPath}\n" +
                $"eine andere Tastenkombination.\n\n{AppName} wird beendet.",
                AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        _notifyIcon.Visible = true;
        UpdateTooltip(_audio.TryGetState(out var state) ? state : null);
        return true;
    }

    protected override void ExitThreadCore()
    {
        if (!_exiting)
        {
            _exiting = true;
            ReleaseResources();
        }

        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ReleaseResources();
        }

        base.Dispose(disposing);
    }

    private void ReleaseResources()
    {
        if (_released)
        {
            return;
        }

        _released = true;

        // Remove the tray icon first so no stale icon remains in the notification area.
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _hotkeys.Dispose();
        _audio.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }

    private void OnHotkey(HotkeyAction action)
    {
        switch (action)
        {
            case HotkeyAction.VolumeUp:
                ChangeVolume(+_settings.StepPercent);
                break;
            case HotkeyAction.VolumeDown:
                ChangeVolume(-_settings.StepPercent);
                break;
            case HotkeyAction.Mute:
                ToggleMute();
                break;
            case HotkeyAction.PlayPause:
                TogglePlayPause();
                break;
        }
    }

    private void ToggleMute()
    {
        if (_audio.TryToggleMute(out var state))
        {
            _audioWarningShown = false;
            UpdateTooltip(state);
            return;
        }

        UpdateTooltip(null);
        WarnAudioUnavailable();
    }

    private async void TogglePlayPause()
    {
        // async void is acceptable here: it is an event-handler entry point and catches everything.
        try
        {
            var result = await _media.TogglePlayPauseAsync();
            if (!result.Success && !_exiting)
            {
                // Only shown on failure of an explicit user action, never for regular use.
                _notifyIcon.ShowBalloonTip(4000, AppName, result.Error ?? "Wiedergabe/Pause fehlgeschlagen.", ToolTipIcon.Info);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"VolumeTray: play/pause failed: {ex}");
        }
    }

    private void ChangeVolume(int delta)
    {
        if (_audio.TryChangeVolume(delta, out var state))
        {
            _audioWarningShown = false;
            UpdateTooltip(state);
            return;
        }

        UpdateTooltip(null);
        WarnAudioUnavailable();
    }

    /// <summary>Shows a single notification per failure streak (holding a key must not spam).</summary>
    private void WarnAudioUnavailable()
    {
        if (_audioWarningShown)
        {
            return;
        }

        _audioWarningShown = true;
        _notifyIcon.ShowBalloonTip(
            5000,
            AppName,
            (_audio.LastError ?? "Kein Audio-Wiedergabegerät verfügbar.") + " Beim nächsten Aufruf wird es erneut versucht.",
            ToolTipIcon.Warning);
    }

    private void ShowVolumeInfo()
    {
        if (_audio.TryGetState(out var state))
        {
            _audioWarningShown = false;
            UpdateTooltip(state);
            var device = string.IsNullOrEmpty(state.DeviceName) ? string.Empty : $"\nGerät: {state.DeviceName}";
            _notifyIcon.ShowBalloonTip(3000, AppName, $"Lautstärke: {FormatVolume(state)}{device}", ToolTipIcon.Info);
        }
        else
        {
            UpdateTooltip(null);
            _audioWarningShown = false;
            WarnAudioUnavailable();
        }
    }

    private void RefreshMenu()
    {
        if (_audio.TryGetState(out var state))
        {
            _volumeItem.Text = $"Lautstärke: {FormatVolume(state)}";
            _volumeItem.ToolTipText = state.DeviceName;
            _muteItem.Checked = state.Muted;
            UpdateTooltip(state);
        }
        else
        {
            _volumeItem.Text = "Lautstärke: kein Audiogerät";
            _volumeItem.ToolTipText = _audio.LastError;
            _muteItem.Checked = false;
            UpdateTooltip(null);
        }

        RefreshAutostartItem();
    }

    private void RefreshAutostartItem()
    {
        AutostartStatus status;
        try
        {
            status = _autostart.GetStatus();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"VolumeTray: autostart status failed: {ex}");
            _autostartItem.Text = "Autostart (Status unbekannt)";
            _autostartItem.Checked = false;
            return;
        }

        switch (status)
        {
            case AutostartStatus.Enabled:
                _autostartItem.Text = "Autostart deaktivieren";
                _autostartItem.Checked = true;
                _autostartItem.ToolTipText = _autostart.ShortcutPath;
                break;
            case AutostartStatus.EnabledWithOtherPath:
                _autostartItem.Text = "Autostart neu einrichten (Programmpfad geändert)";
                _autostartItem.Checked = false;
                _autostartItem.ToolTipText = $"Die Verknüpfung zeigt auf: {_autostart.CurrentShortcutTarget ?? "(unbekannt)"}";
                break;
            default:
                _autostartItem.Text = "Autostart aktivieren";
                _autostartItem.Checked = false;
                _autostartItem.ToolTipText = null;
                break;
        }
    }

    private void ToggleAutostart()
    {
        try
        {
            if (_autostart.GetStatus() == AutostartStatus.Enabled)
            {
                _autostart.Disable();
            }
            else
            {
                if (_autostart.IsExecutableInTemporaryLocation())
                {
                    var answer = MessageBox.Show(
                        $"{AppName} wird aus einem temporären Ordner ausgeführt:\n{_autostart.ExecutablePath}\n\n" +
                        "Für den Autostart sollte die EXE an einem dauerhaften Ort liegen. Trotzdem fortfahren?",
                        AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    if (answer != DialogResult.Yes)
                    {
                        return;
                    }
                }

                _autostart.Enable();
            }
        }
        catch (AutostartException ex)
        {
            MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        RefreshAutostartItem();
    }

    private void UpdateTooltip(VolumeState? state)
    {
        var text = state is { } s
            ? $"{AppName}\nLautstärke: {FormatVolume(s)}"
            : $"{AppName}\nKein Audiogerät verfügbar";

        _notifyIcon.Text = text.Length > NotifyIconTextMaxLength ? text[..NotifyIconTextMaxLength] : text;
    }

    private static string FormatVolume(VolumeState state) =>
        state.Muted ? $"{state.Percent} % (stumm)" : $"{state.Percent} %";

    private static Icon LoadTrayIcon()
    {
        using var stream = typeof(VolumeTrayContext).Assembly.GetManifestResourceStream("VolumeTray.Assets.VolumeTray.ico");
        if (stream is null)
        {
            return (Icon)SystemIcons.Application.Clone();
        }

        // Picks the best-matching frame for the current DPI (16 px at 100 %, 20 px at 125 %, ...).
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    /// <summary>No exception may escape a tray/hotkey event handler.</summary>
    private void RunSafely(Action action)
    {
        if (_exiting)
        {
            return;
        }

        try
        {
            action();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"VolumeTray: unexpected error: {ex}");
            try
            {
                _notifyIcon.ShowBalloonTip(5000, AppName, $"Unerwarteter Fehler: {ex.Message}", ToolTipIcon.Error);
            }
            catch
            {
                // The icon may already be gone while exiting.
            }
        }
    }
}
