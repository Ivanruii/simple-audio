using Windows.System;

namespace SimpleAudio.App.Services;

public interface ISystemLauncher
{
    Task<bool> OpenWindowsColorsSettingsAsync();
}

public sealed class WindowsSystemLauncher : ISystemLauncher
{
    private static readonly Uri s_windowsColorsUri = new("ms-settings:colors");

    public async Task<bool> OpenWindowsColorsSettingsAsync()
    {
        return await Launcher.LaunchUriAsync(s_windowsColorsUri);
    }
}
