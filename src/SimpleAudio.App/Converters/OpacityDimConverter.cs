using Microsoft.UI.Xaml.Data;

namespace SimpleAudio.App.Converters;

/// <summary>
/// Reduces opacity of non-matching source rows when an output route highlight filter is active.
/// </summary>
public sealed class OpacityDimConverter : IValueConverter
{
    private const double DefaultDimmedOpacity = 0.38;
    private const double FullOpacity = 1.0;

    public double DimmedOpacity { get; set; } = DefaultDimmedOpacity;

    public object Convert(object value, Type targetType, object parameter, string language)
    {
        bool isDimmed = value is bool dimmed && dimmed;
        return isDimmed ? DimmedOpacity : FullOpacity;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
