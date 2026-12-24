using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Audio.Windows.Wasapi;

/// <summary>
/// Discovers Windows WASAPI render/capture endpoints via NAudio 3 <see cref="MMDeviceEnumerator"/>
/// and monitors USB hot-plug and default endpoint changes using <see cref="MMDeviceNotificationClient"/>.
/// Lazily initializes COM on an MTA thread and serializes all enumerator access for thread safety.
/// </summary>
public sealed class WasapiDeviceDiscoveryService : IDeviceDiscoveryService, IDisposable
{
    private const string DeviceAddedReason = "DeviceAdded";
    private const string DeviceRemovedReason = "DeviceRemoved";
    private const string UnknownDeviceId = "unknown";

    private static readonly string[] s_virtualNameHints =
    [
        "VB-Audio",
        "CABLE",
        "Virtual",
        "VoiceMeeter",
        "Steam Streaming",
        "OBS",
    ];

    private readonly ILogger<WasapiDeviceDiscoveryService> _logger;
    private readonly Lock _enumeratorGate = new();
    private MMDeviceEnumerator? _enumerator;
    private MMDeviceNotificationClient? _notificationClient;
    private bool _disposed;

    public WasapiDeviceDiscoveryService(ILogger<WasapiDeviceDiscoveryService> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public event EventHandler<IReadOnlyList<DiscoveredAudioDevice>>? DevicesChanged;

    public Task<IReadOnlyList<DiscoveredAudioDevice>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run<IReadOnlyList<DiscoveredAudioDevice>>(EnumerateDevicesSnapshot, cancellationToken);
    }

    public string? TryGetDefaultEndpointId(DataFlow dataFlow, Role role = Role.Multimedia)
    {
        lock (_enumeratorGate)
        {
            MMDeviceEnumerator? enumerator = EnsureInitializedLocked();
            if (enumerator is null)
            {
                return null;
            }

            try
            {
                using MMDevice device = enumerator.GetDefaultAudioEndpoint(dataFlow, role);
                return device.ID;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException)
            {
                return null;
            }
        }
    }

    public MMDevice? TryGetDeviceById(string hardwareDeviceId)
    {
        if (string.IsNullOrWhiteSpace(hardwareDeviceId))
        {
            return null;
        }

        lock (_enumeratorGate)
        {
            MMDeviceEnumerator? enumerator = EnsureInitializedLocked();
            if (enumerator is null)
            {
                return null;
            }

            try
            {
                return enumerator.GetDevice(hardwareDeviceId);
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
            {
                AudioLog.EndpointComWarning(_logger, hardwareDeviceId, ex.Message);
                return null;
            }
        }
    }

    public IReadOnlyList<DiscoveredAudioDevice> EnumerateDevicesSnapshot()
    {
        lock (_enumeratorGate)
        {
            MMDeviceEnumerator? enumerator = EnsureInitializedLocked();
            if (enumerator is null)
            {
                return [];
            }

            List<DiscoveredAudioDevice> discovered = [];
            CollectEndpointsLocked(enumerator, DataFlow.Render, isOutput: true, discovered);
            CollectEndpointsLocked(enumerator, DataFlow.Capture, isOutput: false, discovered);
            return discovered;
        }
    }

    public void Dispose()
    {
        lock (_enumeratorGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_notificationClient is not null)
            {
                _notificationClient.DeviceAdded -= OnDeviceAdded;
                _notificationClient.DeviceRemoved -= OnDeviceRemoved;
                _notificationClient.DeviceStateChanged -= OnDeviceStateChanged;
                _notificationClient.DefaultDeviceChanged -= OnDefaultDeviceChanged;
                _notificationClient.Dispose();
                _notificationClient = null;
            }

            _enumerator?.Dispose();
            _enumerator = null;
        }
    }

    private MMDeviceEnumerator? EnsureInitializedLocked()
    {
        if (_disposed)
        {
            return null;
        }

        if (_enumerator is not null)
        {
            return _enumerator;
        }

        MMDeviceEnumerator enumerator = new();
        MMDeviceNotificationClient notificationClient = enumerator.CreateNotificationClient(useSynchronizationContext: false);
        notificationClient.DeviceAdded += OnDeviceAdded;
        notificationClient.DeviceRemoved += OnDeviceRemoved;
        notificationClient.DeviceStateChanged += OnDeviceStateChanged;
        notificationClient.DefaultDeviceChanged += OnDefaultDeviceChanged;

        _enumerator = enumerator;
        _notificationClient = notificationClient;
        return _enumerator;
    }

    private void CollectEndpointsLocked(
        MMDeviceEnumerator enumerator,
        DataFlow dataFlow,
        bool isOutput,
        List<DiscoveredAudioDevice> target)
    {
        try
        {
            MMDeviceCollection collection = enumerator.EnumerateAudioEndPoints(
                dataFlow,
                DeviceState.Active | DeviceState.Unplugged);

            foreach (MMDevice device in collection)
            {
                using (device)
                {
                    DiscoveredAudioDevice? mapped = TryMapDevice(device, isOutput);
                    if (mapped is not null)
                    {
                        target.Add(mapped);
                    }
                }
            }
        }
        catch (COMException ex)
        {
            AudioLog.EndpointComWarning(_logger, dataFlow.ToString(), ex.Message);
        }
    }

    private DiscoveredAudioDevice? TryMapDevice(MMDevice device, bool isOutput)
    {
        try
        {
            string id = device.ID;
            string friendlyName = string.IsNullOrWhiteSpace(device.FriendlyName)
                ? id
                : device.FriendlyName.Trim();

            DeviceConnectionState connectionState = device.State == DeviceState.Active
                ? DeviceConnectionState.Connected
                : DeviceConnectionState.Disconnected;

            int sampleRate = AudioEngineSettings.DefaultSampleRateHz;
            int channels = isOutput
                ? AudioEngineSettings.StereoChannelCount
                : AudioEngineSettings.MonoChannelCount;

            if (connectionState == DeviceConnectionState.Connected)
            {
                try
                {
                    using AudioClient audioClient = device.CreateAudioClient();
                    NAudio.Wave.WaveFormat? mixFormat = audioClient.MixFormat;
                    if (mixFormat is not null)
                    {
                        sampleRate = mixFormat.SampleRate;
                        channels = mixFormat.Channels;
                    }
                }
                catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException)
                {
                    AudioLog.EndpointComWarning(_logger, id, ex.Message);
                }
            }

            AudioDriverKind driverKind = IsLikelyVirtualDevice(friendlyName)
                ? AudioDriverKind.Virtual
                : AudioDriverKind.WasapiShared;

            return new DiscoveredAudioDevice(
                id,
                friendlyName,
                isOutput,
                driverKind,
                channels,
                sampleRate,
                connectionState);
        }
        catch (COMException ex)
        {
            AudioLog.EndpointComWarning(_logger, UnknownDeviceId, ex.Message);
            return null;
        }
    }

    private static bool IsLikelyVirtualDevice(string friendlyName)
    {
        foreach (string hint in s_virtualNameHints)
        {
            if (friendlyName.Contains(hint, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void OnDeviceAdded(object? sender, DeviceNotificationEventArgs args)
    {
        AudioLog.HardwareNotification(_logger, DeviceAddedReason, args.DeviceId);
        RaiseDevicesChangedAsync();
    }

    private void OnDeviceRemoved(object? sender, DeviceNotificationEventArgs args)
    {
        AudioLog.HardwareNotification(_logger, DeviceRemovedReason, args.DeviceId);
        RaiseDevicesChangedAsync();
    }

    private void OnDeviceStateChanged(object? sender, DeviceStateChangedEventArgs args)
    {
        AudioLog.HardwareStateChanged(_logger, args.NewState, args.DeviceId);
        RaiseDevicesChangedAsync();
    }

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs args)
    {
        AudioLog.DefaultHardwareDeviceChanged(_logger, args.Flow, args.Role, args.DeviceId);
        RaiseDevicesChangedAsync();
    }

    private void RaiseDevicesChangedAsync()
    {
        if (_disposed)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            if (_disposed)
            {
                return;
            }

            IReadOnlyList<DiscoveredAudioDevice> snapshot = EnumerateDevicesSnapshot();
            DevicesChanged?.Invoke(this, snapshot);
        });
    }
}
