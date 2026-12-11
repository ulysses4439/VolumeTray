using System.Text.Encodings.Web;
using System.Text.Json;

namespace VolumeTray.Core;

/// <summary>Validated application settings.</summary>
/// <param name="MuteHotkey">Toggles mute; <c>null</c> = disabled.</param>
/// <param name="PlayPauseHotkey">Toggles play/pause of the current media session; <c>null</c> = disabled.</param>
internal sealed record AppSettings(
    HotkeyDefinition VolumeUpHotkey,
    HotkeyDefinition VolumeDownHotkey,
    int StepPercent,
    HotkeyDefinition? MuteHotkey,
    HotkeyDefinition? PlayPauseHotkey)
{
    public const int DefaultStepPercent = 5;
    public const int MinStepPercent = 1;
    public const int MaxStepPercent = 50;

    public static AppSettings Default { get; } = new(
        HotkeyDefinition.DefaultVolumeUp,
        HotkeyDefinition.DefaultVolumeDown,
        DefaultStepPercent,
        HotkeyDefinition.DefaultMute,
        HotkeyDefinition.DefaultPlayPause);
}

/// <summary>Result of parsing settings.json: usable settings plus user-facing problem descriptions.</summary>
internal sealed record SettingsParseResult(AppSettings Settings, IReadOnlyList<string> Problems)
{
    public bool HasProblems => Problems.Count > 0;
}

/// <summary>
/// Parses and validates the JSON content of settings.json. Invalid or missing values fall back to
/// their defaults; every invalid value is reported in German so it can be shown to the user.
/// </summary>
internal static class SettingsParser
{
    public const string VolumeUpKey = "VolumeUpHotkey";
    public const string VolumeDownKey = "VolumeDownHotkey";
    public const string StepKey = "StepPercent";
    public const string MuteKey = "MuteHotkey";
    public const string PlayPauseKey = "PlayPauseHotkey";

    private static readonly string[] KnownKeys = [VolumeUpKey, VolumeDownKey, StepKey, MuteKey, PlayPauseKey];

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    public static SettingsParseResult Parse(string json)
    {
        var problems = new List<string>();
        var defaults = AppSettings.Default;

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, DocumentOptions);
        }
        catch (JsonException ex)
        {
            problems.Add($"Die Datei ist kein gültiges JSON ({ex.Message}). Es werden alle Standardwerte verwendet.");
            return new SettingsParseResult(defaults, problems);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                problems.Add("Die Datei muss ein JSON-Objekt { ... } enthalten. Es werden alle Standardwerte verwendet.");
                return new SettingsParseResult(defaults, problems);
            }

            var elements = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in root.EnumerateObject())
            {
                var known = KnownKeys.FirstOrDefault(k => string.Equals(k, property.Name, StringComparison.OrdinalIgnoreCase));
                if (known is null)
                    problems.Add($"Unbekannte Einstellung \"{property.Name}\" wird ignoriert.");
                else
                    elements[known] = property.Value;
            }

            JsonElement? Get(string key) => elements.TryGetValue(key, out var e) ? e : null;

            var up = ParseHotkey(Get(VolumeUpKey), VolumeUpKey, defaults.VolumeUpHotkey, allowDisable: false, problems)!;
            var down = ParseHotkey(Get(VolumeDownKey), VolumeDownKey, defaults.VolumeDownHotkey, allowDisable: false, problems)!;
            var step = ParseStep(Get(StepKey), defaults.StepPercent, problems);
            var mute = ParseHotkey(Get(MuteKey), MuteKey, defaults.MuteHotkey, allowDisable: true, problems);
            var playPause = ParseHotkey(Get(PlayPauseKey), PlayPauseKey, defaults.PlayPauseHotkey, allowDisable: true, problems);

            if (up == down)
            {
                problems.Add(
                    $"\"{VolumeUpKey}\" und \"{VolumeDownKey}\" verwenden dieselbe Tastenkombination ({up.DisplayName}). " +
                    $"Es werden die Standardwerte {defaults.VolumeUpHotkey.DisplayName} und {defaults.VolumeDownHotkey.DisplayName} verwendet.");
                up = defaults.VolumeUpHotkey;
                down = defaults.VolumeDownHotkey;
            }

            // Optional hotkeys that collide with an earlier one are disabled (volume keys take precedence).
            var taken = new List<(string Name, HotkeyDefinition Hotkey)> { (VolumeUpKey, up), (VolumeDownKey, down) };
            mute = DisableIfTaken(MuteKey, mute, taken, problems);
            playPause = DisableIfTaken(PlayPauseKey, playPause, taken, problems);

            return new SettingsParseResult(new AppSettings(up, down, step, mute, playPause), problems);
        }
    }

    /// <summary>Content written when settings.json does not exist.</summary>
    public static string CreateDefaultJson()
    {
        var defaults = AppSettings.Default;
        var values = new Dictionary<string, object>
        {
            [VolumeUpKey] = defaults.VolumeUpHotkey.SettingsText,
            [VolumeDownKey] = defaults.VolumeDownHotkey.SettingsText,
            [StepKey] = defaults.StepPercent,
            [MuteKey] = defaults.MuteHotkey!.SettingsText,
            [PlayPauseKey] = defaults.PlayPauseHotkey!.SettingsText,
        };
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            // Keep "+" readable instead of escaping it; the file is local and never embedded in HTML.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        return JsonSerializer.Serialize(values, options) + Environment.NewLine;
    }

    private static HotkeyDefinition? DisableIfTaken(
        string name, HotkeyDefinition? hotkey, List<(string Name, HotkeyDefinition Hotkey)> taken, List<string> problems)
    {
        if (hotkey is null)
        {
            return null;
        }

        var conflict = taken.FirstOrDefault(t => t.Hotkey == hotkey);
        if (conflict.Name is not null)
        {
            problems.Add(
                $"\"{name}\" verwendet dieselbe Tastenkombination wie \"{conflict.Name}\" ({hotkey.DisplayName}). " +
                $"\"{name}\" wird deaktiviert.");
            return null;
        }

        taken.Add((name, hotkey));
        return hotkey;
    }

    private static HotkeyDefinition? ParseHotkey(
        JsonElement? element, string name, HotkeyDefinition? fallback, bool allowDisable, List<string> problems)
    {
        if (element is null)
        {
            return fallback;
        }

        var fallbackText = fallback is null ? "deaktiviert" : $"Standardwert {fallback.DisplayName} wird verwendet";

        if (element.Value.ValueKind != JsonValueKind.String)
        {
            problems.Add($"\"{name}\" muss ein Text wie \"Alt+PageUp\" sein. {fallbackText}.");
            return fallback;
        }

        var text = element.Value.GetString();
        if (allowDisable && string.IsNullOrWhiteSpace(text))
        {
            return null; // "" = function deliberately disabled
        }

        if (!HotkeyParser.TryParse(text, out var hotkey, out var error))
        {
            problems.Add($"\"{name}\": {error} {fallbackText}.");
            return fallback;
        }

        return hotkey;
    }

    private static int ParseStep(JsonElement? element, int fallback, List<string> problems)
    {
        if (element is null)
        {
            return fallback;
        }

        if (element.Value.ValueKind != JsonValueKind.Number
            || !element.Value.TryGetInt32(out var step)
            || step < AppSettings.MinStepPercent
            || step > AppSettings.MaxStepPercent)
        {
            problems.Add(
                $"\"{StepKey}\" muss eine ganze Zahl von {AppSettings.MinStepPercent} bis {AppSettings.MaxStepPercent} sein " +
                $"(gefunden: {element.Value.GetRawText()}). Standardwert {fallback} wird verwendet.");
            return fallback;
        }

        return step;
    }
}
