using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

public sealed record DiscoveredAudioSession(
    SourceId SourceId,
    string DisplayName,
    string ProcessName,
    int ProcessId,
    VolumeLevel Volume,
    bool IsMuted,
    string? RenderDeviceId = null);

/// <summary>
/// Port for discovering and tracking active per-application Windows audio sessions.
/// </summary>
public interface IAudioSessionService
{
    event EventHandler<IReadOnlyList<DiscoveredAudioSession>>? SessionsChanged;

    Task<IReadOnlyList<DiscoveredAudioSession>> GetActiveSessionsAsync(CancellationToken cancellationToken = default);
}
