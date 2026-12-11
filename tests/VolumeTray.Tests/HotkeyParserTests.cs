using VolumeTray.Core;

namespace VolumeTray.Tests;

public class HotkeyParserTests
{
    [Theory]
    [InlineData("Alt+PageUp", (uint)(HotkeyModifiers.Alt), Keys.PageUp)]
    [InlineData("Alt+PageDown", (uint)(HotkeyModifiers.Alt), Keys.PageDown)]
    [InlineData("alt + pageup", (uint)(HotkeyModifiers.Alt), Keys.PageUp)]
    [InlineData("Alt+Prior", (uint)(HotkeyModifiers.Alt), Keys.PageUp)]
    [InlineData("Alt+PgDn", (uint)(HotkeyModifiers.Alt), Keys.PageDown)]
    [InlineData("Alt+Bild↑", (uint)(HotkeyModifiers.Alt), Keys.PageUp)]
    [InlineData("Strg+Umschalt+F10", (uint)(HotkeyModifiers.Control | HotkeyModifiers.Shift), Keys.F10)]
    [InlineData("Ctrl+Alt+Up", (uint)(HotkeyModifiers.Control | HotkeyModifiers.Alt), Keys.Up)]
    [InlineData("Win+Shift+A", (uint)(HotkeyModifiers.Win | HotkeyModifiers.Shift), Keys.A)]
    [InlineData("Ctrl+Alt+1", (uint)(HotkeyModifiers.Control | HotkeyModifiers.Alt), Keys.D1)]
    [InlineData("Alt+Page Up", (uint)(HotkeyModifiers.Alt), Keys.PageUp)]
    [InlineData("Alt+Alt+PageUp", (uint)(HotkeyModifiers.Alt), Keys.PageUp)]
    [InlineData("Alt+End", (uint)(HotkeyModifiers.Alt), Keys.End)]
    [InlineData("Alt+Ende", (uint)(HotkeyModifiers.Alt), Keys.End)]
    [InlineData("Alt+Pause", (uint)(HotkeyModifiers.Alt), Keys.Pause)]
    [InlineData("Alt+Untbr", (uint)(HotkeyModifiers.Alt), Keys.Pause)]
    public void TryParse_ValidInput(string text, uint modifiers, Keys key)
    {
        Assert.True(HotkeyParser.TryParse(text, out var hotkey, out var error), error);
        Assert.Equal(new HotkeyDefinition((HotkeyModifiers)modifiers, key), hotkey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("PageUp")]            // no modifier
    [InlineData("Alt")]               // no main key
    [InlineData("Alt+Ctrl")]          // no main key
    [InlineData("Alt+PageUp+PageDown")] // two main keys
    [InlineData("Alt+Foo")]           // unknown key
    [InlineData("Alt+33")]            // numeric key values are not accepted
    [InlineData("Alt+A,B")]           // flag lists are not accepted
    [InlineData("Alt++PageUp")]       // empty element
    [InlineData("Alt+ShiftKey")]      // modifier as main key
    [InlineData("Alt+LWin")]
    [InlineData("Alt+LButton")]       // mouse button
    [InlineData("Alt+KeyCode")]
    [InlineData("Alt+Modifiers")]
    public void TryParse_InvalidInput_ReturnsGermanError(string? text)
    {
        Assert.False(HotkeyParser.TryParse(text, out var hotkey, out var error));
        Assert.Null(hotkey);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Defaults_AreAltPageUpAndAltPageDown()
    {
        Assert.Equal(HotkeyModifiers.Alt, HotkeyDefinition.DefaultVolumeUp.Modifiers);
        Assert.Equal(Keys.PageUp, HotkeyDefinition.DefaultVolumeUp.Key);
        Assert.Equal(HotkeyModifiers.Alt, HotkeyDefinition.DefaultVolumeDown.Modifiers);
        Assert.Equal(Keys.PageDown, HotkeyDefinition.DefaultVolumeDown.Key);
    }

    [Fact]
    public void Win32Values_MatchRegisterHotKeyConstants()
    {
        // MOD_ALT = 0x0001, VK_PRIOR = 0x21, VK_NEXT = 0x22
        Assert.Equal(0x0001u, (uint)HotkeyDefinition.DefaultVolumeUp.Modifiers);
        Assert.Equal(0x21u, HotkeyDefinition.DefaultVolumeUp.VirtualKey);
        Assert.Equal(0x22u, HotkeyDefinition.DefaultVolumeDown.VirtualKey);
    }

    [Theory]
    [InlineData("Alt+PageUp", "Alt + Bild ↑")]
    [InlineData("Alt+PageDown", "Alt + Bild ↓")]
    [InlineData("Shift+Ctrl+F10", "Strg + Umschalt + F10")]
    [InlineData("Win+Alt+5", "Alt + Win + 5")]
    public void DisplayName_IsGerman(string text, string expected)
    {
        Assert.True(HotkeyParser.TryParse(text, out var hotkey, out _));
        Assert.Equal(expected, hotkey.DisplayName);
    }

    [Theory]
    [InlineData("Alt+PageUp")]
    [InlineData("Alt+PageDown")]
    [InlineData("Ctrl+Shift+F10")]
    [InlineData("Ctrl+Alt+1")]
    [InlineData("Alt+Win+Enter")]
    public void SettingsText_RoundTrips(string text)
    {
        Assert.True(HotkeyParser.TryParse(text, out var hotkey, out _));
        Assert.Equal(text, hotkey.SettingsText);
        Assert.True(HotkeyParser.TryParse(hotkey.SettingsText, out var reparsed, out _));
        Assert.Equal(hotkey, reparsed);
    }
}
