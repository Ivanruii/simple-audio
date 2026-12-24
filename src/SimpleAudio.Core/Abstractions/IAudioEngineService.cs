using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// High-level audio engine coordinator port extending <see cref="IMasterClockService"/> with lifecycle and settings observation.
/// </summary>
public interface IAudioEngineService : IMasterClockService
{
    AudioEngineSettings CurrentSettings { get; }

    event EventHandler<AudioEngineSettings>? SettingsChanged;

    event EventHandler<AudioEngineTelemetry>? TelemetryChanged;

    Task<OperationResult> StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    Task RefreshDevicesAndSessionsAsync(CancellationToken cancellationToken = default);
}
