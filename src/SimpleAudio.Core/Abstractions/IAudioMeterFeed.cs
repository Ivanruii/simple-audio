using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Lock-free metering feed consumed by the UI layer at a capped frame rate (30-60 FPS).
/// </summary>
public interface IAudioMeterFeed
{
    MeterSnapshot GetLatestSnapshot();
}
