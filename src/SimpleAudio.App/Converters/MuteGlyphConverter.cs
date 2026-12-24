using Microsoft.UI.Xaml.Data;

namespace SimpleAudio.App.Converters;

/// <summary>
/// Maps a mute boolean to monochrome Segoe Fluent Icons glyphs (Volume vs Mute).
/// </summary>
public sealed class MuteGlyphConverter : IValueConverter
{
    private const string VolumeGlyph = "\uE767";
    private const string MuteGlyph = "\uE74F";

    public object Convert(object value, Type targetType, object parameter, string language)
    {
        bool isMuted = value is bool muted && muted;
        return isMuted ? MuteGlyph : VolumeGlyph;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
