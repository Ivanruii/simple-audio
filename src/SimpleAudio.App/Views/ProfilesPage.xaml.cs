using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using SimpleAudio.App.ViewModels;
using SimpleAudio.Core.Profiles;

namespace SimpleAudio.App.Views;

public sealed partial class ProfilesPage : Page
{
    private const double DialogFieldSpacing = 12.0;
    private const double IconSectionSpacing = 6.0;
    private const double IconGridSpacing = 6.0;
    private const double IconButtonWidth = 44.0;
    private const double IconButtonHeight = 36.0;
    private const double IconGlyphFontSize = 16.0;
    private const int IconGridColumnCount = 5;
    private const int CeilingRoundingOffset = 1;
    private const int StartIndex = 0;

    private const string NameHeader = "Nombre del perfil";
    private const string NamePlaceholder = "Por ejemplo: Streaming nocturno";
    private const string DescriptionHeader = "Descripción (opcional)";
    private const string DescriptionPlaceholder = "Resumen de rutas y volúmenes";
    private const string IconHeader = "Icono";
    private const string DialogTitle = "Guardar estado actual";
    private const string SaveButtonText = "Guardar";
    private const string CancelButtonText = "Cancelar";

    private const string DefaultIconLabel = "Volumen";
    private const string HeadphonesIconGlyph = "\uE7F6";
    private const string HeadphonesIconLabel = "Auriculares";
    private const string SpeakersIconGlyph = "\uE7F5";
    private const string SpeakersIconLabel = "Altavoces";
    private const string MicrophoneIconGlyph = "\uE720";
    private const string MicrophoneIconLabel = "Micrófono";
    private const string GamingIconGlyph = "\uE7FC";
    private const string GamingIconLabel = "Juego";
    private const string MusicIconGlyph = "\uE8D6";
    private const string MusicIconLabel = "Música";
    private const string MeetingIconGlyph = "\uE714";
    private const string MeetingIconLabel = "Reunión";
    private const string NightIconGlyph = "\uE708";
    private const string NightIconLabel = "Noche";
    private const string FavoriteIconGlyph = "\uE734";
    private const string FavoriteIconLabel = "Favorito";
    private const string MixerIconGlyph = "\uE9E9";
    private const string MixerIconLabel = "Mezclador";

    private static readonly Thickness s_zeroPadding = new(StartIndex);
    private static readonly IReadOnlyList<ProfileIconOption> s_iconOptions =
    [
        new(AudioProfile.DefaultIconGlyph, DefaultIconLabel),
        new(HeadphonesIconGlyph, HeadphonesIconLabel),
        new(SpeakersIconGlyph, SpeakersIconLabel),
        new(MicrophoneIconGlyph, MicrophoneIconLabel),
        new(GamingIconGlyph, GamingIconLabel),
        new(MusicIconGlyph, MusicIconLabel),
        new(MeetingIconGlyph, MeetingIconLabel),
        new(NightIconGlyph, NightIconLabel),
        new(FavoriteIconGlyph, FavoriteIconLabel),
        new(MixerIconGlyph, MixerIconLabel),
    ];

    private readonly ILogger<ProfilesPage> _logger;

    public ProfilesViewModel ViewModel { get; }

    public ProfilesPage()
    {
        ViewModel = App.Current.GetService<ProfilesViewModel>();
        _logger = App.Current.GetService<ILogger<ProfilesPage>>();
        InitializeComponent();
    }

    private async void SaveCurrentStateButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            TextBox nameBox = new()
            {
                Header = NameHeader,
                PlaceholderText = NamePlaceholder,
            };

            TextBox descBox = new()
            {
                Header = DescriptionHeader,
                PlaceholderText = DescriptionPlaceholder,
            };

            string selectedIconGlyph = AudioProfile.DefaultIconGlyph;
            StackPanel iconSection = BuildIconPickerSection(
                selectedIconGlyph,
                glyph => selectedIconGlyph = glyph);

            StackPanel panel = new() { Spacing = DialogFieldSpacing };
            panel.Children.Add(nameBox);
            panel.Children.Add(descBox);
            panel.Children.Add(iconSection);

            ContentDialog dialog = new()
            {
                Title = DialogTitle,
                Content = panel,
                PrimaryButtonText = SaveButtonText,
                CloseButtonText = CancelButtonText,
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = XamlRoot,
            };

            ContentDialogResult result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(nameBox.Text))
            {
                await ViewModel.SaveCurrentStateAsync(nameBox.Text, descBox.Text, selectedIconGlyph);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or COMException)
        {
            LogSaveProfileDialogFailed(_logger, ex.Message);
        }
    }

    private static StackPanel BuildIconPickerSection(
        string initialGlyph,
        Action<string> onIconSelected)
    {
        TextBlock header = new() { Text = IconHeader };

        Grid iconGrid = new()
        {
            ColumnSpacing = IconGridSpacing,
            RowSpacing = IconGridSpacing,
        };

        for (int column = StartIndex; column < IconGridColumnCount; column++)
        {
            iconGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        int rowCount = (s_iconOptions.Count + IconGridColumnCount - CeilingRoundingOffset) / IconGridColumnCount;
        for (int row = StartIndex; row < rowCount; row++)
        {
            iconGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        List<ToggleButton> buttons = new(s_iconOptions.Count);
        for (int index = StartIndex; index < s_iconOptions.Count; index++)
        {
            ProfileIconOption option = s_iconOptions[index];
            ToggleButton button = new()
            {
                Width = IconButtonWidth,
                Height = IconButtonHeight,
                Padding = s_zeroPadding,
                IsChecked = string.Equals(option.Glyph, initialGlyph, StringComparison.Ordinal),
                Content = new FontIcon
                {
                    Glyph = option.Glyph,
                    FontSize = IconGlyphFontSize,
                },
            };

            ToolTipService.SetToolTip(button, option.Label);
            AutomationProperties.SetName(button, option.Label);

            button.Click += (_, _) =>
            {
                foreach (ToggleButton other in buttons)
                {
                    other.IsChecked = ReferenceEquals(other, button);
                }

                onIconSelected(option.Glyph);
            };

            Grid.SetRow(button, index / IconGridColumnCount);
            Grid.SetColumn(button, index % IconGridColumnCount);
            buttons.Add(button);
            iconGrid.Children.Add(button);
        }

        StackPanel section = new() { Spacing = IconSectionSpacing };
        section.Children.Add(header);
        section.Children.Add(iconGrid);
        return section;
    }

    [LoggerMessage(EventId = 2103, Level = LogLevel.Warning, Message = "Failed to save profile from dialog: {ErrorMessage}")]
    private static partial void LogSaveProfileDialogFailed(ILogger logger, string errorMessage);

    private sealed record ProfileIconOption(string Glyph, string Label);
}
