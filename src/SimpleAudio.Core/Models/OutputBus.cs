namespace SimpleAudio.Core.Models;

/// <summary>
/// Immutable model representing a master output destination bus (e.g., A1 Headphones, A2 Speakers, B1 Virtual).
/// </summary>
public sealed record OutputBus
{
    public required OutputBusId Id { get; init; }
    public required string DisplayName { get; init; }
    public required string HardwareDeviceName { get; init; }
    public string? HardwareDeviceId { get; init; }
    public OutputBusKind Kind { get; init; } = OutputBusKind.PhysicalOutput;
    public AudioDriverKind DriverKind { get; init; } = AudioDriverKind.WasapiShared;
    public int ChannelCount { get; init; } = AudioEngineSettings.StereoChannelCount;
    public double LatencyMilliseconds { get; init; }
    public VolumeLevel Volume { get; init; } = VolumeLevel.Full;
    public GainBoost GainBoost { get; init; } = GainBoost.None;
    public bool IsMuted { get; init; }
    public bool IsSolo { get; init; }
    public bool IsMasterClock { get; init; }
    public bool IsEnabled { get; init; } = true;
    public DeviceConnectionState ConnectionState { get; init; } = DeviceConnectionState.Connected;

    public bool CanReceiveAudio => IsEnabled && ConnectionState == DeviceConnectionState.Connected;
}
