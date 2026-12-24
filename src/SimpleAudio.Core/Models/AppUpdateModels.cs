namespace SimpleAudio.Core.Models;

/// <summary>
/// Represents the lifecycle state of in-app updates.
/// </summary>
public enum AppUpdateStatus
{
    UpToDate = 0,
    Checking = 1,
    Available = 2,
    Downloading = 3,
    ReadyToRestart = 4,
    Unavailable = 5,
    Error = 6,
}

/// <summary>
/// Immutable snapshot describing the current application update state.
/// </summary>
public sealed record AppUpdateState
{
    public const int MinDownloadProgressPercent = 0;
    public const int MaxDownloadProgressPercent = 100;
    public const string UnknownVersionLabel = "0.0.0";

    public AppUpdateStatus Status { get; init; } = AppUpdateStatus.UpToDate;
    public string CurrentVersion { get; init; } = UnknownVersionLabel;
    public string? AvailableVersion { get; init; }
    public int DownloadProgressPercent { get; init; }
    public DateTimeOffset? LastCheckedAt { get; init; }
    public string? ReleaseNotesUrl { get; init; }
    public string? ReleaseSummary { get; init; }
    public string? ErrorMessage { get; init; }

    public bool HasSidebarAlert =>
        Status is AppUpdateStatus.Available or AppUpdateStatus.Downloading or AppUpdateStatus.ReadyToRestart;

    public bool IsBusy =>
        Status is AppUpdateStatus.Checking or AppUpdateStatus.Downloading;

    public bool CanCheckForUpdates =>
        Status is AppUpdateStatus.UpToDate or AppUpdateStatus.Unavailable or AppUpdateStatus.Error;

    public bool CanDownload => Status == AppUpdateStatus.Available;

    public bool CanRestartToApply => Status == AppUpdateStatus.ReadyToRestart;

    public double DownloadProgressNormalized =>
        Math.Clamp(DownloadProgressPercent, MinDownloadProgressPercent, MaxDownloadProgressPercent)
        / (double)MaxDownloadProgressPercent;
}
