using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using SimpleAudio.Audio.Windows.Asio;
using SimpleAudio.Audio.Windows.Dsp;
using SimpleAudio.Audio.Windows.Metering;
using SimpleAudio.Audio.Windows.Wasapi;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.Audio.Windows.Clock;

/// <summary>
/// Real Windows 11 audio engine coordinator integrating WASAPI hardware discovery, per-app endpoint routing
/// (via Windows AudioPolicyConfig), Windows 11 per-process loopback multi-output mirroring, direct input
/// monitoring bridges, live CoreAudio metering, USB hot-plug recovery, and ASIO catalog visibility.
/// </summary>
public sealed class WindowsAudioEngineService : IAudioEngineService, IDisposable, IAsyncDisposable
{
    private const double SessionPollIntervalSeconds = 2.5;
    private const int InitialGateCount = 1;
    private const int MaxGateCount = 1;
    private const int EmptyCount = 0;
    private const int FirstSlotIndex = 0;
    private const int SecondSlotIndex = 1;
    private const int ThirdSlotIndex = 2;
    private const int IdleApplyFlag = 0;
    private const int BusyApplyFlag = 1;
    private const long ZeroDropoutCount = 0L;
    private const double ZeroClockDriftPercent = 0.0;
    private const double DefaultAppLatencyMs = 2.6;
    private const float PercentScale = 100.0f;
    private const float MinVolumeScalar = 0.0f;
    private const float MaxVolumeScalar = 1.0f;
    private const float VolumeWriteTolerance = 0.005f;

    private const string PhysicalInputIdPrefix = "in-";
    private const string MonitorBridgePrefix = "monitor:";
    private const string ProcessMirrorBridgePrefix = "procmirror:";
    private const string BridgeArrowSeparator = "->";
    private const string HeadphonesLabel = "Auriculares";
    private const string SpeakersLabel = "Altavoces";
    private const string VirtualLabel = "Virtual";
    private const string WasapiDriverLabel = "WASAPI";
    private const string SystemSoundsSubtitle = "Sonidos del sistema";
    private const string ApplicationSubtitle = "Aplicación";

    private static readonly TimeSpan s_sessionPollInterval = TimeSpan.FromSeconds(SessionPollIntervalSeconds);
    private static readonly string[] s_headphoneKeywords = ["Headphone", "Auricular", "Headset"];
    private static readonly string[] s_speakerKeywords = ["Speaker", "Altavoz", "Optical"];

    private readonly AudioRoutingStateStore _stateStore;
    private readonly WasapiDeviceDiscoveryService _deviceDiscovery;
    private readonly WasapiAudioSessionService _sessionService;
    private readonly WindowsPerAppAudioRouter _perAppRouter;
    private readonly EqualizerApoGainBoostAdapter _equalizerApo;
    private readonly WindowsAudioMeterFeed _meterFeed;
    private readonly ILogger<WindowsAudioEngineService> _logger;

    private readonly SemaphoreSlim _lifecycleGate = new(InitialGateCount, MaxGateCount);
    private readonly Lock _settingsGate = new();
    private readonly Lock _bridgesGate = new();
    private readonly Dictionary<string, WasapiAudioStreamBridge> _activeBridges = [];
    private readonly HashSet<string> _startingBridgeKeys = [];

    private AudioEngineSettings _settings = new();
    private EngineHealthState _health = EngineHealthState.Stopped;
    private RoutingSnapshot? _pendingHardwareSnapshot;
    private int _hardwareApplyInFlight;
    private volatile bool _suppressHardwareWriteback;
    private CancellationTokenSource? _pollCts;
    private Task? _pollTask;
    private bool _disposed;

    public WindowsAudioEngineService(
        AudioRoutingStateStore stateStore,
        WasapiDeviceDiscoveryService deviceDiscovery,
        WasapiAudioSessionService sessionService,
        WindowsPerAppAudioRouter perAppRouter,
        EqualizerApoGainBoostAdapter equalizerApo,
        WindowsAudioMeterFeed meterFeed,
        ILogger<WindowsAudioEngineService> logger)
    {
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(deviceDiscovery);
        ArgumentNullException.ThrowIfNull(sessionService);
        ArgumentNullException.ThrowIfNull(perAppRouter);
        ArgumentNullException.ThrowIfNull(equalizerApo);
        ArgumentNullException.ThrowIfNull(meterFeed);
        ArgumentNullException.ThrowIfNull(logger);

        _stateStore = stateStore;
        _deviceDiscovery = deviceDiscovery;
        _sessionService = sessionService;
        _perAppRouter = perAppRouter;
        _equalizerApo = equalizerApo;
        _meterFeed = meterFeed;
        _logger = logger;

        _stateStore.StateChanged += OnRoutingStateChanged;
        _deviceDiscovery.DevicesChanged += OnHardwareDevicesChanged;
    }

    public AudioEngineSettings CurrentSettings
    {
        get
        {
            lock (_settingsGate)
            {
                return _settings;
            }
        }
    }

    public event EventHandler<AudioEngineSettings>? SettingsChanged;
    public event EventHandler<AudioEngineTelemetry>? TelemetryChanged;

    public async Task<OperationResult> StartAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return OperationResult.Failure(AudioErrorCode.InvalidOperation, AudioErrorKeys.EngineDisposed);
            }

            IReadOnlyList<string> asioDrivers = AsioDriverCatalog.GetInstalledDriverNames();
            AudioLog.AsioDriversDetected(_logger, asioDrivers.Count);

            await RefreshDevicesAndSessionsCoreAsync(cancellationToken).ConfigureAwait(false);

            _meterFeed.SetEnabled(CurrentSettings.ShowLevelMeters);
            _meterFeed.Start();

            StartSessionPolling();
            await Task.Run(() => ApplySnapshotToHardware(_stateStore.CurrentSnapshot), cancellationToken).ConfigureAwait(false);

            _health = EngineHealthState.Running;
            RoutingSnapshot current = _stateStore.CurrentSnapshot;
            AudioLog.EngineStarted(_logger, current.Outputs.Count, current.Sources.Count);
            TelemetryChanged?.Invoke(this, GetTelemetry());

            return OperationResult.Success();
        }
        catch (COMException ex)
        {
            _health = EngineHealthState.Faulted;
            TelemetryChanged?.Invoke(this, GetTelemetry());
            return OperationResult.Failure(AudioErrorCode.EngineFault, AudioErrorKeys.AudioEngineStartFailed, ex.Message);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopSessionPollingAsync().ConfigureAwait(false);
            await _meterFeed.StopAsync().ConfigureAwait(false);
            DisposeAllBridges();
            _equalizerApo.ClearRules();

            _health = EngineHealthState.Stopped;
            AudioLog.EngineStopped(_logger);
            TelemetryChanged?.Invoke(this, GetTelemetry());
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task RefreshDevicesAndSessionsAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await RefreshDevicesAndSessionsCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public OperationResult SetMasterClock(OutputBusId outputId)
    {
        OperationResult result = _stateStore.SetMasterClock(outputId);
        if (result.IsSuccess)
        {
            SyncStreamBridges(_stateStore.CurrentSnapshot);
            TelemetryChanged?.Invoke(this, GetTelemetry());
        }

        return result;
    }

    public AudioEngineTelemetry GetTelemetry()
    {
        RoutingSnapshot snapshot = _stateStore.CurrentSnapshot;
        OutputBus? master = null;
        if (snapshot.MasterClockBusId.HasValue)
        {
            snapshot.TryGetOutput(snapshot.MasterClockBusId.Value, out master);
        }

        long totalDropouts = ZeroDropoutCount;
        lock (_bridgesGate)
        {
            foreach (WasapiAudioStreamBridge bridge in _activeBridges.Values)
            {
                totalDropouts += bridge.DropoutCount;
            }
        }

        AudioEngineSettings settings = CurrentSettings;
        return new AudioEngineTelemetry
        {
            Health = _health,
            MasterClockBusId = master?.Id,
            MasterClockDeviceName = master?.HardwareDeviceName,
            ActiveSampleRateHz = settings.SampleRateHz,
            ActiveBufferSizeSamples = settings.BufferSizeSamples,
            DropoutCount = totalDropouts,
            ClockDriftPercent = ZeroClockDriftPercent,
            IsEqualizerApoAvailable = _equalizerApo.IsAvailable,
            IsEqualizerApoWritable = _equalizerApo.IsWritable,
        };
    }

    public async Task<OperationResult> UpdateSettingsAsync(
        AudioEngineSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        OperationResult validation = settings.Validate();
        if (validation.IsFailure)
        {
            return validation;
        }

        bool bufferChanged;
        bool boostModeChanged;
        lock (_settingsGate)
        {
            bufferChanged = _settings.BufferSizeSamples != settings.BufferSizeSamples ||
                            _settings.SampleRateHz != settings.SampleRateHz;
            boostModeChanged = _settings.GainBoostMode != settings.GainBoostMode;
            _settings = settings;
        }

        _meterFeed.SetEnabled(settings.ShowLevelMeters);
        SettingsChanged?.Invoke(this, settings);

        if (bufferChanged && _health == EngineHealthState.Running)
        {
            await RestartEngineAsync(cancellationToken).ConfigureAwait(false);
            return OperationResult.Success();
        }

        if (boostModeChanged && _health == EngineHealthState.Running)
        {
            await Task.Run(() => ApplySnapshotToHardware(_stateStore.CurrentSnapshot), cancellationToken).ConfigureAwait(false);
        }

        TelemetryChanged?.Invoke(this, GetTelemetry());
        return OperationResult.Success();
    }

    public async Task<OperationResult> RestartEngineAsync(CancellationToken cancellationToken = default)
    {
        _health = EngineHealthState.Restarting;
        TelemetryChanged?.Invoke(this, GetTelemetry());

        await StopAsync(cancellationToken).ConfigureAwait(false);
        return await StartAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stateStore.StateChanged -= OnRoutingStateChanged;
        _deviceDiscovery.DevicesChanged -= OnHardwareDevicesChanged;

        _pollCts?.Cancel();
        _pollCts?.Dispose();
        DisposeAllBridges();
        _equalizerApo.Dispose();
        _meterFeed.Dispose();
        _perAppRouter.Dispose();
        _deviceDiscovery.Dispose();
        _lifecycleGate.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await StopAsync().ConfigureAwait(false);
        Dispose();
    }

    private async Task RefreshDevicesAndSessionsCoreAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<DiscoveredAudioDevice> devices =
            await _deviceDiscovery.GetDevicesAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DiscoveredAudioSession> sessions =
            await _sessionService.GetActiveSessionsAsync(cancellationToken).ConfigureAwait(false);

        string? defaultRenderId = await Task.Run(
            () => _deviceDiscovery.TryGetDefaultEndpointId(DataFlow.Render, Role.Multimedia),
            cancellationToken).ConfigureAwait(false);

        _suppressHardwareWriteback = true;
        try
        {
            await Task.Run(() =>
            {
                SyncOutputsFromHardware(devices, defaultRenderId);
                SyncPhysicalInputsFromHardware(devices);
                SyncApplicationSessions(sessions);
                _perAppRouter.PruneInactiveProcesses(_sessionService.GetAllTrackedProcessIds());
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _suppressHardwareWriteback = false;
        }

        TelemetryChanged?.Invoke(this, GetTelemetry());
    }

    /// <summary>
    /// Maps ONLY real installed Windows render endpoints to A1, A2, and B1 (no fabricated software-only bus):
    /// A1 = default/primary playback device, A2 = secondary physical device, B1 = installed virtual cable (e.g. VB-Cable)
    /// or 3rd real playback device when present.
    /// </summary>
    private void SyncOutputsFromHardware(
        IReadOnlyList<DiscoveredAudioDevice> devices,
        string? defaultRenderId)
    {
        List<DiscoveredAudioDevice> allConnectedOutputs = [.. devices
            .Where(static d => d.IsOutput && d.ConnectionState == DeviceConnectionState.Connected)
            .OrderByDescending(d => string.Equals(d.HardwareDeviceId, defaultRenderId, StringComparison.OrdinalIgnoreCase))];

        List<DiscoveredAudioDevice> physicalOutputs = [.. allConnectedOutputs
            .Where(static d => d.DriverKind != AudioDriverKind.Virtual)];
        List<DiscoveredAudioDevice> virtualOutputs = [.. allConnectedOutputs
            .Where(static d => d.DriverKind == AudioDriverKind.Virtual)];

        DiscoveredAudioDevice? deviceA1 = physicalOutputs.Count > FirstSlotIndex
            ? physicalOutputs[FirstSlotIndex]
            : allConnectedOutputs.FirstOrDefault();

        DiscoveredAudioDevice? deviceA2 = physicalOutputs.Count > SecondSlotIndex
            ? physicalOutputs[SecondSlotIndex]
            : null;

        DiscoveredAudioDevice? deviceB1 = virtualOutputs
            .FirstOrDefault(v => !string.Equals(v.HardwareDeviceId, deviceA1?.HardwareDeviceId, StringComparison.OrdinalIgnoreCase));

        if (deviceB1 is null && physicalOutputs.Count > ThirdSlotIndex)
        {
            deviceB1 = physicalOutputs[ThirdSlotIndex];
        }

        (OutputBusId BusId, DiscoveredAudioDevice? Device, string FallbackLabel)[] assignments =
        [
            (OutputBusId.A1, deviceA1, HeadphonesLabel),
            (OutputBusId.A2, deviceA2, SpeakersLabel),
            (OutputBusId.B1, deviceB1, VirtualLabel),
        ];

        double nominalLatency = CurrentSettings.NominalLatencyMilliseconds;
        RoutingSnapshot current = _stateStore.CurrentSnapshot;

        for (int index = FirstSlotIndex; index < assignments.Length; index++)
        {
            (OutputBusId busId, DiscoveredAudioDevice? matchedDevice, string fallbackLabel) = assignments[index];
            bool hasExisting = current.TryGetOutput(busId, out OutputBus? existing) && existing is not null;

            if (matchedDevice is not null)
            {
                (VolumeLevel hwVol, bool hwMuted) = ReadEndpointVolumeSafe(matchedDevice.HardwareDeviceId);
                bool matchesExistingHardware = hasExisting &&
                    string.Equals(existing!.HardwareDeviceId, matchedDevice.HardwareDeviceId, StringComparison.OrdinalIgnoreCase);

                OutputBus updated = new()
                {
                    Id = busId,
                    DisplayName = hasExisting && matchesExistingHardware
                        ? existing!.DisplayName
                        : ResolveFriendlyOutputLabel(matchedDevice.FriendlyName, fallbackLabel),
                    HardwareDeviceName = matchedDevice.FriendlyName,
                    HardwareDeviceId = matchedDevice.HardwareDeviceId,
                    Kind = matchedDevice.DriverKind == AudioDriverKind.Virtual
                        ? OutputBusKind.VirtualOutput
                        : OutputBusKind.PhysicalOutput,
                    DriverKind = matchedDevice.DriverKind,
                    ChannelCount = matchedDevice.ChannelCount,
                    LatencyMilliseconds = nominalLatency,
                    Volume = matchesExistingHardware ? existing!.Volume : hwVol,
                    GainBoost = hasExisting ? existing!.GainBoost : GainBoost.None,
                    IsMuted = matchesExistingHardware ? existing!.IsMuted : hwMuted,
                    IsSolo = hasExisting && existing!.IsSolo,
                    IsMasterClock = hasExisting ? existing!.IsMasterClock : index == FirstSlotIndex,
                    IsEnabled = !hasExisting || existing!.IsEnabled,
                    ConnectionState = DeviceConnectionState.Connected,
                };

                _stateStore.UpsertOutput(updated);
            }
            else if (hasExisting)
            {
                _stateStore.SetOutputConnectionState(busId, DeviceConnectionState.Disconnected);
            }
        }
    }

    private void SyncPhysicalInputsFromHardware(IReadOnlyList<DiscoveredAudioDevice> devices)
    {
        double nominalLatency = CurrentSettings.NominalLatencyMilliseconds;
        RoutingSnapshot current = _stateStore.CurrentSnapshot;
        HashSet<string> activeHardwareIds = new(StringComparer.OrdinalIgnoreCase);
        OutputBusId defaultInputTarget = current.TryGetOutput(OutputBusId.B1, out OutputBus? b1) && b1 is not null && b1.CanReceiveAudio
            ? OutputBusId.B1
            : OutputBusId.A1;

        foreach (DiscoveredAudioDevice device in devices)
        {
            if (device.IsOutput || device.ConnectionState != DeviceConnectionState.Connected)
            {
                continue;
            }

            activeHardwareIds.Add(device.HardwareDeviceId);
            SourceId sourceId = new($"{PhysicalInputIdPrefix}{device.HardwareDeviceId}");
            bool hasExisting = current.TryGetSource(sourceId, out AudioSource? existing) && existing is not null;
            (VolumeLevel hwVol, bool hwMuted) = ReadEndpointVolumeSafe(device.HardwareDeviceId);

            AudioSource input = new()
            {
                Id = sourceId,
                DisplayName = device.FriendlyName,
                Subtitle = device.DriverKind == AudioDriverKind.Virtual ? VirtualLabel : WasapiDriverLabel,
                Kind = AudioSourceKind.PhysicalInput,
                DriverKind = device.DriverKind,
                HardwareDeviceId = device.HardwareDeviceId,
                ChannelCount = device.ChannelCount,
                LatencyMilliseconds = nominalLatency,
                Volume = hasExisting ? existing!.Volume : hwVol,
                GainBoost = hasExisting ? existing!.GainBoost : GainBoost.None,
                IsMuted = hasExisting ? existing!.IsMuted : hwMuted,
                IsDirectMonitoringEnabled = hasExisting && existing!.IsDirectMonitoringEnabled,
                IsEnabled = !hasExisting || existing!.IsEnabled,
                ConnectionState = DeviceConnectionState.Connected,
            };

            _stateStore.UpsertSource(input, defaultRoutes: [defaultInputTarget]);
        }

        // Preserve routes for unplugged USB microphones while marking them Disconnected
        foreach (AudioSource existing in current.Sources)
        {
            if (existing.Kind == AudioSourceKind.PhysicalInput &&
                !string.IsNullOrWhiteSpace(existing.HardwareDeviceId) &&
                !activeHardwareIds.Contains(existing.HardwareDeviceId))
            {
                _stateStore.SetSourceConnectionState(existing.Id, DeviceConnectionState.Disconnected);
            }
        }
    }

    private void SyncApplicationSessions(IReadOnlyList<DiscoveredAudioSession> sessions)
    {
        RoutingSnapshot current = _stateStore.CurrentSnapshot;
        HashSet<SourceId> activeIds = new(sessions.Count);

        foreach (DiscoveredAudioSession session in sessions)
        {
            activeIds.Add(session.SourceId);
            bool hasExisting = current.TryGetSource(session.SourceId, out AudioSource? existing) && existing is not null;

            // Avoid redundant StateChanged notifications on periodic polls when metadata is unchanged.
            if (hasExisting &&
                string.Equals(existing!.DisplayName, session.DisplayName, StringComparison.Ordinal) &&
                existing.ConnectionState == DeviceConnectionState.Connected)
            {
                continue;
            }

            OutputBusId initialBus = ResolveBusForHardwareDevice(current, session.RenderDeviceId);

            AudioSource appSource = new()
            {
                Id = session.SourceId,
                DisplayName = session.DisplayName,
                Subtitle = session.SourceId == WasapiAudioSessionService.SystemSoundsSourceId
                    ? SystemSoundsSubtitle
                    : ApplicationSubtitle,
                Kind = AudioSourceKind.Application,
                DriverKind = AudioDriverKind.Virtual,
                ProcessName = session.ProcessName,
                ChannelCount = AudioEngineSettings.StereoChannelCount,
                LatencyMilliseconds = DefaultAppLatencyMs,
                Volume = hasExisting ? existing!.Volume : session.Volume,
                GainBoost = hasExisting ? existing!.GainBoost : GainBoost.None,
                IsMuted = hasExisting ? existing!.IsMuted : session.IsMuted,
                IsEnabled = !hasExisting || existing!.IsEnabled,
                ConnectionState = DeviceConnectionState.Connected,
            };

            _stateStore.UpsertSource(appSource, defaultRoutes: [initialBus]);
        }

        // Remove expired per-application sessions (keep System Sounds pinned)
        foreach (AudioSource existing in current.Sources)
        {
            if (existing.Kind == AudioSourceKind.Application &&
                existing.Id != WasapiAudioSessionService.SystemSoundsSourceId &&
                !activeIds.Contains(existing.Id))
            {
                _stateStore.RemoveSource(existing.Id);
            }
        }
    }

    private void OnRoutingStateChanged(object? sender, RoutingSnapshot snapshot)
    {
        if (_disposed || _suppressHardwareWriteback || _health != EngineHealthState.Running)
        {
            return;
        }

        // Coalesce rapid UI slider drags so only the latest snapshot is pushed to CoreAudio COM endpoints.
        Volatile.Write(ref _pendingHardwareSnapshot, snapshot);
        if (Interlocked.CompareExchange(ref _hardwareApplyInFlight, BusyApplyFlag, IdleApplyFlag) != IdleApplyFlag)
        {
            return;
        }

        _ = Task.Run(DrainHardwareApplyQueue);
    }

    private void DrainHardwareApplyQueue()
    {
        try
        {
            while (!_disposed)
            {
                RoutingSnapshot? next = Interlocked.Exchange(ref _pendingHardwareSnapshot, null);
                if (next is null)
                {
                    break;
                }

                try
                {
                    ApplySnapshotToHardware(next);
                }
                catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException or ArgumentException)
                {
                    AudioLog.EndpointComWarning(_logger, WasapiDriverLabel, ex.Message);
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _hardwareApplyInFlight, IdleApplyFlag);

            // Re-check for a snapshot published right before releasing the in-flight gate.
            if (!_disposed &&
                Volatile.Read(ref _pendingHardwareSnapshot) is not null &&
                Interlocked.CompareExchange(ref _hardwareApplyInFlight, BusyApplyFlag, IdleApplyFlag) == IdleApplyFlag)
            {
                _ = Task.Run(DrainHardwareApplyQueue);
            }
        }
    }

    private void OnHardwareDevicesChanged(object? sender, IReadOnlyList<DiscoveredAudioDevice> devices)
    {
        if (_disposed || !CurrentSettings.AutoReconnectUsb)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await RefreshDevicesAndSessionsAsync().ConfigureAwait(false);
                ApplySnapshotToHardware(_stateStore.CurrentSnapshot);
            }
            catch (ObjectDisposedException)
            {
                // Shutdown race.
            }
        });
    }

    private void ApplySnapshotToHardware(RoutingSnapshot snapshot)
    {
        GainBoostBackendMode boostMode = CurrentSettings.GainBoostMode;
        bool allowApo = boostMode != GainBoostBackendMode.DspOnly;
        bool allowDsp = boostMode != GainBoostBackendMode.EqualizerApoOnly;
        EqualizerApoApplyResult apoResult = _equalizerApo.ApplyBoostRules(snapshot, allowApo);

        // 1. Apply output endpoint master volume & effective mute (honoring Solo and Global Mute)
        foreach (OutputBus output in snapshot.Outputs)
        {
            if (string.IsNullOrWhiteSpace(output.HardwareDeviceId) || !output.CanReceiveAudio)
            {
                continue;
            }

            bool effectivelyMuted = snapshot.IsOutputEffectivelyMuted(output.Id);
            bool apoAppliedForOutput = apoResult.IsOutputApplied(output.Id);
            WriteEndpointVolumeSafe(
                output.HardwareDeviceId,
                output.Volume,
                output.GainBoost,
                effectivelyMuted,
                allowDsp && !apoAppliedForOutput);
        }

        // 2. Apply physical input volume/mute & real per-application output routing + session volume/mute
        foreach (AudioSource source in snapshot.Sources)
        {
            float scalar = source.Volume.Percent / PercentScale;

            if (source.Kind == AudioSourceKind.PhysicalInput && !string.IsNullOrWhiteSpace(source.HardwareDeviceId))
            {
                bool effectivelyMuted = snapshot.IsSourceEffectivelyMuted(source.Id);
                bool apoAppliedForSource = apoResult.IsSourceApplied(source.Id);
                WriteEndpointVolumeSafe(
                    source.HardwareDeviceId,
                    source.Volume,
                    source.GainBoost,
                    effectivelyMuted,
                    allowDsp && !apoAppliedForSource);
                continue;
            }

            if (source.Kind == AudioSourceKind.Application)
            {
                List<OutputBus> routedConnectedOutputs = GetRoutedConnectedOutputs(snapshot, source.Id);
                bool hasNoDestination = routedConnectedOutputs.Count == EmptyCount;
                bool effectivelyMuted = snapshot.IsSourceEffectivelyMuted(source.Id) || hasNoDestination;

                // Route the application natively in Windows 11 to its primary selected output endpoint.
                if (!hasNoDestination && source.Id != WasapiAudioSessionService.SystemSoundsSourceId)
                {
                    OutputBus primaryTarget = SelectPrimaryOutput(routedConnectedOutputs);
                    if (!string.IsNullOrWhiteSpace(primaryTarget.HardwareDeviceId))
                    {
                        IReadOnlyList<uint> pids = _sessionService.GetProcessIdsForSource(source.Id);
                        foreach (uint pid in pids)
                        {
                            _perAppRouter.SetProcessOutputEndpoint(pid, primaryTarget.HardwareDeviceId);
                        }
                    }
                }

                _sessionService.ApplySessionVolumeAndMute(source.Id, scalar, effectivelyMuted);
            }
        }

        // 3. Synchronize direct-monitoring bridges & Windows 11 per-process loopback multi-output mirrors
        SyncStreamBridges(snapshot, allowDsp, apoResult);
    }

    private void SyncStreamBridges(
        RoutingSnapshot snapshot,
        bool allowDsp = true,
        EqualizerApoApplyResult? apoResult = null)
    {
        if (_disposed)
        {
            return;
        }

        apoResult ??= EqualizerApoApplyResult.None;

        HashSet<string> desiredKeys = [];
        int bufferSamples = CurrentSettings.BufferSizeSamples;

        // A) Direct input monitoring bridges (Microphone / Line-in -> every connected routed output, or master output)
        foreach (AudioSource source in snapshot.Sources)
        {
            if (source.Kind != AudioSourceKind.PhysicalInput ||
                !source.IsDirectMonitoringEnabled ||
                !source.CanEmitAudio ||
                string.IsNullOrWhiteSpace(source.HardwareDeviceId))
            {
                continue;
            }

            List<OutputBus> targets = GetRoutedConnectedOutputs(snapshot, source.Id);
            if (targets.Count == EmptyCount &&
                snapshot.MasterClockBusId.HasValue &&
                snapshot.TryGetOutput(snapshot.MasterClockBusId.Value, out OutputBus? master) &&
                master is not null &&
                master.CanReceiveAudio &&
                !string.IsNullOrWhiteSpace(master.HardwareDeviceId))
            {
                targets.Add(master);
            }

            foreach (OutputBus target in targets)
            {
                if (string.IsNullOrWhiteSpace(target.HardwareDeviceId))
                {
                    continue;
                }

                string key = $"{MonitorBridgePrefix}{source.HardwareDeviceId}{BridgeArrowSeparator}{target.HardwareDeviceId}";
                desiredKeys.Add(key);

                float gain;
                if (snapshot.IsSourceEffectivelyMuted(source.Id) || snapshot.IsOutputEffectivelyMuted(target.Id))
                {
                    gain = VolumeLevel.SilentLinearGain;
                }
                else
                {
                    bool apoAppliedForSource = apoResult.IsSourceApplied(source.Id);
                    bool apoAppliedForTarget = apoResult.IsOutputApplied(target.Id);
                    float sourceGain = allowDsp && !apoAppliedForSource
                        ? ChannelGainMath.ComputeEffectiveLinearGain(source.Volume, source.GainBoost)
                        : source.Volume.LinearGain;
                    float targetGain = allowDsp && !apoAppliedForTarget
                        ? ChannelGainMath.ComputeEffectiveLinearGain(target.Volume, target.GainBoost)
                        : target.Volume.LinearGain;
                    gain = sourceGain * targetGain;
                }

                EnsureDeviceBridge(key, source.HardwareDeviceId, target.HardwareDeviceId, useLoopback: false, bufferSamples, gain);
            }
        }

        // B) Windows 11 per-process loopback mirroring when an app is routed to 2+ outputs simultaneously (e.g. A1 + A2)
        foreach (AudioSource source in snapshot.Sources)
        {
            if (source.Kind != AudioSourceKind.Application ||
                source.Id == WasapiAudioSessionService.SystemSoundsSourceId ||
                snapshot.IsSourceEffectivelyMuted(source.Id))
            {
                continue;
            }

            List<OutputBus> routedOutputs = GetRoutedConnectedOutputs(snapshot, source.Id);
            if (routedOutputs.Count <= SecondSlotIndex)
            {
                continue;
            }

            IReadOnlyList<uint> pids = _sessionService.GetProcessIdsForSource(source.Id);
            if (pids.Count == EmptyCount)
            {
                continue;
            }

            uint primaryPid = pids[FirstSlotIndex];
            OutputBus primaryTarget = SelectPrimaryOutput(routedOutputs);

            foreach (OutputBus secondaryTarget in routedOutputs)
            {
                if (secondaryTarget.Id == primaryTarget.Id ||
                    string.IsNullOrWhiteSpace(secondaryTarget.HardwareDeviceId))
                {
                    continue;
                }

                string key = $"{ProcessMirrorBridgePrefix}{primaryPid}{BridgeArrowSeparator}{secondaryTarget.HardwareDeviceId}";
                desiredKeys.Add(key);

                float gain;
                if (snapshot.IsOutputEffectivelyMuted(secondaryTarget.Id))
                {
                    gain = VolumeLevel.SilentLinearGain;
                }
                else
                {
                    bool apoAppliedForSource = apoResult.IsSourceApplied(source.Id);
                    bool apoAppliedForTarget = apoResult.IsOutputApplied(secondaryTarget.Id);
                    float sourceBoost = allowDsp && !apoAppliedForSource
                        ? source.GainBoost.LinearMultiplier
                        : GainBoost.UnityLinearGain;
                    float targetGain = allowDsp && !apoAppliedForTarget
                        ? ChannelGainMath.ComputeEffectiveLinearGain(secondaryTarget.Volume, secondaryTarget.GainBoost)
                        : secondaryTarget.Volume.LinearGain;
                    gain = sourceBoost * targetGain;
                }

                EnsureProcessLoopbackBridge(key, primaryPid, secondaryTarget.HardwareDeviceId, bufferSamples, gain);
            }
        }

        lock (_bridgesGate)
        {
            List<string> stale = [.. _activeBridges.Keys.Where(k => !desiredKeys.Contains(k))];
            foreach (string key in stale)
            {
                _activeBridges[key].Dispose();
                _activeBridges.Remove(key);
            }
        }
    }

    private void EnsureDeviceBridge(
        string key,
        string sourceDeviceId,
        string targetDeviceId,
        bool useLoopback,
        int bufferSamples,
        float gain)
    {
        lock (_bridgesGate)
        {
            if (_activeBridges.TryGetValue(key, out WasapiAudioStreamBridge? existing))
            {
                existing.SetGain(gain);
                return;
            }
        }

        MMDevice? sourceDevice = _deviceDiscovery.TryGetDeviceById(sourceDeviceId);
        MMDevice? targetDevice = _deviceDiscovery.TryGetDeviceById(targetDeviceId);
        if (sourceDevice is null || targetDevice is null)
        {
            sourceDevice?.Dispose();
            targetDevice?.Dispose();
            return;
        }

        WasapiAudioStreamBridge? created = WasapiAudioStreamBridge.TryStart(
            key,
            sourceDevice,
            targetDevice,
            useLoopback,
            bufferSamples,
            gain,
            _logger);

        if (created is null)
        {
            return;
        }

        lock (_bridgesGate)
        {
            if (_disposed || _activeBridges.ContainsKey(key))
            {
                created.Dispose();
                return;
            }

            _activeBridges[key] = created;
        }
    }

    private void EnsureProcessLoopbackBridge(
        string key,
        uint processId,
        string targetDeviceId,
        int bufferSamples,
        float gain)
    {
        lock (_bridgesGate)
        {
            if (_activeBridges.TryGetValue(key, out WasapiAudioStreamBridge? existing))
            {
                existing.SetGain(gain);
                return;
            }

            if (!_startingBridgeKeys.Add(key))
            {
                return;
            }
        }

        _ = Task.Run(async () =>
        {
            try
            {
                MMDevice? targetDevice = _deviceDiscovery.TryGetDeviceById(targetDeviceId);
                if (targetDevice is null)
                {
                    return;
                }

                WasapiAudioStreamBridge? created = await WasapiAudioStreamBridge.TryStartProcessLoopbackAsync(
                    key,
                    processId,
                    targetDevice,
                    bufferSamples,
                    gain,
                    _logger).ConfigureAwait(false);

                if (created is null)
                {
                    return;
                }

                lock (_bridgesGate)
                {
                    if (_disposed || _activeBridges.ContainsKey(key))
                    {
                        created.Dispose();
                        return;
                    }

                    _activeBridges[key] = created;
                }
            }
            finally
            {
                lock (_bridgesGate)
                {
                    _startingBridgeKeys.Remove(key);
                }
            }
        });
    }

    private void DisposeAllBridges()
    {
        lock (_bridgesGate)
        {
            foreach (WasapiAudioStreamBridge bridge in _activeBridges.Values)
            {
                bridge.Dispose();
            }

            _activeBridges.Clear();
            _startingBridgeKeys.Clear();
        }
    }

    private (VolumeLevel Volume, bool IsMuted) ReadEndpointVolumeSafe(string hardwareDeviceId)
    {
        using MMDevice? device = _deviceDiscovery.TryGetDeviceById(hardwareDeviceId);
        if (device is null)
        {
            return (VolumeLevel.Full, false);
        }

        try
        {
            float scalar = device.AudioEndpointVolume.MasterVolumeLevelScalar;
            bool muted = device.AudioEndpointVolume.Mute;
            return (VolumeLevel.FromPercent((int)MathF.Round(scalar * PercentScale)), muted);
        }
        catch (Exception ex) when (ex is COMException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            AudioLog.EndpointComWarning(_logger, hardwareDeviceId, ex.Message);
            return (VolumeLevel.Full, false);
        }
    }

    private void WriteEndpointVolumeSafe(
        string hardwareDeviceId,
        VolumeLevel volume,
        GainBoost gainBoost,
        bool isMuted,
        bool allowHardwareDbBoost)
    {
        using MMDevice? device = _deviceDiscovery.TryGetDeviceById(hardwareDeviceId);
        if (device is null)
        {
            return;
        }

        try
        {
            AudioEndpointVolume endpointVolume = device.AudioEndpointVolume;
            float maxHardwareDb = endpointVolume.VolumeRange.MaxDecibels;

            if (allowHardwareDbBoost &&
                volume.Percent == VolumeLevel.MaxPercent &&
                gainBoost.IsActive &&
                maxHardwareDb > VolumeLevel.UnityGainDecibels)
            {
                float targetDb = MathF.Min(maxHardwareDb, gainBoost.Decibels);
                if (MathF.Abs(endpointVolume.MasterVolumeLevel - targetDb) > VolumeWriteTolerance)
                {
                    endpointVolume.MasterVolumeLevel = targetDb;
                }
            }
            else
            {
                float clamped = Math.Clamp(volume.Percent / PercentScale, MinVolumeScalar, MaxVolumeScalar);
                if (MathF.Abs(endpointVolume.MasterVolumeLevelScalar - clamped) > VolumeWriteTolerance)
                {
                    endpointVolume.MasterVolumeLevelScalar = clamped;
                }
            }

            if (endpointVolume.Mute != isMuted)
            {
                endpointVolume.Mute = isMuted;
            }
        }
        catch (Exception ex) when (ex is COMException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            AudioLog.EndpointComWarning(_logger, hardwareDeviceId, ex.Message);
        }
    }

    private void StartSessionPolling()
    {
        if (_pollTask is not null)
        {
            return;
        }

        _pollCts = new CancellationTokenSource();
        _pollTask = Task.Run(() => SessionPollLoopAsync(_pollCts.Token));
    }

    private async Task StopSessionPollingAsync()
    {
        if (_pollCts is null)
        {
            return;
        }

        await _pollCts.CancelAsync().ConfigureAwait(false);
        if (_pollTask is not null)
        {
            try
            {
                await _pollTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown.
            }
        }

        _pollCts.Dispose();
        _pollCts = null;
        _pollTask = null;
    }

    private async Task SessionPollLoopAsync(CancellationToken cancellationToken)
    {
        using PeriodicTimer timer = new(s_sessionPollInterval);
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            IReadOnlyList<DiscoveredAudioSession> sessions = _sessionService.ScanSessions();
            _suppressHardwareWriteback = true;
            try
            {
                SyncApplicationSessions(sessions);
                _perAppRouter.PruneInactiveProcesses(_sessionService.GetAllTrackedProcessIds());
            }
            finally
            {
                _suppressHardwareWriteback = false;
            }
        }
    }

    private static List<OutputBus> GetRoutedConnectedOutputs(RoutingSnapshot snapshot, SourceId sourceId)
    {
        IReadOnlySet<OutputBusId> routedIds = snapshot.GetOutputsForSource(sourceId);
        List<OutputBus> connected = [];
        foreach (OutputBus output in snapshot.Outputs)
        {
            if (routedIds.Contains(output.Id) &&
                output.CanReceiveAudio &&
                !string.IsNullOrWhiteSpace(output.HardwareDeviceId))
            {
                connected.Add(output);
            }
        }

        return connected;
    }

    private static OutputBus SelectPrimaryOutput(List<OutputBus> routedOutputs)
    {
        foreach (OutputBus output in routedOutputs)
        {
            if (output.Id == OutputBusId.A1)
            {
                return output;
            }
        }

        return routedOutputs[FirstSlotIndex];
    }

    private static OutputBusId ResolveBusForHardwareDevice(RoutingSnapshot snapshot, string? renderDeviceId)
    {
        if (!string.IsNullOrWhiteSpace(renderDeviceId))
        {
            foreach (OutputBus output in snapshot.Outputs)
            {
                if (string.Equals(output.HardwareDeviceId, renderDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    return output.Id;
                }
            }
        }

        return snapshot.Outputs.Count > EmptyCount
            ? snapshot.Outputs[FirstSlotIndex].Id
            : OutputBusId.A1;
    }

    private static string ResolveFriendlyOutputLabel(string hardwareName, string fallback)
    {
        foreach (string keyword in s_headphoneKeywords)
        {
            if (hardwareName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return HeadphonesLabel;
            }
        }

        foreach (string keyword in s_speakerKeywords)
        {
            if (hardwareName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return SpeakersLabel;
            }
        }

        return fallback;
    }
}
