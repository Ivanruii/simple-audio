using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using SimpleAudio.App.Views;

namespace SimpleAudio.App.Services;

public enum AppPageKey
{
    Mixer = 0,
    Devices = 1,
    Profiles = 2,
    Settings = 3,
}

public interface INavigationService
{
    AppPageKey CurrentPage { get; }
    bool CanGoBack { get; }

    event EventHandler<AppPageKey>? Navigated;

    void AttachFrame(Frame frame);
    bool NavigateTo(AppPageKey pageKey);
    bool GoBack();
}

public sealed class NavigationService : INavigationService
{
    private static readonly Dictionary<AppPageKey, Type> s_pageMap = new()
    {
        [AppPageKey.Mixer] = typeof(MixerPage),
        [AppPageKey.Devices] = typeof(DevicesPage),
        [AppPageKey.Profiles] = typeof(ProfilesPage),
        [AppPageKey.Settings] = typeof(SettingsPage),
    };

    private Frame? _frame;

    public AppPageKey CurrentPage { get; private set; } = AppPageKey.Mixer;

    public bool CanGoBack => _frame?.CanGoBack ?? false;

    public event EventHandler<AppPageKey>? Navigated;

    public void AttachFrame(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _frame = frame;
    }

    public bool NavigateTo(AppPageKey pageKey)
    {
        if (_frame is null || !s_pageMap.TryGetValue(pageKey, out Type? targetType))
        {
            return false;
        }

        if (_frame.CurrentSourcePageType == targetType)
        {
            return false;
        }

        bool navigated = _frame.Navigate(targetType, null, new EntranceNavigationTransitionInfo());
        if (navigated)
        {
            CurrentPage = pageKey;
            Navigated?.Invoke(this, pageKey);
        }

        return navigated;
    }

    public bool GoBack()
    {
        if (_frame is null || !_frame.CanGoBack)
        {
            return false;
        }

        _frame.GoBack();
        AppPageKey? resolved = ResolvePageKey(_frame.CurrentSourcePageType);
        if (resolved.HasValue)
        {
            CurrentPage = resolved.Value;
            Navigated?.Invoke(this, resolved.Value);
        }

        return true;
    }

    private static AppPageKey? ResolvePageKey(Type? pageType)
    {
        if (pageType is null)
        {
            return null;
        }

        foreach (KeyValuePair<AppPageKey, Type> entry in s_pageMap)
        {
            if (entry.Value == pageType)
            {
                return entry.Key;
            }
        }

        return null;
    }
}
