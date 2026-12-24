using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using SimpleAudio.App.Services;
using SimpleAudio.App.Tray;
using SimpleAudio.App.ViewModels;
using SimpleAudio.Core.Abstractions;
using Windows.Graphics;

namespace SimpleAudio.App;

public sealed partial class MainWindow : Window
{
    private const int MeterIntervalMilliseconds = 33;
    private const int DefaultWindowWidthPx = 1280;
    private const int DefaultWindowHeightPx = 820;
    private const string AssetsFolderName = "Assets";
    private const string TrayIconFileName = "TraySpeaker.ico";

    private static readonly TimeSpan s_meterInterval = TimeSpan.FromMilliseconds(MeterIntervalMilliseconds);

    private readonly MixerViewModel _mixerViewModel;
    private readonly INavigationService _navigationService;
    private readonly IAudioMeterFeed _meterFeed;
    private readonly IAudioEngineService _engineService;
    private readonly TrayFlyoutController _trayFlyoutController;
    private readonly DispatcherQueueTimer _meterTimer;
    private bool _isExiting;

    public ShellViewModel ViewModel { get; }

    public IRelayCommand ToggleTrayFlyoutCommand { get; }

    public MainWindow(
        ShellViewModel viewModel,
        MixerViewModel mixerViewModel,
        INavigationService navigationService,
        DispatcherQueueUiDispatcher uiDispatcher,
        IAudioMeterFeed meterFeed,
        IAudioEngineService engineService,
        TrayFlyoutController trayFlyoutController)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(mixerViewModel);
        ArgumentNullException.ThrowIfNull(navigationService);
        ArgumentNullException.ThrowIfNull(uiDispatcher);
        ArgumentNullException.ThrowIfNull(meterFeed);
        ArgumentNullException.ThrowIfNull(engineService);
        ArgumentNullException.ThrowIfNull(trayFlyoutController);

        ViewModel = viewModel;
        _mixerViewModel = mixerViewModel;
        _navigationService = navigationService;
        _meterFeed = meterFeed;
        _engineService = engineService;
        _trayFlyoutController = trayFlyoutController;

        ToggleTrayFlyoutCommand = new RelayCommand(ToggleTrayFlyout);

        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            App.LogMainWindowInitFailure(ex);
            throw;
        }

        uiDispatcher.Attach(DispatcherQueue);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(DefaultWindowWidthPx, DefaultWindowHeightPx));
        AppWindow.Closing += OnAppWindowClosing;

        _navigationService.AttachFrame(ContentFrame);
        _navigationService.Navigated += OnNavigated;
        _navigationService.NavigateTo(AppPageKey.Mixer);

        _trayFlyoutController.AttachMainWindow(this);
        string trayIconPath = Path.Combine(AppContext.BaseDirectory, AssetsFolderName, TrayIconFileName);
        if (File.Exists(trayIconPath))
        {
            TrayIcon.IconSource = new BitmapImage(new Uri(trayIconPath));
        }

        TrayIcon.ForceCreate(enablesEfficiencyMode: false);

        _meterTimer = DispatcherQueue.CreateTimer();
        _meterTimer.Interval = s_meterInterval;
        _meterTimer.Tick += OnMeterTimerTick;
        _meterTimer.Start();
    }

    public void ShowAndFocus(AppPageKey? targetPage = null)
    {
        if (targetPage.HasValue)
        {
            _navigationService.NavigateTo(targetPage.Value);
        }

        AppWindow.Show();
        Activate();
    }

    public void PrepareForExit()
    {
        _isExiting = true;
        _meterTimer.Stop();
        _trayFlyoutController.Dispose();
        TrayIcon.Dispose();
    }

    public static Visibility BoolToVisibility(bool isVisible) =>
        isVisible ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility InverseBoolToVisibility(bool isHidden) =>
        isHidden ? Visibility.Collapsed : Visibility.Visible;

    private void ToggleTrayFlyout()
    {
        _trayFlyoutController.ToggleFlyout();
    }

    private void OnMeterTimerTick(DispatcherQueueTimer sender, object args)
    {
        _mixerViewModel.UpdateMeters(_meterFeed.GetLatestSnapshot());
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_isExiting && _engineService.CurrentSettings.LaunchOnStartupMinimized)
        {
            args.Cancel = true;
            AppWindow.Hide();
            return;
        }

        PrepareForExit();
    }

    private void AppTitleBar_BackRequested(TitleBar sender, object args)
    {
        ViewModel.GoBackCommand.Execute(null);
    }

    private void GlobalSearchBox_SearchTextChanged(object? sender, string searchText)
    {
        ViewModel.SearchQuery = searchText;
    }

    private void RootNavigationView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag && Enum.TryParse(tag, out AppPageKey pageKey))
        {
            ViewModel.NavigateTo(pageKey);
        }
    }

    private void OnNavigated(object? sender, AppPageKey pageKey)
    {
        string targetTag = pageKey.ToString();
        if (TrySelectNavigationItem(RootNavigationView.MenuItems, targetTag))
        {
            return;
        }

        TrySelectNavigationItem(RootNavigationView.FooterMenuItems, targetTag);
    }

    private bool TrySelectNavigationItem(IList<object> items, string targetTag)
    {
        foreach (object item in items)
        {
            if (item is NavigationViewItem navItem && string.Equals(navItem.Tag?.ToString(), targetTag, StringComparison.Ordinal))
            {
                RootNavigationView.SelectedItem = navItem;
                return true;
            }
        }

        return false;
    }

    private void TrayShowWindow_Click(object sender, RoutedEventArgs e)
    {
        ShowAndFocus();
    }

    private void TrayExit_Click(object sender, RoutedEventArgs e)
    {
        App.Current.ExitApplication();
    }
}
