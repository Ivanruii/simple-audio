using Microsoft.UI.Xaml.Controls;
using SimpleAudio.App.ViewModels;

namespace SimpleAudio.App.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; }

    public SettingsPage()
    {
        ViewModel = App.Current.GetService<SettingsViewModel>();
        InitializeComponent();
    }
}
