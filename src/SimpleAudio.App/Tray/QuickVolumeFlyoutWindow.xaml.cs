using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace SimpleAudio.App.Tray;

/// <summary>
/// Borderless Windows 11 Acrylic Quick Sound Flyout anchored above the taskbar notification area.
/// Hosts <see cref="QuickVolumeFlyoutView"/> as a <see cref="Microsoft.UI.Xaml.FrameworkElement"/> root.
/// </summary>
public sealed partial class QuickVolumeFlyoutWindow : Window
{
    private const int FlyoutWidthDip = 360;
    private const int FlyoutHeightDip = 520;
    private const int EdgeMarginPx = 12;
    private const int VerticalMarginMultiplier = 2;
    private const double DefaultRasterScale = 1.0;

    public QuickVolumeFlyoutWindow()
    {
        InitializeComponent();

        AppWindow.IsShownInSwitchers = false;

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
            presenter.SetBorderAndTitleBar(false, false);
        }

        Activated += OnWindowActivated;
    }

    public void ShowAnchoredBottomRight()
    {
        DisplayArea displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        RectInt32 workArea = displayArea.WorkArea;

        double rasterScale = Content?.XamlRoot?.RasterizationScale ?? DefaultRasterScale;
        int widthPx = (int)Math.Round(FlyoutWidthDip * rasterScale);
        int maxAvailableHeight = workArea.Height - (EdgeMarginPx * VerticalMarginMultiplier);
        int heightPx = Math.Min((int)Math.Round(FlyoutHeightDip * rasterScale), maxAvailableHeight);

        int x = workArea.X + workArea.Width - widthPx - EdgeMarginPx;
        int y = workArea.Y + workArea.Height - heightPx - EdgeMarginPx;

        AppWindow.MoveAndResize(new RectInt32(x, y, widthPx, heightPx));
        AppWindow.Show();
        Activate();
    }

    public void HideFlyout()
    {
        AppWindow.Hide();
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            HideFlyout();
        }
    }
}
