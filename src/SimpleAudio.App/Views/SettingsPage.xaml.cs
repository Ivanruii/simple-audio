using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SimpleAudio.App.ViewModels;

namespace SimpleAudio.App.Views;

public sealed partial class SettingsPage : Page
{
    private const string AccentUpdateIconState = "AccentUpdateIcon";
    private const string NeutralUpdateIconState = "NeutralUpdateIcon";

    public SettingsViewModel ViewModel { get; }

    public SettingsPage()
    {
        ViewModel = App.Current.GetService<SettingsViewModel>();
        InitializeComponent();

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        UpdateIconVisualState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(SettingsViewModel.IsUpdateIconAccent), StringComparison.Ordinal))
        {
            UpdateIconVisualState();
        }
    }

    private void UpdateIconVisualState()
    {
        string targetState = ViewModel.IsUpdateIconAccent ? AccentUpdateIconState : NeutralUpdateIconState;
        _ = VisualStateManager.GoToState(this, targetState, useTransitions: false);
    }
}
