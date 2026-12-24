using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Port for persistent storage of user-defined audio profiles.
/// </summary>
public interface IProfileStore
{
    Task<OperationResult<IReadOnlyList<AudioProfile>>> LoadAllAsync(CancellationToken cancellationToken = default);

    Task<OperationResult> SaveAsync(AudioProfile profile, CancellationToken cancellationToken = default);

    Task<OperationResult> DeleteAsync(ProfileId profileId, CancellationToken cancellationToken = default);
}
