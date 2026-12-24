using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.App.Services;

/// <summary>
/// Coordinates saved profiles between <see cref="IProfileStore"/> and <see cref="AudioRoutingStateStore"/>.
/// </summary>
public sealed class ProfileCoordinatorService
{
    private const int EmptyCount = 0;
    private const int GeneratedProfileIdLength = 16;
    private const string GeneratedProfileIdPrefix = "profile-";
    private const string DefaultProfileDescription = "Perfil personalizado guardado";
    private const string CopyNameSuffix = " (copia)";

    private readonly IProfileStore _profileStore;
    private readonly AudioRoutingStateStore _stateStore;
    private readonly List<AudioProfile> _profiles = [];
    private bool _isInitialized;

    public ProfileCoordinatorService(IProfileStore profileStore, AudioRoutingStateStore stateStore)
    {
        ArgumentNullException.ThrowIfNull(profileStore);
        ArgumentNullException.ThrowIfNull(stateStore);
        _profileStore = profileStore;
        _stateStore = stateStore;
    }

    public IReadOnlyList<AudioProfile> Profiles => _profiles;

    public event EventHandler? ProfilesChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        OperationResult<IReadOnlyList<AudioProfile>> loaded = await _profileStore.LoadAllAsync(cancellationToken);
        _profiles.Clear();

        if (loaded.IsSuccess && loaded.Value is not null && loaded.Value.Count > EmptyCount)
        {
            _profiles.AddRange(loaded.Value);
        }
        else
        {
            _profiles.AddRange(DefaultAudioDataSeeder.CreateDefaultProfiles());
            foreach (AudioProfile profile in _profiles)
            {
                await _profileStore.SaveAsync(profile, cancellationToken);
            }
        }

        _isInitialized = true;
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
    }

    public OperationResult ApplyProfile(ProfileId profileId)
    {
        AudioProfile? target = _profiles.Find(p => p.Id == profileId);
        if (target is null)
        {
            return OperationResult.Failure(
                AudioErrorCode.ProfileNotFound,
                AudioErrorKeys.ProfileNotFound,
                $"Profile '{profileId}' was not found.");
        }

        OperationResult result = _stateStore.ApplyProfile(target);
        if (result.IsSuccess)
        {
            ProfilesChanged?.Invoke(this, EventArgs.Empty);
        }

        return result;
    }

    public async Task<OperationResult<AudioProfile>> SaveCurrentStateAsync(
        string name,
        string? description = null,
        string? iconGlyph = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        ProfileId id = CreateGeneratedProfileId();
        string resolvedDescription = string.IsNullOrWhiteSpace(description)
            ? DefaultProfileDescription
            : description.Trim();

        AudioProfile captured = AudioProfile.CaptureFromSnapshot(
            id,
            name.Trim(),
            _stateStore.CurrentSnapshot,
            resolvedDescription,
            iconGlyph);

        OperationResult saveResult = await _profileStore.SaveAsync(captured, cancellationToken);
        if (saveResult.IsFailure)
        {
            return OperationResult.Failure<AudioProfile>(
                saveResult.Error?.Code ?? AudioErrorCode.EngineFault,
                saveResult.Error?.MessageKey ?? AudioErrorKeys.ProfileSaveFailed,
                saveResult.Error?.Details);
        }

        _profiles.Add(captured);
        _stateStore.ApplyProfile(captured);
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
        return OperationResult.Success(captured);
    }

    public async Task<OperationResult> DuplicateProfileAsync(
        ProfileId sourceProfileId,
        CancellationToken cancellationToken = default)
    {
        AudioProfile? existing = _profiles.Find(p => p.Id == sourceProfileId);
        if (existing is null)
        {
            return OperationResult.Failure(AudioErrorCode.ProfileNotFound, AudioErrorKeys.ProfileNotFound);
        }

        AudioProfile copy = existing with
        {
            Id = CreateGeneratedProfileId(),
            Name = $"{existing.Name}{CopyNameSuffix}",
            Shortcut = null,
        };

        OperationResult saveResult = await _profileStore.SaveAsync(copy, cancellationToken);
        if (saveResult.IsSuccess)
        {
            _profiles.Add(copy);
            ProfilesChanged?.Invoke(this, EventArgs.Empty);
        }

        return saveResult;
    }

    public async Task<OperationResult> DeleteProfileAsync(
        ProfileId profileId,
        CancellationToken cancellationToken = default)
    {
        OperationResult deleteResult = await _profileStore.DeleteAsync(profileId, cancellationToken);
        if (deleteResult.IsSuccess)
        {
            _profiles.RemoveAll(p => p.Id == profileId);
            ProfilesChanged?.Invoke(this, EventArgs.Empty);
        }

        return deleteResult;
    }

    private static ProfileId CreateGeneratedProfileId() =>
        new($"{GeneratedProfileIdPrefix}{Guid.NewGuid():N}"[..GeneratedProfileIdLength]);
}
