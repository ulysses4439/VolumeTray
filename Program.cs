using System.Diagnostics;
using VolumeTray.Services;

namespace VolumeTray;

internal static class Program
{
    /// <summary>
    /// Per-user/per-session single-instance mutex ("Local\" = current logon session).
    /// </summary>
    private const string MutexName = @"Local\VolumeTray_SingleInstance_7C3F0E1A-5B2D-4C8E-9F61-2A4D8B6E1F35";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                $"{VolumeTrayContext.AppName} läuft bereits. Das Symbol befindet sich im Infobereich der Taskleiste.",
                VolumeTrayContext.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportUnexpectedError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportUnexpectedError(e.ExceptionObject as Exception);

        // Install the WinForms synchronization context before the services capture it.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        var settingsResult = SettingsService.Load();
        if (settingsResult.HasProblems)
        {
            MessageBox.Show(
                $"Die Einstellungsdatei enthält Fehler:\n{SettingsService.SettingsPath}\n\n" +
                string.Join("\n", settingsResult.Problems.Select(p => "• " + p)) +
                $"\n\n{VolumeTrayContext.AppName} startet mit den übrigen gültigen Einstellungen.",
                VolumeTrayContext.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        using var context = new VolumeTrayContext(settingsResult.Settings);
        if (!context.Start())
        {
            return;
        }

        Application.Run(context);
    }

    private static void ReportUnexpectedError(Exception? ex)
    {
        Debug.WriteLine($"VolumeTray: unhandled exception: {ex}");
        try
        {
            MessageBox.Show(
                $"Unerwarteter Fehler: {ex?.Message ?? "unbekannt"}",
                VolumeTrayContext.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch
        {
            // Nothing more we can do.
        }
    }
}
