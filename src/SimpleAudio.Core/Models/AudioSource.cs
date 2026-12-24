namespace SimpleAudio.Core.Models;

/// <summary>
/// Immutable model representing an audio input source (microphone, line-in, active application, or virtual channel).
/// </summary>
public sealed record AudioSource
{
    public required SourceId Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Subtitle { get; init; }
    public AudioSourceKind Kind { get; init; } = AudioSourceKind.Application;
    public AudioDriverKind DriverKind { get; init; } = AudioDriverKind.Virtual;
    public string? ProcessName { get; init; }
    public string? HardwareDeviceId { get; init; }
    public int ChannelCount { get; init; } = AudioEngineSettings.StereoChannelCount;
    public double LatencyMilliseconds { get; init; }
    public VolumeLevel Volume { get; init; } = VolumeLevel.Full;
    public GainBoost GainBoost { get; init; } = GainBoost.None;
    public bool IsMuted { get; init; }
    public bool IsSolo { get; init; }
    public bool IsDirectMonitoringEnabled { get; init; }
    public bool IsEnabled { get; init; } = true;
    public DeviceConnectionState ConnectionState { get; init; } = DeviceConnectionState.Connected;

    public bool CanEmitAudio => IsEnabled && ConnectionState == DeviceConnectionState.Connected;
}
