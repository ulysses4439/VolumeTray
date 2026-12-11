using System.Diagnostics;
using NAudio.CoreAudioApi;
using VolumeTray.Core;

namespace VolumeTray.Services;

/// <summary>Snapshot of the default playback device's master volume.</summary>
internal readonly record struct VolumeState(int Percent, bool Muted, string DeviceName);

/// <summary>
/// Controls the master volume of the current Windows default playback device (render endpoint)
/// through Windows Core Audio (IMMDeviceEnumerator / IAudioEndpointVolume, via NAudio).
/// </summary>
/// <remarks>
/// <para>The default device is resolved again before every operation, so a change of the default
/// device is picked up even if a notification was missed. The current volume is always read from
/// the device right before it is changed, so external changes are respected.</para>
/// <para>Volume changes never touch the mute state; it is changed only by <see cref="TryToggleMute"/>.</para>
/// <para>All public members must be called on the UI thread; events are raised on the UI thread.</para>
/// </remarks>
internal sealed class AudioService : IDisposable
{
    // The "default device" as chosen in Windows sound settings (console/multimedia role).
    private const DataFlow Flow = DataFlow.Render;
    private const Role DeviceRole = Role.Multimedia;

    private readonly SynchronizationContext? _uiContext;
    private MMDeviceEnumerator? _enumerator;
    private MMDeviceNotificationClient? _notifications;
    private MMDevice? _device;
    private string? _deviceId;
    private string _deviceName = string.Empty;
    private AudioEndpointVolume? _endpointVolume;
    private AudioEndpointVolumeNotificationDelegate? _volumeHandler;
    private bool _disposed;

    public AudioService()
    {
        _uiContext = SynchronizationContext.Current;
    }

    /// <summary>
    /// Raised on the UI thread when the volume, mute state or default device changed (also by other
    /// programs). <c>null</c> means that no playback device is currently available.
    /// </summary>
    public event EventHandler<VolumeState?>? StateChanged;

    /// <summary>Description of the last error, or <c>null</c> if the last access succeeded.</summary>
    public string? LastError { get; private set; }

    /// <summary>Reads the current volume of the default playback device.</summary>
    public bool TryGetState(out VolumeState state)
    {
        state = default;
        return TryAccess(endpoint =>
        {
            return new VolumeState(VolumeMath.ScalarToPercent(endpoint.MasterVolumeLevelScalar), endpoint.Mute, _deviceName);
        }, out state);
    }

    /// <summary>
    /// Changes the volume by <paramref name="deltaPercent"/> percentage points, clamped to 0–100.
    /// The current value is queried immediately before the change.
    /// </summary>
    public bool TryChangeVolume(int deltaPercent, out VolumeState state)
    {
        return TryAccess(endpoint =>
        {
            var current = VolumeMath.ScalarToPercent(endpoint.MasterVolumeLevelScalar);
            var target = VolumeMath.ApplyStep(current, deltaPercent);
            if (target != current)
            {
                endpoint.MasterVolumeLevelScalar = VolumeMath.PercentToScalar(target);
            }

            return new VolumeState(target, endpoint.Mute, _deviceName);
        }, out state);
    }

    /// <summary>
    /// Toggles the mute state of the default playback device (explicit user action only).
    /// The volume level itself is not changed.
    /// </summary>
    public bool TryToggleMute(out VolumeState state)
    {
        return TryAccess(endpoint =>
        {
            var muted = !endpoint.Mute;
            endpoint.Mute = muted;
            return new VolumeState(VolumeMath.ScalarToPercent(endpoint.MasterVolumeLevelScalar), muted, _deviceName);
        }, out state);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseAll();
    }

    private bool TryAccess(Func<AudioEndpointVolume, VolumeState> operation, out VolumeState state)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        state = default;

        try
        {
            var endpoint = AcquireEndpoint();
            if (endpoint is null)
            {
                LastError = "Es ist kein aktives Audio-Wiedergabegerät vorhanden.";
                return false;
            }

            state = operation(endpoint);
            LastError = null;
            return true;
        }
        catch (Exception ex)
        {
            // COM errors (device removed, audio service restarted, ...): drop everything and
            // start from scratch on the next call.
            Debug.WriteLine($"VolumeTray: audio access failed: {ex}");
            LastError = $"Auf das Audio-Wiedergabegerät konnte nicht zugegriffen werden ({ex.Message}).";
            ReleaseAll();
            return false;
        }
    }

    /// <summary>Returns the volume interface of the current default render device, or null if none exists.</summary>
    private AudioEndpointVolume? AcquireEndpoint()
    {
        EnsureEnumerator();

        if (!_enumerator!.TryGetDefaultAudioEndpoint(Flow, DeviceRole, out var device) || device is null)
        {
            ReleaseDevice();
            return null;
        }

        string id;
        try
        {
            id = device.ID;
        }
        catch
        {
            device.Dispose();
            throw;
        }

        if (_endpointVolume is not null && string.Equals(id, _deviceId, StringComparison.Ordinal))
        {
            device.Dispose(); // same device as before, keep the existing subscription
            return _endpointVolume;
        }

        ReleaseDevice();
        try
        {
            _device = device;
            _deviceId = id;
            _deviceName = TryGetFriendlyName(device);
            var endpoint = device.AudioEndpointVolume;

            // Captured per endpoint so that late notifications of a replaced device are ignored.
            _volumeHandler = data => OnVolumeNotification(endpoint, data);
            endpoint.OnVolumeNotification += _volumeHandler;
            _endpointVolume = endpoint;
            return endpoint;
        }
        catch
        {
            ReleaseDevice();
            throw;
        }
    }

    private void EnsureEnumerator()
    {
        if (_enumerator is not null)
        {
            return;
        }

        _enumerator = new MMDeviceEnumerator();
        try
        {
            // true: events are marshalled to the UI thread's SynchronizationContext.
            _notifications = _enumerator.CreateNotificationClient(true);
            _notifications.DefaultDeviceChanged += OnDefaultDeviceChanged;
            _notifications.DeviceStateChanged += OnDeviceTopologyChanged;
            _notifications.DeviceRemoved += OnDeviceTopologyChanged;
            _notifications.DeviceAdded += OnDeviceTopologyChanged;
        }
        catch (Exception ex)
        {
            // Notifications only improve tooltip freshness; volume control works without them.
            Debug.WriteLine($"VolumeTray: device notifications unavailable: {ex}");
            _notifications = null;
        }
    }

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e)
    {
        if (e.Flow == Flow && e.Role == DeviceRole)
        {
            RaiseCurrentState();
        }
    }

    private void OnDeviceTopologyChanged(object? sender, EventArgs e) => RaiseCurrentState();

    /// <summary>Called on a Core Audio worker thread; forwards to the UI thread.</summary>
    private void OnVolumeNotification(AudioEndpointVolume source, AudioVolumeNotificationData data)
    {
        var state = new VolumeState(VolumeMath.ScalarToPercent(data.MasterVolume), data.Muted, _deviceName);
        Post(() =>
        {
            if (!_disposed && ReferenceEquals(source, _endpointVolume))
            {
                StateChanged?.Invoke(this, state);
            }
        });
    }

    private void RaiseCurrentState()
    {
        if (_disposed)
        {
            return;
        }

        StateChanged?.Invoke(this, TryGetState(out var state) ? state : null);
    }

    private void Post(Action action)
    {
        if (_uiContext is null)
        {
            return; // without a UI context there is nobody to inform
        }

        _uiContext.Post(_ =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"VolumeTray: notification handler failed: {ex}");
            }
        }, null);
    }

    private static string TryGetFriendlyName(MMDevice device)
    {
        try
        {
            return device.FriendlyName;
        }
        catch
        {
            return string.Empty;
        }
    }

    private void ReleaseDevice()
    {
        if (_endpointVolume is not null && _volumeHandler is not null)
        {
            try { _endpointVolume.OnVolumeNotification -= _volumeHandler; } catch { /* already gone */ }
        }

        try { _device?.Dispose(); } catch (Exception ex) { Debug.WriteLine($"VolumeTray: device dispose failed: {ex}"); }

        _endpointVolume = null;
        _volumeHandler = null;
        _device = null;
        _deviceId = null;
        _deviceName = string.Empty;
    }

    private void ReleaseAll()
    {
        ReleaseDevice();

        if (_notifications is not null)
        {
            _notifications.DefaultDeviceChanged -= OnDefaultDeviceChanged;
            _notifications.DeviceStateChanged -= OnDeviceTopologyChanged;
            _notifications.DeviceRemoved -= OnDeviceTopologyChanged;
            _notifications.DeviceAdded -= OnDeviceTopologyChanged;
            try { _notifications.Dispose(); } catch (Exception ex) { Debug.WriteLine($"VolumeTray: notification dispose failed: {ex}"); }
            _notifications = null;
        }

        try { _enumerator?.Dispose(); } catch (Exception ex) { Debug.WriteLine($"VolumeTray: enumerator dispose failed: {ex}"); }
        _enumerator = null;
    }
}
