using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SimpleAudio.App.ViewModels;

namespace SimpleAudio.App.Views;

public sealed partial class DevicesPage : Page
{
    private const string DialogTitle = "Dispositivos de audio actualizados";
    private const string DialogContentPrefix = "Se ha actualizado el inventario WASAPI de Windows (";
    private const string DialogContentMiddle = " salidas y ";
    private const string DialogContentSuffix = " entradas visibles). Conecta un nuevo USB o instala un cable virtual para detectarlo automáticamente.";
    private const string DialogCloseButtonText = "Aceptar";

    private readonly ILogger<DevicesPage> _logger;

    public DevicesViewModel ViewModel { get; }

    public DevicesPage()
    {
        ViewModel = App.Current.GetService<DevicesViewModel>();
        _logger = App.Current.GetService<ILogger<DevicesPage>>();
        InitializeComponent();
    }

    private async void AddDeviceButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.RefreshDevicesCommand.ExecuteAsync(null);

            ContentDialog dialog = new()
            {
                Title = DialogTitle,
                Content = $"{DialogContentPrefix}{ViewModel.FilteredOutputs.Count}{DialogContentMiddle}{ViewModel.FilteredInputs.Count}{DialogContentSuffix}",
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

    [LoggerMessage(EventId = 2102, Level = LogLevel.Warning, Message = "Failed to refresh audio devices or display dialog: {ErrorMessage}")]
    private static partial void LogRefreshDialogFailed(ILogger logger, string errorMessage);
}
