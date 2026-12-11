using System.Diagnostics.CodeAnalysis;

namespace VolumeTray.Core;

/// <summary>Modifier flags; the values match the Win32 MOD_* constants used by RegisterHotKey.</summary>
[Flags]
internal enum HotkeyModifiers : uint
{
    None = 0x0000,
    Alt = 0x0001,     // MOD_ALT
    Control = 0x0002, // MOD_CONTROL
    Shift = 0x0004,   // MOD_SHIFT
    Win = 0x0008,     // MOD_WIN
}

/// <summary>A global hotkey: one or more modifiers plus exactly one key.</summary>
internal sealed record HotkeyDefinition(HotkeyModifiers Modifiers, Keys Key)
{
    public static HotkeyDefinition DefaultVolumeUp { get; } = new(HotkeyModifiers.Alt, Keys.PageUp);
    public static HotkeyDefinition DefaultVolumeDown { get; } = new(HotkeyModifiers.Alt, Keys.PageDown);
    public static HotkeyDefinition DefaultMute { get; } = new(HotkeyModifiers.Alt, Keys.End);
    public static HotkeyDefinition DefaultPlayPause { get; } = new(HotkeyModifiers.Alt, Keys.Pause);

    /// <summary>Win32 virtual key code (the <see cref="Keys"/> key-code values equal the VK_* codes).</summary>
    public uint VirtualKey => (uint)(Key & Keys.KeyCode);

    /// <summary>German, user-facing representation, e.g. "Alt + Bild ↑".</summary>
    public string DisplayName
    {
        get
        {
            var parts = new List<string>();
            if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Strg");
            if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
            if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Umschalt");
            if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
            parts.Add(KeyDisplayName(Key));
            return string.Join(" + ", parts);
        }
    }

    /// <summary>Canonical settings representation, e.g. "Alt+PageUp".</summary>
    public string SettingsText
    {
        get
        {
            var parts = new List<string>();
            if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
            if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
            if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
            if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
            parts.Add(KeySettingsName(Key));
            return string.Join("+", parts);
        }
    }

    public override string ToString() => DisplayName;

    private static string KeyDisplayName(Keys key) => key switch
    {
        Keys.PageUp => "Bild ↑",
        Keys.PageDown => "Bild ↓",
        Keys.Up => "Pfeil ↑",
        Keys.Down => "Pfeil ↓",
        Keys.Left => "Pfeil ←",
        Keys.Right => "Pfeil →",
        Keys.Home => "Pos1",
        Keys.End => "Ende",
        Keys.Insert => "Einfg",
        Keys.Delete => "Entf",
        Keys.Space => "Leertaste",
        Keys.Enter => "Eingabe",
        Keys.Back => "Rücktaste",
        Keys.Escape => "Esc",
        Keys.Add => "Num +",
        Keys.Subtract => "Num -",
        Keys.Multiply => "Num *",
        Keys.Divide => "Num /",
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + (key - Keys.NumPad0),
        _ => KeySettingsName(key),
    };

    private static string KeySettingsName(Keys key) => key switch
    {
        // Keys has several names for the same value; use stable, readable ones.
        Keys.PageUp => "PageUp",
        Keys.PageDown => "PageDown",
        Keys.Enter => "Enter",
        Keys.CapsLock => "CapsLock",
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        _ => key.ToString(),
    };
}

/// <summary>Parses hotkey texts such as "Alt+PageUp" or "Strg + Umschalt + F10".</summary>
internal static class HotkeyParser
{
    private static readonly Dictionary<string, HotkeyModifiers> ModifierAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Alt"] = HotkeyModifiers.Alt,
        ["Ctrl"] = HotkeyModifiers.Control,
        ["Control"] = HotkeyModifiers.Control,
        ["Strg"] = HotkeyModifiers.Control,
        ["Shift"] = HotkeyModifiers.Shift,
        ["Umschalt"] = HotkeyModifiers.Shift,
        ["Win"] = HotkeyModifiers.Win,
        ["Windows"] = HotkeyModifiers.Win,
    };

    private static readonly Dictionary<string, Keys> KeyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PgUp"] = Keys.PageUp,
        ["BildAuf"] = Keys.PageUp,
        ["Bild↑"] = Keys.PageUp,
        ["PgDn"] = Keys.PageDown,
        ["PgDown"] = Keys.PageDown,
        ["BildAb"] = Keys.PageDown,
        ["Bild↓"] = Keys.PageDown,
        ["Pos1"] = Keys.Home,
        ["Ende"] = Keys.End,
        ["Einfg"] = Keys.Insert,
        ["Entf"] = Keys.Delete,
        ["Del"] = Keys.Delete,
        ["Ins"] = Keys.Insert,
        ["Esc"] = Keys.Escape,
        ["Leertaste"] = Keys.Space,
        ["Untbr"] = Keys.Pause,
    };

    /// <summary>Keys that cannot serve as the main key of a hotkey.</summary>
    private static readonly HashSet<Keys> ForbiddenKeys =
    [
        Keys.None, Keys.KeyCode, Keys.LButton, Keys.RButton, Keys.MButton, Keys.XButton1, Keys.XButton2,
        Keys.ShiftKey, Keys.ControlKey, Keys.Menu, Keys.LShiftKey, Keys.RShiftKey,
        Keys.LControlKey, Keys.RControlKey, Keys.LMenu, Keys.RMenu, Keys.LWin, Keys.RWin,
    ];

    public static bool TryParse(string? text, [NotNullWhen(true)] out HotkeyDefinition? hotkey, [NotNullWhen(false)] out string? error)
    {
        hotkey = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = "Es wurde keine Tastenkombination angegeben.";
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        Keys? key = null;

        foreach (var rawToken in text.Split('+'))
        {
            var token = string.Concat(rawToken.Where(c => !char.IsWhiteSpace(c)));
            if (token.Length == 0)
            {
                error = $"\"{text}\" enthält ein leeres Element (z. B. doppeltes \"+\").";
                return false;
            }

            if (ModifierAliases.TryGetValue(token, out var modifier))
            {
                modifiers |= modifier;
                continue;
            }

            if (!TryParseKey(token, out var parsedKey))
            {
                error = $"\"{token}\" ist keine bekannte Taste.";
                return false;
            }

            if (key is not null)
            {
                error = $"\"{text}\" enthält mehr als eine Haupttaste. Erlaubt ist genau eine Taste plus Zusatztasten.";
                return false;
            }

            key = parsedKey;
        }

        if (key is null)
        {
            error = $"\"{text}\" enthält keine Haupttaste (z. B. PageUp, F10, A).";
            return false;
        }

        if (modifiers == HotkeyModifiers.None)
        {
            error = $"\"{text}\" benötigt mindestens eine Zusatztaste (Alt, Ctrl/Strg, Shift/Umschalt oder Win).";
            return false;
        }

        hotkey = new HotkeyDefinition(modifiers, key.Value);
        error = null;
        return true;
    }

    private static bool TryParseKey(string token, out Keys key)
    {
        if (KeyAliases.TryGetValue(token, out key))
        {
            return true;
        }

        // Single digits map to the number row keys D0–D9.
        if (token.Length == 1 && token[0] is >= '0' and <= '9')
        {
            key = Keys.D0 + (token[0] - '0');
            return true;
        }

        // Only accept real enum names: no numeric values, no comma-separated flag lists.
        if (!char.IsLetter(token[0]) || token.Contains(','))
        {
            key = Keys.None;
            return false;
        }

        if (!Enum.TryParse(token, ignoreCase: true, out key)
            || !Enum.IsDefined(key)
            || (key & ~Keys.KeyCode) != 0
            || ForbiddenKeys.Contains(key))
        {
            key = Keys.None;
            return false;
        }

        return true;
    }
}
