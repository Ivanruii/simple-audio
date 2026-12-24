using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.App.Services;

/// <summary>
/// Coordinates persistent engine/UI settings between <see cref="ISettingsStore"/> and <see cref="IAudioEngineService"/>.
/// </summary>
public sealed class AppSettingsCoordinator
{
    private readonly IAudioEngineService _engineService;
    private readonly ISettingsStore _settingsStore;
    private bool _isInitialized;

    public AppSettingsCoordinator(IAudioEngineService engineService, ISettingsStore settingsStore)
    {
        ArgumentNullException.ThrowIfNull(engineService);
        ArgumentNullException.ThrowIfNull(settingsStore);

        _engineService = engineService;
        _settingsStore = settingsStore;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        OperationResult<AudioEngineSettings> loaded = await _settingsStore.LoadAsync(cancellationToken);
        if (loaded.IsSuccess && loaded.Value is not null)
        {
            OperationResult validation = loaded.Value.Validate();
            if (validation.IsSuccess)
            {
                _ = await _engineService.UpdateSettingsAsync(loaded.Value, cancellationToken);
            }
        }

        _isInitialized = true;
    }

    public async Task<OperationResult> UpdateSettingsAsync(
        AudioEngineSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        OperationResult updateResult = await _engineService.UpdateSettingsAsync(settings, cancellationToken);
        if (updateResult.IsFailure)
        {
            return updateResult;
        }

        return await _settingsStore.SaveAsync(settings, cancellationToken);
    }
}
