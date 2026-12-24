using SimpleAudio.App.Services;
using SimpleAudio.App.ViewModels;

namespace SimpleAudio.App.Tray;

/// <summary>
/// Manages the lifecycle and visibility of <see cref="QuickVolumeFlyoutWindow"/> on taskbar icon interaction.
/// </summary>
public sealed class TrayFlyoutController : IDisposable
{
    private readonly QuickVolumeFlyoutViewModel _flyoutViewModel;
    private MainWindow? _mainWindow;
    private QuickVolumeFlyoutWindow? _flyoutWindow;
    private bool _disposed;

    public TrayFlyoutController(QuickVolumeFlyoutViewModel flyoutViewModel)
    {
        ArgumentNullException.ThrowIfNull(flyoutViewModel);
        _flyoutViewModel = flyoutViewModel;

        _flyoutViewModel.OpenMainWindowRequested += OnOpenMainWindowRequested;
        _flyoutViewModel.OpenSettingsRequested += OnOpenSettingsRequested;
    }

    public void AttachMainWindow(MainWindow mainWindow)
    {
        ArgumentNullException.ThrowIfNull(mainWindow);
        _mainWindow = mainWindow;
    }

    public void ToggleFlyout()
    {
        if (_disposed)
        {
            return;
        }

        _flyoutWindow ??= new QuickVolumeFlyoutWindow();

        if (_flyoutWindow.Visible)
        {
            _flyoutWindow.HideFlyout();
        }
        else
        {
            _flyoutWindow.ShowAnchoredBottomRight();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _flyoutViewModel.OpenMainWindowRequested -= OnOpenMainWindowRequested;
        _flyoutViewModel.OpenSettingsRequested -= OnOpenSettingsRequested;
        _flyoutWindow?.Close();
        _flyoutWindow = null;
    }

    private void OnOpenMainWindowRequested(object? sender, EventArgs e)
    {
        _flyoutWindow?.HideFlyout();
        _mainWindow?.ShowAndFocus(AppPageKey.Mixer);
    }

    private void OnOpenSettingsRequested(object? sender, EventArgs e)
    {
        _flyoutWindow?.HideFlyout();
        _mainWindow?.ShowAndFocus(AppPageKey.Settings);
    }
}
