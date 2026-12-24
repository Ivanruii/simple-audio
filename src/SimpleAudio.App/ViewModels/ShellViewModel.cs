using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.App.Services;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.App.ViewModels;

/// <summary>
/// Shell ViewModel coordinating TitleBar back navigation, centered search bar, NavigationView selection, and sidebar update alerts.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private const string EmptyText = "";
    private const string DownloadIconGlyph = "\uE896";
    private const string RestartIconGlyph = "\uE72C";
    private const string UpdateAvailableTitle = "Actualización disponible";
    private const string UpdateReadyTitle = "Lista para instalar";
    private const string UpdateDownloadingPrefix = "Descargando v";
    private const string VersionPrefix = "Versión ";
    private const string UpdateActionLabel = "Actualizar";
    private const string RestartActionLabel = "Reiniciar";
    private const string PercentSuffix = " %";
    private const double ZeroProgress = 0.0;

    private readonly INavigationService _navigationService;
    private readonly MixerViewModel _mixerViewModel;
    private readonly DevicesViewModel _devicesViewModel;
    private readonly IAppUpdateService _updateService;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly bool _isInitialized;

    [ObservableProperty]
    public partial AppPageKey SelectedPage { get; set; }

    [ObservableProperty]
    public partial bool CanGoBack { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; }

    [ObservableProperty]
    public partial bool IsUpdateAlertVisible { get; set; }

    [ObservableProperty]
    public partial string UpdateAlertIconGlyph { get; set; }

    [ObservableProperty]
    public partial string UpdateAlertTitle { get; set; }

    [ObservableProperty]
    public partial string UpdateAlertVersionText { get; set; }

    [ObservableProperty]
    public partial string UpdateAlertActionText { get; set; }

    [ObservableProperty]
    public partial bool IsUpdateDownloading { get; set; }

    [ObservableProperty]
    public partial string UpdateDownloadPercentText { get; set; }

    [ObservableProperty]
    public partial double UpdateDownloadProgress { get; set; }

    public ShellViewModel(
        INavigationService navigationService,
        MixerViewModel mixerViewModel,
        DevicesViewModel devicesViewModel,
        IAppUpdateService updateService,
        IUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(navigationService);
        ArgumentNullException.ThrowIfNull(mixerViewModel);
        ArgumentNullException.ThrowIfNull(devicesViewModel);
        ArgumentNullException.ThrowIfNull(updateService);
        ArgumentNullException.ThrowIfNull(uiDispatcher);

        _navigationService = navigationService;
        _mixerViewModel = mixerViewModel;
        _devicesViewModel = devicesViewModel;
        _updateService = updateService;
        _uiDispatcher = uiDispatcher;

        SelectedPage = AppPageKey.Mixer;
        SearchQuery = EmptyText;
        UpdateAlertIconGlyph = DownloadIconGlyph;
        UpdateAlertTitle = EmptyText;
        UpdateAlertVersionText = EmptyText;
        UpdateAlertActionText = EmptyText;
        UpdateDownloadPercentText = EmptyText;
        UpdateDownloadProgress = ZeroProgress;
        _isInitialized = true;

        _navigationService.Navigated += OnNavigated;
        _updateService.StateChanged += (_, state) => _uiDispatcher.TryEnqueue(() => ApplyUpdateState(state));
        ApplyUpdateState(_updateService.CurrentState);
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

    [RelayCommand]
    private void HandleUpdateAlert()
    {
        if (_updateService.CurrentState.CanRestartToApply)
        {
            _ = _updateService.ApplyUpdateAndRestart();
            return;
        }

        _navigationService.NavigateTo(AppPageKey.Settings);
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

    private void ApplyUpdateState(AppUpdateState state)
    {
        string targetVersion = state.AvailableVersion ?? AppUpdateState.UnknownVersionLabel;
        IsUpdateAlertVisible = state.HasSidebarAlert;

        switch (state.Status)
        {
            case AppUpdateStatus.Available:
                UpdateAlertIconGlyph = DownloadIconGlyph;
                UpdateAlertTitle = UpdateAvailableTitle;
                UpdateAlertVersionText = $"{VersionPrefix}{targetVersion}";
                UpdateAlertActionText = UpdateActionLabel;
                IsUpdateDownloading = false;
                UpdateDownloadPercentText = EmptyText;
                UpdateDownloadProgress = ZeroProgress;
                break;

            case AppUpdateStatus.Downloading:
                UpdateAlertIconGlyph = DownloadIconGlyph;
                UpdateAlertTitle = $"{UpdateDownloadingPrefix}{targetVersion}";
                UpdateAlertVersionText = EmptyText;
                UpdateAlertActionText = EmptyText;
                IsUpdateDownloading = true;
                UpdateDownloadPercentText = $"{state.DownloadProgressPercent}{PercentSuffix}";
                UpdateDownloadProgress = state.DownloadProgressPercent;
                break;

            case AppUpdateStatus.ReadyToRestart:
                UpdateAlertIconGlyph = RestartIconGlyph;
                UpdateAlertTitle = UpdateReadyTitle;
                UpdateAlertVersionText = $"{VersionPrefix}{targetVersion}";
                UpdateAlertActionText = RestartActionLabel;
                IsUpdateDownloading = false;
                UpdateDownloadPercentText = EmptyText;
                UpdateDownloadProgress = AppUpdateState.MaxDownloadProgressPercent;
                break;

            default:
                IsUpdateDownloading = false;
                UpdateDownloadPercentText = EmptyText;
                UpdateDownloadProgress = ZeroProgress;
                break;
        }
    }
}
