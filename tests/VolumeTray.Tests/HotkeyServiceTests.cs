using VolumeTray.Core;
using VolumeTray.Services;

namespace VolumeTray.Tests;

/// <summary>
/// Integration tests against the real Win32 RegisterHotKey API. They use rarely assigned
/// combinations (Ctrl+Alt+Shift+F21..F24) so that no hotkeys of the user are affected.
/// They do not send key presses.
/// </summary>
public class HotkeyServiceTests
{
    private static readonly HotkeyModifiers AllMods = HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift;
    private static readonly HotkeyDefinition F21 = new(AllMods, Keys.F21);
    private static readonly HotkeyDefinition F22 = new(AllMods, Keys.F22);
    private static readonly HotkeyDefinition F23 = new(AllMods, Keys.F23);
    private static readonly HotkeyDefinition F24 = new(AllMods, Keys.F24);

    private static HotkeyBinding Repeat(HotkeyAction action, HotkeyDefinition hotkey) => new(action, hotkey, AllowRepeat: true);
    private static HotkeyBinding Toggle(HotkeyAction action, HotkeyDefinition hotkey) => new(action, hotkey, AllowRepeat: false);

    [Fact]
    public void Register_Conflict_Rollback_And_Release()
    {
        using var first = new HotkeyService();
        Assert.Null(first.RegisterAll([Repeat(HotkeyAction.VolumeUp, F23), Repeat(HotkeyAction.VolumeDown, F24)]));

        // Second registrar: F22 is free, F24 is taken -> conflict, and F22 must be rolled back.
        using (var second = new HotkeyService())
        {
            var failure = second.RegisterAll([Repeat(HotkeyAction.VolumeUp, F22), Repeat(HotkeyAction.VolumeDown, F24)]);
            Assert.NotNull(failure);
            Assert.True(failure.IsConflict, $"Win32 error {failure.Win32Error}");
            Assert.Equal(HotkeyAction.VolumeDown, failure.Action);
            Assert.Equal(F24, failure.Hotkey);
        }

        using (var third = new HotkeyService())
        {
            // F22 was released by the rollback of "second".
            Assert.Null(third.RegisterAll([Repeat(HotkeyAction.VolumeUp, F22)]));
        }

        // Releasing "first" frees F23/F24 for others.
        first.Dispose();
        using var fourth = new HotkeyService();
        Assert.Null(fourth.RegisterAll([Repeat(HotkeyAction.VolumeUp, F23), Repeat(HotkeyAction.VolumeDown, F24)]));
    }

    [Fact]
    public void NoRepeatBindings_RegisterAndConflictLikeOthers()
    {
        // MOD_NOREPEAT does not change the identity of a hotkey: the same combination stays taken.
        using var first = new HotkeyService();
        Assert.Null(first.RegisterAll([Toggle(HotkeyAction.Mute, F21), Toggle(HotkeyAction.PlayPause, F22)]));

        using var second = new HotkeyService();
        var failure = second.RegisterAll([Repeat(HotkeyAction.VolumeUp, F21)]);
        Assert.NotNull(failure);
        Assert.True(failure.IsConflict);
    }
}
