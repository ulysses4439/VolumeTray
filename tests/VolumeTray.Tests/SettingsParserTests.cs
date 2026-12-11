using VolumeTray.Core;

namespace VolumeTray.Tests;

public class SettingsParserTests
{
    [Fact]
    public void DefaultJson_ParsesToDefaultsWithoutProblems()
    {
        var result = SettingsParser.Parse(SettingsParser.CreateDefaultJson());

        Assert.False(result.HasProblems, string.Join("; ", result.Problems));
        Assert.Equal(AppSettings.Default, result.Settings);
        Assert.Equal(5, result.Settings.StepPercent);
    }

    [Fact]
    public void DefaultJson_IsHumanReadable()
    {
        var json = SettingsParser.CreateDefaultJson();

        Assert.Contains("\"Alt+PageUp\"", json);
        Assert.Contains("\"Alt+PageDown\"", json);
        Assert.Contains("\"StepPercent\": 5", json);
        Assert.Contains("\"MuteHotkey\": \"Alt+End\"", json);
        Assert.Contains("\"PlayPauseHotkey\": \"Alt+Pause\"", json);
    }

    [Fact]
    public void Defaults_MuteIsAltEnd_PlayPauseIsAltPause()
    {
        Assert.Equal(new HotkeyDefinition(HotkeyModifiers.Alt, Keys.End), AppSettings.Default.MuteHotkey);
        Assert.Equal(new HotkeyDefinition(HotkeyModifiers.Alt, Keys.Pause), AppSettings.Default.PlayPauseHotkey);
    }

    [Fact]
    public void OldSettingsFile_WithoutNewKeys_UsesDefaultsForThem()
    {
        var result = SettingsParser.Parse("""{ "VolumeUpHotkey": "Alt+PageUp", "VolumeDownHotkey": "Alt+PageDown", "StepPercent": 5 }""");

        Assert.False(result.HasProblems);
        Assert.Equal(HotkeyDefinition.DefaultMute, result.Settings.MuteHotkey);
        Assert.Equal(HotkeyDefinition.DefaultPlayPause, result.Settings.PlayPauseHotkey);
    }

    [Fact]
    public void EmptyText_DisablesOptionalHotkeys()
    {
        var result = SettingsParser.Parse("""{ "MuteHotkey": "", "PlayPauseHotkey": "  " }""");

        Assert.False(result.HasProblems, string.Join("; ", result.Problems));
        Assert.Null(result.Settings.MuteHotkey);
        Assert.Null(result.Settings.PlayPauseHotkey);
    }

    [Fact]
    public void EmptyText_IsInvalidForVolumeHotkeys()
    {
        var result = SettingsParser.Parse("""{ "VolumeDownHotkey": "" }""");

        Assert.Single(result.Problems);
        Assert.Equal(HotkeyDefinition.DefaultVolumeDown, result.Settings.VolumeDownHotkey);
    }

    [Fact]
    public void CustomOptionalHotkeys_AreApplied()
    {
        var result = SettingsParser.Parse("""{ "MuteHotkey": "Ctrl+Alt+M", "PlayPauseHotkey": "Alt+Untbr" }""");

        Assert.False(result.HasProblems, string.Join("; ", result.Problems));
        Assert.Equal(new HotkeyDefinition(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.M), result.Settings.MuteHotkey);
        Assert.Equal(new HotkeyDefinition(HotkeyModifiers.Alt, Keys.Pause), result.Settings.PlayPauseHotkey);
    }

    [Fact]
    public void InvalidOptionalHotkey_FallsBackToDefaultWithProblem()
    {
        var result = SettingsParser.Parse("""{ "MuteHotkey": "End" }""");

        Assert.Single(result.Problems);
        Assert.Contains("MuteHotkey", result.Problems[0]);
        Assert.Equal(HotkeyDefinition.DefaultMute, result.Settings.MuteHotkey);
    }

    [Fact]
    public void OptionalHotkey_CollidingWithVolumeHotkey_IsDisabled()
    {
        // User moved "louder" to Alt+End, which is the default of MuteHotkey.
        var result = SettingsParser.Parse("""{ "VolumeUpHotkey": "Alt+End" }""");

        Assert.Single(result.Problems);
        Assert.Contains("MuteHotkey", result.Problems[0]);
        Assert.Equal(new HotkeyDefinition(HotkeyModifiers.Alt, Keys.End), result.Settings.VolumeUpHotkey);
        Assert.Null(result.Settings.MuteHotkey);
        Assert.Equal(HotkeyDefinition.DefaultPlayPause, result.Settings.PlayPauseHotkey);
    }

    [Fact]
    public void PlayPause_CollidingWithMute_IsDisabled()
    {
        var result = SettingsParser.Parse("""{ "MuteHotkey": "Alt+F9", "PlayPauseHotkey": "alt+f9" }""");

        Assert.Single(result.Problems);
        Assert.Contains("PlayPauseHotkey", result.Problems[0]);
        Assert.Equal(Keys.F9, result.Settings.MuteHotkey!.Key);
        Assert.Null(result.Settings.PlayPauseHotkey);
    }

    [Fact]
    public void ShippedSettingsFile_MatchesDefaults()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "settings.json");
        Assert.True(File.Exists(path), $"settings.json not found in {AppContext.BaseDirectory}");

        var result = SettingsParser.Parse(File.ReadAllText(path));

        Assert.False(result.HasProblems, string.Join("; ", result.Problems));
        Assert.Equal(AppSettings.Default, result.Settings);
    }

    [Fact]
    public void CustomValues_AreApplied()
    {
        var result = SettingsParser.Parse("""
            {
              "VolumeUpHotkey": "Ctrl+Alt+Up",
              "VolumeDownHotkey": "Ctrl+Alt+Down",
              "StepPercent": 2
            }
            """);

        Assert.False(result.HasProblems, string.Join("; ", result.Problems));
        Assert.Equal(new HotkeyDefinition(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.Up), result.Settings.VolumeUpHotkey);
        Assert.Equal(new HotkeyDefinition(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.Down), result.Settings.VolumeDownHotkey);
        Assert.Equal(2, result.Settings.StepPercent);
    }

    [Fact]
    public void PropertyNames_AreCaseInsensitive_CommentsAndTrailingCommasAllowed()
    {
        var result = SettingsParser.Parse("""
            {
              // comment
              "volumeuphotkey": "Alt+F11",
              "VOLUMEDOWNHOTKEY": "Alt+F12",
              "stepPercent": 10,
            }
            """);

        Assert.False(result.HasProblems, string.Join("; ", result.Problems));
        Assert.Equal(Keys.F11, result.Settings.VolumeUpHotkey.Key);
        Assert.Equal(Keys.F12, result.Settings.VolumeDownHotkey.Key);
        Assert.Equal(10, result.Settings.StepPercent);
    }

    [Fact]
    public void MissingValues_UseDefaultsSilently()
    {
        var result = SettingsParser.Parse("""{ "StepPercent": 3 }""");

        Assert.False(result.HasProblems);
        Assert.Equal(HotkeyDefinition.DefaultVolumeUp, result.Settings.VolumeUpHotkey);
        Assert.Equal(HotkeyDefinition.DefaultVolumeDown, result.Settings.VolumeDownHotkey);
        Assert.Equal(3, result.Settings.StepPercent);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1, 2]")]
    [InlineData("\"text\"")]
    public void InvalidDocument_FallsBackToDefaultsWithProblem(string json)
    {
        var result = SettingsParser.Parse(json);

        Assert.True(result.HasProblems);
        Assert.Equal(AppSettings.Default, result.Settings);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("51")]
    [InlineData("-5")]
    [InlineData("2.5")]
    [InlineData("\"5\"")]
    [InlineData("null")]
    public void InvalidStep_FallsBackToDefaultWithProblem(string stepJson)
    {
        var result = SettingsParser.Parse($$"""{ "StepPercent": {{stepJson}}, "VolumeUpHotkey": "Alt+F1" }""");

        Assert.Single(result.Problems);
        Assert.Contains("StepPercent", result.Problems[0]);
        Assert.Equal(AppSettings.DefaultStepPercent, result.Settings.StepPercent);
        Assert.Equal(Keys.F1, result.Settings.VolumeUpHotkey.Key); // valid values are kept
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("50", 50)]
    public void StepBounds_AreAccepted(string stepJson, int expected)
    {
        var result = SettingsParser.Parse($$"""{ "StepPercent": {{stepJson}} }""");

        Assert.False(result.HasProblems);
        Assert.Equal(expected, result.Settings.StepPercent);
    }

    [Theory]
    [InlineData("\"PageUp\"")]
    [InlineData("\"Alt+Nonsense\"")]
    [InlineData("42")]
    [InlineData("\"\"")]
    public void InvalidHotkey_FallsBackToDefaultWithProblem(string hotkeyJson)
    {
        var result = SettingsParser.Parse($$"""{ "VolumeUpHotkey": {{hotkeyJson}} }""");

        Assert.Single(result.Problems);
        Assert.Contains("VolumeUpHotkey", result.Problems[0]);
        Assert.Equal(HotkeyDefinition.DefaultVolumeUp, result.Settings.VolumeUpHotkey);
    }

    [Fact]
    public void IdenticalHotkeys_FallBackToDefaultsWithProblem()
    {
        var result = SettingsParser.Parse("""{ "VolumeUpHotkey": "Alt+F5", "VolumeDownHotkey": "alt + f5" }""");

        Assert.Single(result.Problems);
        Assert.Equal(HotkeyDefinition.DefaultVolumeUp, result.Settings.VolumeUpHotkey);
        Assert.Equal(HotkeyDefinition.DefaultVolumeDown, result.Settings.VolumeDownHotkey);
    }

    [Fact]
    public void UnknownProperty_IsReported()
    {
        var result = SettingsParser.Parse("""{ "StepPrecent": 10 }""");

        Assert.Single(result.Problems);
        Assert.Contains("StepPrecent", result.Problems[0]);
        Assert.Equal(AppSettings.Default, result.Settings);
    }
}
