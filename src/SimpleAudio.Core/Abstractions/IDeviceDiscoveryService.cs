using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

public sealed record DiscoveredAudioDevice(
    string HardwareDeviceId,
    string FriendlyName,
    bool IsOutput,
    AudioDriverKind DriverKind,
    int ChannelCount,
    int DefaultSampleRateHz,
    DeviceConnectionState ConnectionState);

/// <summary>
/// Port for enumerating Windows hardware/virtual audio endpoints and observing USB hot-plug events.
/// </summary>
public interface IDeviceDiscoveryService
{
    event EventHandler<IReadOnlyList<DiscoveredAudioDevice>>? DevicesChanged;

    Task<IReadOnlyList<DiscoveredAudioDevice>> GetDevicesAsync(CancellationToken cancellationToken = default);
}
