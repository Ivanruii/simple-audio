using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.App.Services;

namespace SimpleAudio.App.ViewModels;

/// <summary>
/// Shell ViewModel coordinating TitleBar back navigation, centered search bar, and NavigationView selection.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;
    private readonly MixerViewModel _mixerViewModel;
    private readonly DevicesViewModel _devicesViewModel;
    private readonly bool _isInitialized;

    [ObservableProperty]
    public partial AppPageKey SelectedPage { get; set; }

    [ObservableProperty]
    public partial bool CanGoBack { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; }

    public ShellViewModel(
        INavigationService navigationService,
        MixerViewModel mixerViewModel,
        DevicesViewModel devicesViewModel)
    {
        ArgumentNullException.ThrowIfNull(navigationService);
        ArgumentNullException.ThrowIfNull(mixerViewModel);
        ArgumentNullException.ThrowIfNull(devicesViewModel);

        _navigationService = navigationService;
        _mixerViewModel = mixerViewModel;
        _devicesViewModel = devicesViewModel;

        SelectedPage = AppPageKey.Mixer;
        SearchQuery = string.Empty;
        _isInitialized = true;

        _navigationService.Navigated += OnNavigated;
    }

    public void NavigateTo(AppPageKey pageKey)
    {
        _navigationService.NavigateTo(pageKey);
    }

    [RelayCommand]
    private void GoBack()
    {
        _navigationService.GoBack();
    }

    partial void OnSearchQueryChanged(string value)
    {
        if (!_isInitialized)
        {
            return;
        }

        _mixerViewModel.SearchQuery = value;
        _devicesViewModel.SearchQuery = value;
    }

    private void OnNavigated(object? sender, AppPageKey pageKey)
    {
        SelectedPage = pageKey;
        CanGoBack = _navigationService.CanGoBack;
    }
}
