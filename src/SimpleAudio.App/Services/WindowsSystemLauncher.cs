using Windows.System;

namespace SimpleAudio.App.Services;

public interface ISystemLauncher
{
    Task<bool> OpenWindowsColorsSettingsAsync();

    Task<bool> OpenExternalUriAsync(Uri uri);
}

public sealed class WindowsSystemLauncher : ISystemLauncher
{
    private static readonly Uri s_windowsColorsUri = new("ms-settings:colors");

    public async Task<bool> OpenWindowsColorsSettingsAsync()
    {
        return await Launcher.LaunchUriAsync(s_windowsColorsUri);
    }

    public async Task<bool> OpenExternalUriAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return await Launcher.LaunchUriAsync(uri);
    }
}
