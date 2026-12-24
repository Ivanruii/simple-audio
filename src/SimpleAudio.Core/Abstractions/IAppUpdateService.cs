using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Port for checking, downloading, and applying in-app updates.
/// </summary>
public interface IAppUpdateService
{
    AppUpdateState CurrentState { get; }

    event EventHandler<AppUpdateState>? StateChanged;

    Task<AppUpdateState> CheckForUpdatesAsync(CancellationToken cancellationToken = default);

    Task<AppUpdateState> DownloadUpdateAsync(CancellationToken cancellationToken = default);

    OperationResult ApplyUpdateAndRestart();
}
