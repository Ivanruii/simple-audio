using SimpleAudio.Core.Models;
using Xunit;

namespace SimpleAudio.Core.Tests.Models;

public sealed class AppUpdateStateTests
{
    [Theory]
    [InlineData(AppUpdateStatus.UpToDate, false, false, true, false, false)]
    [InlineData(AppUpdateStatus.Checking, false, true, false, false, false)]
    [InlineData(AppUpdateStatus.Available, true, false, false, true, false)]
    [InlineData(AppUpdateStatus.Downloading, true, true, false, false, false)]
    [InlineData(AppUpdateStatus.ReadyToRestart, true, false, false, false, true)]
    [InlineData(AppUpdateStatus.Unavailable, false, false, true, false, false)]
    [InlineData(AppUpdateStatus.Error, false, false, true, false, false)]
    public void StateFlags_MatchExpectedLifecycleStatus(
        AppUpdateStatus status,
        bool expectedSidebarAlert,
        bool expectedBusy,
        bool expectedCanCheck,
        bool expectedCanDownload,
        bool expectedCanRestart)
    {
        // Arrange
        AppUpdateState state = new() { Status = status };

        // Act & Assert
        Assert.Equal(expectedSidebarAlert, state.HasSidebarAlert);
        Assert.Equal(expectedBusy, state.IsBusy);
        Assert.Equal(expectedCanCheck, state.CanCheckForUpdates);
        Assert.Equal(expectedCanDownload, state.CanDownload);
        Assert.Equal(expectedCanRestart, state.CanRestartToApply);
    }

    [Theory]
    [InlineData(-15, 0.0)]
    [InlineData(0, 0.0)]
    [InlineData(64, 0.64)]
    [InlineData(100, 1.0)]
    [InlineData(140, 1.0)]
    public void DownloadProgressNormalized_ClampsToUnitInterval(int percent, double expected)
    {
        // Arrange
        AppUpdateState state = new() { DownloadProgressPercent = percent };

        // Act
        double normalized = state.DownloadProgressNormalized;

        // Assert
        Assert.Equal(expected, normalized, precision: 6);
    }
}
