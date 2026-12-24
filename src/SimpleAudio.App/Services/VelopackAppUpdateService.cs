using System.Reflection;
using Microsoft.Extensions.Logging;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using Velopack;
using Velopack.Sources;

namespace SimpleAudio.App.Services;

/// <summary>
/// Prepares the desktop shell for clean shutdown right before Velopack restarts into an update.
/// </summary>
public interface IAppRestartPreparer
{
    void PrepareForRestart();
}

internal sealed class AppRestartPreparer : IAppRestartPreparer
{
    public void PrepareForRestart()
    {
        App.Current.PrepareForUpdateRestart();
    }
}

/// <summary>
/// Velopack + GitHub Releases adapter implementing <see cref="IAppUpdateService"/>.
/// </summary>
public sealed partial class VelopackAppUpdateService : IAppUpdateService, IDisposable
{
    private const string GitHubRepositoryUrl = "https://github.com/Ivanruii/simple-audio";
    private const string GitHubReleaseTagUrlPrefix = "https://github.com/Ivanruii/simple-audio/releases/tag/v";
    private const string GitHubTokenEnvironmentVariable = "SIMPLE_AUDIO_GITHUB_TOKEN";
    private const bool IncludePrereleases = false;
    private const int InitialConcurrencyCount = 1;
    private const int MaxConcurrencyCount = 1;
    private const int MaxSummaryLength = 120;
    private const int SummaryTruncationOffset = 1;
    private const int SummaryStartIndex = 0;
    private const int BuildMetadataPartIndex = 0;
    private const char BuildMetadataSeparator = '+';
    private const char LineFeedChar = '\n';
    private const char CarriageReturnChar = '\r';
    private const char MarkdownHeadingPrefix = '#';
    private const char MarkdownBulletDash = '-';
    private const char MarkdownBulletStar = '*';
    private const string EllipsisSuffix = "…";
    private const string NotInstalledMessage = "Las actualizaciones automáticas solo están disponibles en la versión instalada.";
    private const string CheckFailedMessage = "No se pudo comprobar si hay actualizaciones disponibles.";
    private const string DownloadFailedMessage = "No se pudo descargar la actualización.";
    private const string UpdateNotReadyMessage = "No hay ninguna actualización descargada lista para instalar.";

    private readonly ILogger<VelopackAppUpdateService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly IAppRestartPreparer _restartPreparer;
    private readonly UpdateManager _updateManager;
    private readonly SemaphoreSlim _operationGate = new(InitialConcurrencyCount, MaxConcurrencyCount);
    private readonly string _currentVersion;
    private readonly object _stateLock = new();

    private AppUpdateState _currentState;
    private UpdateInfo? _pendingUpdateInfo;
    private VelopackAsset? _downloadedRelease;
    private bool _disposed;

    public AppUpdateState CurrentState
    {
        get
        {
            lock (_stateLock)
            {
                return _currentState;
            }
        }
    }

    public event EventHandler<AppUpdateState>? StateChanged;

    public VelopackAppUpdateService(
        ILogger<VelopackAppUpdateService> logger,
        TimeProvider timeProvider,
        IAppRestartPreparer restartPreparer)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(restartPreparer);

        _logger = logger;
        _timeProvider = timeProvider;
        _restartPreparer = restartPreparer;

        string? rawToken = Environment.GetEnvironmentVariable(GitHubTokenEnvironmentVariable);
        string? accessToken = string.IsNullOrWhiteSpace(rawToken) ? null : rawToken;
        GithubSource source = new(GitHubRepositoryUrl, accessToken, IncludePrereleases);
        _updateManager = new UpdateManager(source);

        _currentVersion = ResolveInstalledVersion(_updateManager);

        if (_updateManager.IsInstalled && _updateManager.UpdatePendingRestart is { } pendingRestart)
        {
            _downloadedRelease = pendingRestart;
            string pendingVersion = pendingRestart.Version.ToString();
            _currentState = new AppUpdateState
            {
                Status = AppUpdateStatus.ReadyToRestart,
                CurrentVersion = _currentVersion,
                AvailableVersion = pendingVersion,
                DownloadProgressPercent = AppUpdateState.MaxDownloadProgressPercent,
                ReleaseNotesUrl = $"{GitHubReleaseTagUrlPrefix}{pendingVersion}",
            };
        }
        else
        {
            _currentState = new AppUpdateState
            {
                Status = _updateManager.IsInstalled ? AppUpdateStatus.UpToDate : AppUpdateStatus.Unavailable,
                CurrentVersion = _currentVersion,
            };
        }
    }

    public async Task<AppUpdateState> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return CurrentState;
        }

        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            if (!_updateManager.IsInstalled)
            {
                return PublishState(new AppUpdateState
                {
                    Status = AppUpdateStatus.Unavailable,
                    CurrentVersion = _currentVersion,
                    LastCheckedAt = _timeProvider.GetLocalNow(),
                });
            }

            if (CurrentState.Status == AppUpdateStatus.ReadyToRestart)
            {
                return CurrentState;
            }

            AppUpdateState previousState = CurrentState;
            PublishState(previousState with
            {
                Status = AppUpdateStatus.Checking,
                ErrorMessage = null,
            });

            UpdateInfo? updateInfo = await _updateManager.CheckForUpdatesAsync();
            cancellationToken.ThrowIfCancellationRequested();

            DateTimeOffset checkedAt = _timeProvider.GetLocalNow();
            if (updateInfo is null)
            {
                _pendingUpdateInfo = null;
                return PublishState(new AppUpdateState
                {
                    Status = AppUpdateStatus.UpToDate,
                    CurrentVersion = _currentVersion,
                    LastCheckedAt = checkedAt,
                });
            }

            _pendingUpdateInfo = updateInfo;
            string targetVersion = updateInfo.TargetFullRelease.Version.ToString();
            return PublishState(new AppUpdateState
            {
                Status = AppUpdateStatus.Available,
                CurrentVersion = _currentVersion,
                AvailableVersion = targetVersion,
                DownloadProgressPercent = AppUpdateState.MinDownloadProgressPercent,
                LastCheckedAt = checkedAt,
                ReleaseNotesUrl = $"{GitHubReleaseTagUrlPrefix}{targetVersion}",
                ReleaseSummary = ExtractReleaseSummary(updateInfo.TargetFullRelease.NotesMarkdown),
            });
        }
        catch (HttpRequestException ex)
        {
            LogUpdateCheckFailure(_logger, ex.Message);
            return PublishCheckError();
        }
        catch (IOException ex)
        {
            LogUpdateCheckFailure(_logger, ex.Message);
            return PublishCheckError();
        }
        catch (InvalidOperationException ex)
        {
            LogUpdateCheckFailure(_logger, ex.Message);
            return PublishCheckError();
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogUpdateCheckFailure(_logger, ex.Message);
            return PublishCheckError();
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<AppUpdateState> DownloadUpdateAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return CurrentState;
        }

        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            UpdateInfo? pendingUpdate = _pendingUpdateInfo;
            if (!_updateManager.IsInstalled || pendingUpdate is null)
            {
                return CurrentState;
            }

            AppUpdateState availableState = CurrentState;
            PublishState(availableState with
            {
                Status = AppUpdateStatus.Downloading,
                DownloadProgressPercent = AppUpdateState.MinDownloadProgressPercent,
                ErrorMessage = null,
            });

            await _updateManager.DownloadUpdatesAsync(pendingUpdate, ReportDownloadProgress, cancellationToken);
            _downloadedRelease = pendingUpdate.TargetFullRelease;

            return PublishState(availableState with
            {
                Status = AppUpdateStatus.ReadyToRestart,
                DownloadProgressPercent = AppUpdateState.MaxDownloadProgressPercent,
                ErrorMessage = null,
            });
        }
        catch (OperationCanceledException)
        {
            AppUpdateState current = CurrentState;
            return PublishState(current with
            {
                Status = AppUpdateStatus.Available,
                DownloadProgressPercent = AppUpdateState.MinDownloadProgressPercent,
            });
        }
        catch (HttpRequestException ex)
        {
            LogUpdateDownloadFailure(_logger, ex.Message);
            return PublishDownloadError();
        }
        catch (IOException ex)
        {
            LogUpdateDownloadFailure(_logger, ex.Message);
            return PublishDownloadError();
        }
        catch (InvalidOperationException ex)
        {
            LogUpdateDownloadFailure(_logger, ex.Message);
            return PublishDownloadError();
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public OperationResult ApplyUpdateAndRestart()
    {
        if (!_updateManager.IsInstalled)
        {
            return OperationResult.Failure(
                AudioErrorCode.InvalidOperation,
                AudioErrorKeys.UpdateNotInstalled,
                NotInstalledMessage);
        }

        VelopackAsset? release = _downloadedRelease ?? _updateManager.UpdatePendingRestart;
        if (release is null)
        {
            return OperationResult.Failure(
                AudioErrorCode.InvalidOperation,
                AudioErrorKeys.UpdateNotReady,
                UpdateNotReadyMessage);
        }

        _restartPreparer.PrepareForRestart();
        _updateManager.ApplyUpdatesAndRestart(release);
        return OperationResult.Success();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _operationGate.Dispose();
    }

    private void ReportDownloadProgress(int percent)
    {
        int clamped = Math.Clamp(
            percent,
            AppUpdateState.MinDownloadProgressPercent,
            AppUpdateState.MaxDownloadProgressPercent);

        AppUpdateState current = CurrentState;
        if (current.Status != AppUpdateStatus.Downloading || current.DownloadProgressPercent == clamped)
        {
            return;
        }

        _ = PublishState(current with { DownloadProgressPercent = clamped });
    }

    private AppUpdateState PublishCheckError()
    {
        return PublishState(CurrentState with
        {
            Status = AppUpdateStatus.Error,
            LastCheckedAt = _timeProvider.GetLocalNow(),
            ErrorMessage = CheckFailedMessage,
        });
    }

    private AppUpdateState PublishDownloadError()
    {
        return PublishState(CurrentState with
        {
            Status = AppUpdateStatus.Error,
            DownloadProgressPercent = AppUpdateState.MinDownloadProgressPercent,
            ErrorMessage = DownloadFailedMessage,
        });
    }

    private AppUpdateState PublishState(AppUpdateState nextState)
    {
        lock (_stateLock)
        {
            _currentState = nextState;
        }

        StateChanged?.Invoke(this, nextState);
        return nextState;
    }

    private static string ResolveInstalledVersion(UpdateManager updateManager)
    {
        if (updateManager.CurrentVersion is { } installedVersion)
        {
            return installedVersion.ToString();
        }

        Assembly assembly = typeof(VelopackAppUpdateService).Assembly;
        string? infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVersion))
        {
            string[] parts = infoVersion.Split(BuildMetadataSeparator);
            return parts[BuildMetadataPartIndex];
        }

        Version? assemblyVersion = assembly.GetName().Version;
        if (assemblyVersion is not null)
        {
            return $"{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}";
        }

        return AppUpdateState.UnknownVersionLabel;
    }

    private static string? ExtractReleaseSummary(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return null;
        }

        string[] lines = markdown.Split([CarriageReturnChar, LineFeedChar], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (line.Length == SummaryStartIndex || line[SummaryStartIndex] == MarkdownHeadingPrefix)
            {
                continue;
            }

            line = line.TrimStart(MarkdownBulletDash, MarkdownBulletStar).Trim();
            if (line.Length == SummaryStartIndex)
            {
                continue;
            }

            if (line.Length > MaxSummaryLength)
            {
                return $"{line[SummaryStartIndex..(MaxSummaryLength - SummaryTruncationOffset)].TrimEnd()}{EllipsisSuffix}";
            }

            return line;
        }

        return null;
    }

    [LoggerMessage(EventId = 2101, Level = LogLevel.Warning, Message = "Update check failed: {ErrorMessage}")]
    private static partial void LogUpdateCheckFailure(ILogger logger, string errorMessage);

    [LoggerMessage(EventId = 2102, Level = LogLevel.Warning, Message = "Update download failed: {ErrorMessage}")]
    private static partial void LogUpdateDownloadFailure(ILogger logger, string errorMessage);
}
