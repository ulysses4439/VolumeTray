using System.Diagnostics;
using Windows.Media.Control;

namespace VolumeTray.Services;

/// <summary>Outcome of a play/pause request; <see cref="Error"/> is German and shown to the user.</summary>
internal readonly record struct MediaToggleResult(bool Success, string? Error);

/// <summary>
/// Starts/pauses the current media session through the Windows media controls
/// (GlobalSystemMediaTransportControlsSessionManager) – the same session that the Windows volume
/// flyout shows, e.g. Spotify. No key presses are simulated.
/// </summary>
internal sealed class MediaService
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private bool _busy;

    public async Task<MediaToggleResult> TogglePlayPauseAsync()
    {
        if (_busy)
        {
            return new MediaToggleResult(true, null); // previous request still running
        }

        _busy = true;
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            var session = FindSession(_manager);
            if (session is null)
            {
                return new MediaToggleResult(false,
                    "Es wurde keine Medienwiedergabe gefunden. Bitte die Musik-App (z. B. Spotify) starten.");
            }

            if (await session.TryTogglePlayPauseAsync())
            {
                return new MediaToggleResult(true, null);
            }

            return new MediaToggleResult(false,
                $"Die App \"{AppName(session)}\" hat Wiedergabe/Pause abgelehnt.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"VolumeTray: media control failed: {ex}");
            _manager = null; // request a fresh manager next time
            return new MediaToggleResult(false, $"Die Windows-Mediensteuerung ist nicht verfügbar ({ex.Message}).");
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// The session Windows considers current; if there is none, a Spotify session, otherwise any session.
    /// </summary>
    private static GlobalSystemMediaTransportControlsSession? FindSession(GlobalSystemMediaTransportControlsSessionManager manager)
    {
        var current = manager.GetCurrentSession();
        if (current is not null)
        {
            return current;
        }

        var sessions = manager.GetSessions();
        return sessions.FirstOrDefault(s => s.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
            ?? sessions.FirstOrDefault();
    }

    private static string AppName(GlobalSystemMediaTransportControlsSession session)
    {
        var id = session.SourceAppUserModelId;
        return string.IsNullOrEmpty(id) ? "Medien-App" : Path.GetFileNameWithoutExtension(id);
    }
}
