using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace SimpleAudio.App.Controls;

/// <summary>
/// Native Windows 11 pill search input for TitleBar with left magnifying glass icon and a focus-only bottom accent bar.
/// </summary>
public sealed partial class TitleBarSearchBox : UserControl
{
    private const string DefaultPlaceholderText = "Buscar una configuración";
    private const string ActiveInputBrushKey = "ControlFillColorInputActiveBrush";
    private const string SecondaryFillBrushKey = "ControlFillColorSecondaryBrush";
    private const string DefaultFillBrushKey = "ControlFillColorDefaultBrush";

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(TitleBarSearchBox),
        new PropertyMetadata(string.Empty, OnTextPropertyChanged));

    public static readonly DependencyProperty PlaceholderTextProperty = DependencyProperty.Register(
        nameof(PlaceholderText),
        typeof(string),
        typeof(TitleBarSearchBox),
        new PropertyMetadata(DefaultPlaceholderText, OnPlaceholderPropertyChanged));

    private bool _isFocused;
    private bool _isPointerOver;
    private bool _isUpdatingText;

    public TitleBarSearchBox()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => UpdatePillSurface();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string PlaceholderText
    {
        get => (string)GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    public event EventHandler<string>? SearchTextChanged;

    private static void OnTextPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TitleBarSearchBox control && !control._isUpdatingText)
        {
            string next = e.NewValue as string ?? string.Empty;
            if (!string.Equals(control.SearchInput.Text, next, StringComparison.Ordinal))
            {
                control._isUpdatingText = true;
                try
                {
                    control.SearchInput.Text = next;
                }
                finally
                {
                    control._isUpdatingText = false;
                }
            }
        }
    }

    private static void OnPlaceholderPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TitleBarSearchBox control)
        {
            control.SearchInput.PlaceholderText = e.NewValue as string ?? string.Empty;
        }
    }

    private void PillBorder_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOver = true;
        UpdatePillSurface();
    }

    private void PillBorder_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerOver = false;
        UpdatePillSurface();
    }

    private void PillBorder_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        SearchInput.Focus(FocusState.Pointer);
    }

    private void SearchInput_GotFocus(object sender, RoutedEventArgs e)
    {
        _isFocused = true;
        FocusAccentBar.Visibility = Visibility.Visible;
        UpdatePillSurface();
    }

    private void SearchInput_LostFocus(object sender, RoutedEventArgs e)
    {
        _isFocused = false;
        FocusAccentBar.Visibility = Visibility.Collapsed;
        UpdatePillSurface();
    }

    private void SearchInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingText)
        {
            return;
        }

        _isUpdatingText = true;
        try
        {
            Text = SearchInput.Text;
            SearchTextChanged?.Invoke(this, SearchInput.Text);
        }
        finally
        {
            _isUpdatingText = false;
        }
    }

    private void UpdatePillSurface()
    {
        string brushKey = _isFocused
            ? ActiveInputBrushKey
            : _isPointerOver
                ? SecondaryFillBrushKey
                : DefaultFillBrushKey;

        if (Application.Current.Resources.TryGetValue(brushKey, out object? resource) && resource is Brush brush)
        {
            PillBorder.Background = brush;
        }
    }
}
