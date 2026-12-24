using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace SimpleAudio.App.Controls;

/// <summary>
/// Lightweight dual 3px vertical stereo meter driven by <see cref="ScaleTransform"/> to avoid layout passes at 30-60 FPS.
/// Uses the Windows System Accent brush normally and switches to the system critical brush only on clipping.
/// </summary>
public sealed partial class VerticalStereoLevelMeter : UserControl
{
    private const double MinLevel = 0.0;
    private const double MaxLevel = 1.0;
    private const double MutedScale = 0.0;
    private const string CriticalBrushResourceKey = "SystemFillColorCriticalBrush";
    private const string AccentBrushResourceKey = "AccentFillColorDefaultBrush";

    public static readonly DependencyProperty LeftLevelProperty = DependencyProperty.Register(
        nameof(LeftLevel),
        typeof(double),
        typeof(VerticalStereoLevelMeter),
        new PropertyMetadata(MinLevel, OnVisualPropertyChanged));

    public static readonly DependencyProperty RightLevelProperty = DependencyProperty.Register(
        nameof(RightLevel),
        typeof(double),
        typeof(VerticalStereoLevelMeter),
        new PropertyMetadata(MinLevel, OnVisualPropertyChanged));

    public static readonly DependencyProperty IsClippingProperty = DependencyProperty.Register(
        nameof(IsClipping),
        typeof(bool),
        typeof(VerticalStereoLevelMeter),
        new PropertyMetadata(false, OnVisualPropertyChanged));

    public static readonly DependencyProperty IsMutedProperty = DependencyProperty.Register(
        nameof(IsMuted),
        typeof(bool),
        typeof(VerticalStereoLevelMeter),
        new PropertyMetadata(false, OnVisualPropertyChanged));

    public VerticalStereoLevelMeter()
    {
        InitializeComponent();
        UpdateVisual();
    }

    public double LeftLevel
    {
        get => (double)GetValue(LeftLevelProperty);
        set => SetValue(LeftLevelProperty, value);
    }

    public double RightLevel
    {
        get => (double)GetValue(RightLevelProperty);
        set => SetValue(RightLevelProperty, value);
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
        if (d is VerticalStereoLevelMeter meter)
        {
            meter.UpdateVisual();
        }
    }

    private void UpdateVisual()
    {
        LeftFillScale.ScaleY = IsMuted ? MutedScale : Math.Clamp(LeftLevel, MinLevel, MaxLevel);
        RightFillScale.ScaleY = IsMuted ? MutedScale : Math.Clamp(RightLevel, MinLevel, MaxLevel);

        string brushKey = IsClipping
            ? CriticalBrushResourceKey
            : AccentBrushResourceKey;

        if (Application.Current.Resources.TryGetValue(brushKey, out object? resource) && resource is Brush brush)
        {
            LeftFillBorder.Background = brush;
            RightFillBorder.Background = brush;
        }
    }
}
