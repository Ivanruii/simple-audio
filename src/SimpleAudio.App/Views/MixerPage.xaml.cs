using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SimpleAudio.App.ViewModels;

namespace SimpleAudio.App.Views;

public sealed partial class MixerPage : Page
{
    private const string DialogTitle = "Fuentes de audio actualizadas";
    private const string DialogContentPrefix = "Se han escaneado las sesiones activas de Windows y los dispositivos de entrada (";
    private const string DialogContentSuffix = " fuentes visibles). Cualquier aplicación que reproduzca audio aparecerá automáticamente en esta lista.";
    private const string DialogCloseButtonText = "Aceptar";

    private readonly ILogger<MixerPage> _logger;

    public MixerViewModel ViewModel { get; }

    public MixerPage()
    {
        ViewModel = App.Current.GetService<MixerViewModel>();
        _logger = App.Current.GetService<ILogger<MixerPage>>();
        InitializeComponent();
    }

    private async void AddSourceButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.RefreshSourcesCommand.ExecuteAsync(null);

            ContentDialog dialog = new()
            {
                Title = DialogTitle,
                Content = $"{DialogContentPrefix}{ViewModel.FilteredSources.Count}{DialogContentSuffix}",
                CloseButtonText = DialogCloseButtonText,
                XamlRoot = XamlRoot,
            };

            await dialog.ShowAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException)
        {
            LogRefreshDialogFailed(_logger, ex.Message);
        }
    }

    [LoggerMessage(EventId = 2101, Level = LogLevel.Warning, Message = "Failed to refresh mixer sources or display dialog: {ErrorMessage}")]
    private static partial void LogRefreshDialogFailed(ILogger logger, string errorMessage);
}
