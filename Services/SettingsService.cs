using VolumeTray.Core;

namespace VolumeTray.Services;

/// <summary>Reads settings.json next to the executable and creates it with defaults if missing.</summary>
internal static class SettingsService
{
    public const string FileName = "settings.json";

    public static string SettingsPath => Path.Combine(AppContext.BaseDirectory, FileName);

    public static SettingsParseResult Load()
    {
        var path = SettingsPath;

        if (!File.Exists(path))
        {
            try
            {
                File.WriteAllText(path, SettingsParser.CreateDefaultJson());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new SettingsParseResult(AppSettings.Default,
                [
                    $"Die Datei \"{path}\" fehlt und konnte nicht angelegt werden ({ex.Message}). Es werden die Standardwerte verwendet.",
                ]);
            }

            return new SettingsParseResult(AppSettings.Default, []);
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new SettingsParseResult(AppSettings.Default,
            [
                $"Die Datei \"{path}\" konnte nicht gelesen werden ({ex.Message}). Es werden die Standardwerte verwendet.",
            ]);
        }

        return SettingsParser.Parse(json);
    }
}
