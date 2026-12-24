using Microsoft.UI.Xaml.Controls;
using SimpleAudio.App.ViewModels;

namespace SimpleAudio.App.Tray;

public sealed partial class QuickVolumeFlyoutView : UserControl
{
    public QuickVolumeFlyoutViewModel ViewModel { get; }

    public QuickVolumeFlyoutView()
    {
        ViewModel = App.Current.GetService<QuickVolumeFlyoutViewModel>();
        InitializeComponent();
    }
}
