using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Audio.Windows.Wasapi;

/// <summary>
/// Discovers active per-application Windows CoreAudio sessions, tracks all active process IDs per app,
/// records the real render endpoint each session plays on, and applies volume/mute changes and peak queries.
/// </summary>
public sealed class WasapiAudioSessionService : IAudioSessionService
{
    private const string SystemSoundsIdValue = "app-system";
    private const string SystemSoundsDisplayName = "Sistema";
    private const string SystemSoundsProcessName = "System";
    private const string ProcessSourceIdPrefix = "app-";
    private const float MinVolumeScalar = 0.0f;
    private const float MaxVolumeScalar = 1.0f;
    private const float VolumeWriteTolerance = 0.005f;
    private const float PercentScale = 100.0f;
    private const uint InvalidProcessId = 0U;
    private const int SystemSoundsProcessId = 0;
    private const int StartIndex = 0;
    private const int LeftChannelIndex = 0;
    private const int RightChannelIndex = 1;
    private const char IndirectResourcePrefix = '@';
    private const char UnderscoreChar = '_';
    private const char SpaceChar = ' ';

    public static readonly SourceId SystemSoundsSourceId = new(SystemSoundsIdValue);

    private readonly WasapiDeviceDiscoveryService _deviceDiscovery;
    private readonly ILogger<WasapiAudioSessionService> _logger;
    private readonly Lock _sessionGate = new();
    private readonly Lock _lastSessionsGate = new();
    private Dictionary<SourceId, IReadOnlyList<uint>> _pidsBySource = [];
    private HashSet<SourceId> _lastSessionIds = [];

    public WasapiAudioSessionService(
        WasapiDeviceDiscoveryService deviceDiscovery,
        ILogger<WasapiAudioSessionService> logger)
    {
        ArgumentNullException.ThrowIfNull(deviceDiscovery);
        ArgumentNullException.ThrowIfNull(logger);
        _deviceDiscovery = deviceDiscovery;
        _logger = logger;
    }

    public event EventHandler<IReadOnlyList<DiscoveredAudioSession>>? SessionsChanged;

    public Task<IReadOnlyList<DiscoveredAudioSession>> GetActiveSessionsAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run<IReadOnlyList<DiscoveredAudioSession>>(() => ScanSessions(notifyAlways: true), cancellationToken);
    }

    /// <summary>
    /// Returns all currently active Windows process IDs associated with the given application source.
    /// </summary>
    public IReadOnlyList<uint> GetProcessIdsForSource(SourceId sourceId)
    {
        lock (_lastSessionsGate)
        {
            return _pidsBySource.TryGetValue(sourceId, out IReadOnlyList<uint>? pids) ? pids : [];
        }
    }

    public IReadOnlySet<uint> GetAllTrackedProcessIds()
    {
        lock (_lastSessionsGate)
        {
            HashSet<uint> all = [];
            foreach (IReadOnlyList<uint> list in _pidsBySource.Values)
            {
                foreach (uint pid in list)
                {
                    all.Add(pid);
                }
            }

            return all;
        }
    }

    public IReadOnlyList<DiscoveredAudioSession> ScanSessions(bool notifyAlways = false)
    {
        Dictionary<SourceId, DiscoveredAudioSession> grouped = [];
        Dictionary<SourceId, HashSet<uint>> pidCollector = [];

        lock (_sessionGate)
        {
            foreach (string deviceId in GetActiveRenderDeviceIds())
            {
                using MMDevice? device = _deviceDiscovery.TryGetDeviceById(deviceId);
                if (device is null)
                {
                    continue;
                }

                try
                {
                    AudioSessionManager manager = device.AudioSessionManager;
                    manager.RefreshSessions();
                    SessionCollection sessions = manager.Sessions;

                    for (int index = StartIndex; index < sessions.Count; index++)
                    {
                        AudioSessionControl session = sessions[index];
                        if (session.State == AudioSessionState.AudioSessionStateExpired)
                        {
                            continue;
                        }

                        DiscoveredAudioSession? mapped = TryMapSession(session, deviceId);
                        if (mapped is null)
                        {
                            continue;
                        }

                        if (!grouped.ContainsKey(mapped.SourceId))
                        {
                            grouped[mapped.SourceId] = mapped;
                        }

                        if (mapped.ProcessId > SystemSoundsProcessId)
                        {
                            if (!pidCollector.TryGetValue(mapped.SourceId, out HashSet<uint>? pidSet))
                            {
                                pidSet = [];
                                pidCollector[mapped.SourceId] = pidSet;
                            }

                            pidSet.Add((uint)mapped.ProcessId);
                        }
                    }
                }
                catch (COMException ex)
                {
                    AudioLog.EndpointComWarning(_logger, deviceId, ex.Message);
                }
                catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException)
                {
                    AudioLog.EndpointComWarning(_logger, deviceId, ex.Message);
                }
            }
        }

        Dictionary<SourceId, IReadOnlyList<uint>> pidSnapshot = new(pidCollector.Count);
        foreach (KeyValuePair<SourceId, HashSet<uint>> entry in pidCollector)
        {
            pidSnapshot[entry.Key] = [.. entry.Value];
        }

        List<DiscoveredAudioSession> result = [.. grouped.Values];
        bool changed = false;
        lock (_lastSessionsGate)
        {
            _pidsBySource = pidSnapshot;
            HashSet<SourceId> currentIds = [.. grouped.Keys];
            if (!currentIds.SetEquals(_lastSessionIds))
            {
                _lastSessionIds = currentIds;
                changed = true;
            }
        }

        if (notifyAlways || changed)
        {
            SessionsChanged?.Invoke(this, result);
        }

        return result;
    }

    /// <summary>
    /// Applies volume and mute state to all Windows audio sessions matching the given source.
    /// </summary>
    public void ApplySessionVolumeAndMute(SourceId sourceId, float scalarVolume, bool isMuted)
    {
        float clampedVolume = Math.Clamp(scalarVolume, MinVolumeScalar, MaxVolumeScalar);

        lock (_sessionGate)
        {
            foreach (string deviceId in GetActiveRenderDeviceIds())
            {
                using MMDevice? device = _deviceDiscovery.TryGetDeviceById(deviceId);
                if (device is null)
                {
                    continue;
                }

                try
                {
                    AudioSessionManager manager = device.AudioSessionManager;
                    manager.RefreshSessions();
                    SessionCollection sessions = manager.Sessions;

                    for (int index = StartIndex; index < sessions.Count; index++)
                    {
                        AudioSessionControl session = sessions[index];
                        if (session.State == AudioSessionState.AudioSessionStateExpired)
                        {
                            continue;
                        }

                        if (!MatchesSourceId(session, sourceId))
                        {
                            continue;
                        }

                        try
                        {
                            SimpleAudioVolume simpleVolume = session.SimpleAudioVolume;
                            if (MathF.Abs(simpleVolume.Volume - clampedVolume) > VolumeWriteTolerance)
                            {
                                simpleVolume.Volume = clampedVolume;
                            }

                            if (simpleVolume.Mute != isMuted)
                            {
                                simpleVolume.Mute = isMuted;
                            }
                        }
                        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException or ArgumentException)
                        {
                            AudioLog.EndpointComWarning(_logger, deviceId, ex.Message);
                        }
                        catch (COMException ex)
                        {
                            AudioLog.EndpointComWarning(_logger, deviceId, ex.Message);
                        }
                    }
                }
                catch (COMException ex)
                {
                    AudioLog.EndpointComWarning(_logger, deviceId, ex.Message);
                }
                catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException)
                {
                    AudioLog.EndpointComWarning(_logger, deviceId, ex.Message);
                }
            }
        }
    }

    /// <summary>
    /// Samples live stereo peak levels across all active application audio sessions.
    /// </summary>
    public Dictionary<SourceId, MeterReading> SampleSessionPeaks()
    {
        Dictionary<SourceId, (float Left, float Right)> maxPeaks = [];

        lock (_sessionGate)
        {
            foreach (string deviceId in GetActiveRenderDeviceIds())
            {
                using MMDevice? device = _deviceDiscovery.TryGetDeviceById(deviceId);
                if (device is null)
                {
                    continue;
                }

                try
                {
                    AudioSessionManager manager = device.AudioSessionManager;
                    manager.RefreshSessions();
                    SessionCollection sessions = manager.Sessions;

                    for (int index = StartIndex; index < sessions.Count; index++)
                    {
                        AudioSessionControl session = sessions[index];
                        if (session.State != AudioSessionState.AudioSessionStateActive)
                        {
                            continue;
                        }

                        SourceId? sourceId = TryResolveSourceId(session);
                        if (!sourceId.HasValue)
                        {
                            continue;
                        }

                        try
                        {
                            AudioMeterInformation meter = session.AudioMeterInformation;
                            float peakLeft;
                            float peakRight;
                            if (meter.PeakValues.Count >= AudioEngineSettings.StereoChannelCount)
                            {
                                peakLeft = meter.PeakValues[LeftChannelIndex];
                                peakRight = meter.PeakValues[RightChannelIndex];
                            }
                            else
                            {
                                float master = meter.MasterPeakValue;
                                peakLeft = master;
                                peakRight = master;
                            }

                            if (!maxPeaks.TryGetValue(sourceId.Value, out (float Left, float Right) current))
                            {
                                maxPeaks[sourceId.Value] = (peakLeft, peakRight);
                            }
                            else
                            {
                                maxPeaks[sourceId.Value] = (
                                    MathF.Max(current.Left, peakLeft),
                                    MathF.Max(current.Right, peakRight));
                            }
                        }
                        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException or COMException)
                        {
                            // Session expired or does not expose IAudioMeterInformation.
                        }
                    }
                }
                catch (Exception ex) when (ex is COMException or NotSupportedException or InvalidOperationException)
                {
                    // Device disconnected or has no session manager mid-sample.
                }
            }
        }

        Dictionary<SourceId, MeterReading> readings = new(maxPeaks.Count);
        foreach (KeyValuePair<SourceId, (float Left, float Right)> entry in maxPeaks)
        {
            readings[entry.Key] = new MeterReading(entry.Value.Left, entry.Value.Right);
        }

        return readings;
    }

    private List<string> GetActiveRenderDeviceIds()
    {
        List<string> ids = [];
        string? defaultId = _deviceDiscovery.TryGetDefaultEndpointId(DataFlow.Render, Role.Multimedia);
        if (!string.IsNullOrWhiteSpace(defaultId))
        {
            ids.Add(defaultId);
        }

        foreach (DiscoveredAudioDevice device in _deviceDiscovery.EnumerateDevicesSnapshot())
        {
            if (device.IsOutput &&
                device.ConnectionState == DeviceConnectionState.Connected &&
                !ids.Contains(device.HardwareDeviceId, StringComparer.OrdinalIgnoreCase))
            {
                ids.Add(device.HardwareDeviceId);
            }
        }

        return ids;
    }

    private static DiscoveredAudioSession? TryMapSession(AudioSessionControl session, string renderDeviceId)
    {
        try
        {
            if (session.IsSystemSoundsSession)
            {
                (VolumeLevel vol, bool muted) = ReadVolumeSafe(session);
                return new DiscoveredAudioSession(
                    SystemSoundsSourceId,
                    SystemSoundsDisplayName,
                    SystemSoundsProcessName,
                    SystemSoundsProcessId,
                    vol,
                    muted,
                    renderDeviceId);
            }

            uint pid = session.GetProcessID;
            if (pid == InvalidProcessId)
            {
                return null;
            }

            string processName = TryGetProcessName((int)pid);
            if (string.IsNullOrWhiteSpace(processName))
            {
                return null;
            }

            string displayName = ResolveFriendlyAppName(session.DisplayName, processName);
            SourceId sourceId = BuildProcessSourceId(processName);
            (VolumeLevel volume, bool isMuted) = ReadVolumeSafe(session);

            return new DiscoveredAudioSession(
                sourceId,
                displayName,
                processName,
                (int)pid,
                volume,
                isMuted,
                renderDeviceId);
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static bool MatchesSourceId(AudioSessionControl session, SourceId targetId)
    {
        SourceId? resolved = TryResolveSourceId(session);
        return resolved.HasValue && resolved.Value == targetId;
    }

    private static SourceId? TryResolveSourceId(AudioSessionControl session)
    {
        try
        {
            if (session.IsSystemSoundsSession)
            {
                return SystemSoundsSourceId;
            }

            uint pid = session.GetProcessID;
            if (pid == InvalidProcessId)
            {
                return null;
            }

            string processName = TryGetProcessName((int)pid);
            return string.IsNullOrWhiteSpace(processName) ? null : BuildProcessSourceId(processName);
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static SourceId BuildProcessSourceId(string processName) =>
        new($"{ProcessSourceIdPrefix}{processName.Trim().ToLowerInvariant()}");

    private static string TryGetProcessName(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }

    private static string ResolveFriendlyAppName(string? sessionDisplayName, string processName)
    {
        if (!string.IsNullOrWhiteSpace(sessionDisplayName) && !sessionDisplayName.StartsWith(IndirectResourcePrefix))
        {
            return sessionDisplayName.Trim();
        }

        return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(processName.Replace(UnderscoreChar, SpaceChar));
    }

    private static (VolumeLevel Volume, bool IsMuted) ReadVolumeSafe(AudioSessionControl session)
    {
        try
        {
            SimpleAudioVolume vol = session.SimpleAudioVolume;
            return (VolumeLevel.FromPercent((int)MathF.Round(vol.Volume * PercentScale)), vol.Mute);
        }
        catch (NotSupportedException)
        {
            return (VolumeLevel.Full, false);
        }
        catch (COMException)
        {
            return (VolumeLevel.Full, false);
        }
    }
}
