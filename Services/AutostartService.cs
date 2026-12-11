using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace VolumeTray.Services;

internal enum AutostartStatus
{
    /// <summary>No own shortcut in the user's startup folder.</summary>
    Disabled,

    /// <summary>The shortcut exists and points to the running executable.</summary>
    Enabled,

    /// <summary>The shortcut exists but points to a different path (e.g. the EXE was moved).</summary>
    EnabledWithOtherPath,
}

/// <summary>Raised for autostart failures; the message is German and shown to the user.</summary>
internal sealed class AutostartException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Manages exactly one shortcut, "VolumeTray.lnk", in the per-user startup folder
/// (<see cref="Environment.SpecialFolder.Startup"/>). No admin rights, no registry, no other files.
/// The shortcut is created through the Shell's IShellLinkW COM interface (no Windows Script Host).
/// </summary>
internal sealed class AutostartService
{
    private const string ShortcutFileName = "VolumeTray.lnk";

    private readonly string? _startupFolderOverride;

    /// <param name="startupFolder">Only for tests: replaces the user's startup folder.</param>
    /// <param name="executablePath">Only for tests: replaces the path of the running executable.</param>
    public AutostartService(string? startupFolder = null, string? executablePath = null)
    {
        _startupFolderOverride = startupFolder;
        ExecutablePath = Path.GetFullPath(executablePath ?? Environment.ProcessPath ?? Application.ExecutablePath);
    }

    /// <summary>Absolute path of the running executable.</summary>
    public string ExecutablePath { get; }

    public string? StartupFolder
    {
        get
        {
            var folder = _startupFolderOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return string.IsNullOrEmpty(folder) ? null : folder;
        }
    }

    public string? ShortcutPath => StartupFolder is { } folder ? Path.Combine(folder, ShortcutFileName) : null;

    /// <summary>Target path of the existing shortcut (if any), set by <see cref="GetStatus"/>.</summary>
    public string? CurrentShortcutTarget { get; private set; }

    public AutostartStatus GetStatus()
    {
        CurrentShortcutTarget = null;
        var shortcut = ShortcutPath;
        if (shortcut is null || !File.Exists(shortcut))
        {
            return AutostartStatus.Disabled;
        }

        string? target;
        try
        {
            target = ReadShortcutTarget(shortcut);
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException)
        {
            // Unreadable shortcut: treat it as outdated so the user can repair it.
            return AutostartStatus.EnabledWithOtherPath;
        }

        CurrentShortcutTarget = target;
        return PathsEqual(target, ExecutablePath) ? AutostartStatus.Enabled : AutostartStatus.EnabledWithOtherPath;
    }

    /// <summary>Creates or overwrites the own shortcut so that it points to the running executable.</summary>
    public void Enable()
    {
        if (!string.Equals(Path.GetExtension(ExecutablePath), ".exe", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Path.GetFileNameWithoutExtension(ExecutablePath), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            throw new AutostartException(
                $"Autostart kann nur für die VolumeTray.exe eingerichtet werden (aktueller Prozess: {ExecutablePath}).");
        }

        var folder = StartupFolder ?? throw new AutostartException(
            "Der Autostart-Ordner des Benutzers konnte nicht ermittelt werden.");
        var shortcut = Path.Combine(folder, ShortcutFileName);

        IShellLinkW? link = null;
        try
        {
            Directory.CreateDirectory(folder);
            link = (IShellLinkW)new ShellLink();
            link.SetPath(ExecutablePath);
            link.SetWorkingDirectory(Path.GetDirectoryName(ExecutablePath) ?? folder);
            link.SetDescription("VolumeTray – Lautstärke per Tastenkombination");
            link.SetIconLocation(ExecutablePath, 0);
            ((IPersistFile)link).Save(shortcut, true);
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException)
        {
            throw new AutostartException(
                $"Die Autostart-Verknüpfung konnte nicht erstellt werden:\n{shortcut}\n\n{ex.Message}\n\n" +
                "Möglicherweise ist der Zugriff durch eine Richtlinie gesperrt.", ex);
        }
        finally
        {
            if (link is not null)
            {
                Marshal.FinalReleaseComObject(link);
            }
        }
    }

    /// <summary>Deletes the own shortcut. Nothing else in the startup folder is touched.</summary>
    public void Disable()
    {
        var shortcut = ShortcutPath;
        if (shortcut is null || !File.Exists(shortcut))
        {
            return;
        }

        try
        {
            File.Delete(shortcut);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AutostartException(
                $"Die Autostart-Verknüpfung konnte nicht entfernt werden:\n{shortcut}\n\n{ex.Message}", ex);
        }
    }

    /// <summary>True if the executable runs from a temporary folder, which is unsuitable for autostart.</summary>
    public bool IsExecutableInTemporaryLocation()
    {
        var temp = Path.GetFullPath(Path.GetTempPath());
        return ExecutablePath.StartsWith(temp, StringComparison.OrdinalIgnoreCase);
    }

    private static string? ReadShortcutTarget(string shortcut)
    {
        IShellLinkW? link = null;
        try
        {
            link = (IShellLinkW)new ShellLink();
            const int STGM_READ = 0;
            ((IPersistFile)link).Load(shortcut, STGM_READ);
            var buffer = new StringBuilder(32768);
            link.GetPath(buffer, buffer.Capacity, IntPtr.Zero, 0);
            return buffer.Length > 0 ? buffer.ToString() : null;
        }
        finally
        {
            if (link is not null)
            {
                Marshal.FinalReleaseComObject(link);
            }
        }
    }

    private static bool PathsEqual(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
        {
            return false;
        }

        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}
