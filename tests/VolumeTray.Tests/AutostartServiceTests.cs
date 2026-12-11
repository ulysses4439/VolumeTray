using VolumeTray.Services;

namespace VolumeTray.Tests;

/// <summary>
/// Tests the shortcut handling against a temporary folder; the user's real startup folder is not touched.
/// </summary>
public sealed class AutostartServiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "VolumeTrayTests_" + Guid.NewGuid().ToString("N"));
    private readonly string _exeA;
    private readonly string _exeB;

    public AutostartServiceTests()
    {
        Directory.CreateDirectory(_folder);
        _exeA = Path.Combine(_folder, "A", "VolumeTray.exe");
        _exeB = Path.Combine(_folder, "B", "VolumeTray.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(_exeA)!);
        Directory.CreateDirectory(Path.GetDirectoryName(_exeB)!);
        File.WriteAllBytes(_exeA, []);
        File.WriteAllBytes(_exeB, []);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Enable_Status_Moved_Disable()
    {
        var startup = Path.Combine(_folder, "Startup");
        Directory.CreateDirectory(startup);
        var foreignFile = Path.Combine(startup, "Other.lnk");
        File.WriteAllText(foreignFile, "not ours");

        var serviceA = new AutostartService(startup, _exeA);
        Assert.Equal(AutostartStatus.Disabled, serviceA.GetStatus());

        serviceA.Enable();
        Assert.True(File.Exists(Path.Combine(startup, "VolumeTray.lnk")));
        Assert.Equal(AutostartStatus.Enabled, serviceA.GetStatus());
        Assert.Equal(_exeA, serviceA.CurrentShortcutTarget, ignoreCase: true);

        // Same shortcut seen from a moved executable.
        var serviceB = new AutostartService(startup, _exeB);
        Assert.Equal(AutostartStatus.EnabledWithOtherPath, serviceB.GetStatus());

        // Re-creating fixes the target.
        serviceB.Enable();
        Assert.Equal(AutostartStatus.Enabled, serviceB.GetStatus());
        Assert.Equal(AutostartStatus.EnabledWithOtherPath, serviceA.GetStatus());

        serviceB.Disable();
        Assert.Equal(AutostartStatus.Disabled, serviceB.GetStatus());
        Assert.False(File.Exists(Path.Combine(startup, "VolumeTray.lnk")));

        // Only the own shortcut is managed.
        Assert.True(File.Exists(foreignFile));

        // Disabling twice is harmless.
        serviceB.Disable();
    }

    [Fact]
    public void Enable_RejectsNonExecutable()
    {
        var service = new AutostartService(Path.Combine(_folder, "Startup2"), Path.Combine(_folder, "VolumeTray.dll"));
        Assert.Throws<AutostartException>(service.Enable);
    }
}
