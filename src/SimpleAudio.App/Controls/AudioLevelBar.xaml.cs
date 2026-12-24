using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace SimpleAudio.App.Controls;

/// <summary>
/// Lightweight 3px Windows 11 audio activity bar driven by <see cref="ScaleTransform"/> to avoid layout passes at 30-60 FPS.
/// Uses the Windows System Accent brush normally and switches to the system critical brush only on clipping.
/// </summary>
public sealed partial class AudioLevelBar : UserControl
{
    private const double MinLevel = 0.0;
    private const double MaxLevel = 1.0;
    private const double MutedScale = 0.0;
    private const string CriticalBrushResourceKey = "SystemFillColorCriticalBrush";
    private const string AccentBrushResourceKey = "AccentFillColorDefaultBrush";

    public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
        nameof(Level),
        typeof(double),
        typeof(AudioLevelBar),
        new PropertyMetadata(MinLevel, OnVisualPropertyChanged));

    public static readonly DependencyProperty IsClippingProperty = DependencyProperty.Register(
        nameof(IsClipping),
        typeof(bool),
        typeof(AudioLevelBar),
        new PropertyMetadata(false, OnVisualPropertyChanged));

    public static readonly DependencyProperty IsMutedProperty = DependencyProperty.Register(
        nameof(IsMuted),
        typeof(bool),
        typeof(AudioLevelBar),
        new PropertyMetadata(false, OnVisualPropertyChanged));

    public AudioLevelBar()
    {
        InitializeComponent();
        UpdateVisual();
    }

    public double Level
    {
        get => (double)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public bool IsClipping
    {
        get => (bool)GetValue(IsClippingProperty);
        set => SetValue(IsClippingProperty, value);
    }

    public bool IsMuted
    {
        get => (bool)GetValue(IsMutedProperty);
        set => SetValue(IsMutedProperty, value);
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioLevelBar bar)
        {
            bar.UpdateVisual();
        }
    }

    private void UpdateVisual()
    {
        double clamped = Math.Clamp(Level, MinLevel, MaxLevel);
        FillScale.ScaleX = IsMuted ? MutedScale : clamped;

        string brushKey = IsClipping
            ? CriticalBrushResourceKey
            : AccentBrushResourceKey;

        if (Application.Current.Resources.TryGetValue(brushKey, out object? resource) && resource is Brush brush)
        {
            FillBorder.Background = brush;
        }
    }
}
