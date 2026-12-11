using System.ComponentModel;
using System.Runtime.InteropServices;
using VolumeTray.Core;

namespace VolumeTray.Services;

internal enum HotkeyAction
{
    VolumeUp = 1,
    VolumeDown = 2,
    Mute = 3,
    PlayPause = 4,
}

/// <param name="AllowRepeat">
/// true: holding the keys repeats the action (no MOD_NOREPEAT) – used for volume up/down.
/// false: one action per key press (MOD_NOREPEAT) – used for toggles such as mute or play/pause.
/// </param>
internal readonly record struct HotkeyBinding(HotkeyAction Action, HotkeyDefinition Hotkey, bool AllowRepeat);

/// <summary>Describes why a hotkey could not be registered.</summary>
internal sealed record HotkeyRegistrationFailure(HotkeyAction Action, HotkeyDefinition Hotkey, int Win32Error)
{
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    public bool IsConflict => Win32Error == ErrorHotkeyAlreadyRegistered;

    public string Reason => IsConflict
        ? "Die Tastenkombination wird bereits von einem anderen Programm oder von Windows verwendet."
        : new Win32Exception(Win32Error).Message;
}

/// <summary>
/// Registers system-wide hotkeys via Win32 RegisterHotKey on a hidden message-only window and
/// raises <see cref="HotkeyPressed"/> for each WM_HOTKEY. For bindings with
/// <see cref="HotkeyBinding.AllowRepeat"/> MOD_NOREPEAT is intentionally not used, so holding the
/// keys produces repeated events (keyboard auto-repeat).
/// </summary>
internal sealed class HotkeyService : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private readonly MessageWindow _window;
    private readonly List<HotkeyAction> _registered = [];
    private bool _disposed;

    public HotkeyService()
    {
        _window = new MessageWindow(this);
    }

    public event EventHandler<HotkeyAction>? HotkeyPressed;

    /// <summary>
    /// Registers all hotkeys. If any registration fails, every hotkey registered by this call is
    /// released again and the failure is returned. Hotkeys of other programs are never overwritten.
    /// </summary>
    public HotkeyRegistrationFailure? RegisterAll(IEnumerable<HotkeyBinding> bindings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        foreach (var (action, hotkey, allowRepeat) in bindings)
        {
            var modifiers = (uint)hotkey.Modifiers | (allowRepeat ? 0u : MOD_NOREPEAT);
            if (!RegisterHotKey(_window.Handle, (int)action, modifiers, hotkey.VirtualKey))
            {
                var error = Marshal.GetLastPInvokeError();
                UnregisterAll();
                return new HotkeyRegistrationFailure(action, hotkey, error);
            }

            _registered.Add(action);
        }

        return null;
    }

    public void UnregisterAll()
    {
        foreach (var action in _registered)
        {
            UnregisterHotKey(_window.Handle, (int)action);
        }

        _registered.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnregisterAll();
        _window.DestroyHandle();
    }

    private void OnHotkeyMessage(IntPtr id)
    {
        var action = (HotkeyAction)id.ToInt32();
        if (_registered.Contains(action))
        {
            HotkeyPressed?.Invoke(this, action);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    /// <summary>Invisible message-only window that receives WM_HOTKEY on the UI thread's message loop.</summary>
    private sealed class MessageWindow : NativeWindow
    {
        private readonly HotkeyService _owner;

        public MessageWindow(HotkeyService owner)
        {
            _owner = owner;
            CreateHandle(new CreateParams
            {
                Caption = "VolumeTray.HotkeyWindow",
                Parent = HWND_MESSAGE,
            });
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                _owner.OnHotkeyMessage(m.WParam);
                return;
            }

            base.WndProc(ref m);
        }
    }
}
