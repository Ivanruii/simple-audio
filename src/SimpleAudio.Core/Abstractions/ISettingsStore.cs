using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Port for persisting and loading <see cref="AudioEngineSettings"/> atomically.
/// </summary>
public interface ISettingsStore
{
    Task<OperationResult<AudioEngineSettings>> LoadAsync(CancellationToken cancellationToken = default);

    Task<OperationResult> SaveAsync(AudioEngineSettings settings, CancellationToken cancellationToken = default);
}
