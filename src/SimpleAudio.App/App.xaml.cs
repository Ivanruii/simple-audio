using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using SimpleAudio.App.Services;
using SimpleAudio.Core.Abstractions;

namespace SimpleAudio.App;

public sealed partial class App : Application
{
    private const string MinimizedArgument = "--minimized";
    private const string AppDataFolderName = "SimpleAudio";
    private const string CrashLogFileName = "crash.log";
    private const string UiCrashCategory = "WinUI.UnhandledException";
    private const string DomainCrashCategory = "AppDomain.UnhandledException";
    private const string TaskCrashCategory = "TaskScheduler.UnobservedTaskException";

    private readonly ServiceProvider _serviceProvider;
    private MainWindow? _mainWindow;

    public App()
    {
        InitializeComponent();

        UnhandledException += OnAppUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        ServiceCollection services = new();
        services.AddSimpleAudioServices();
        _serviceProvider = services.BuildServiceProvider();
    }

    public static new App Current => (App)Application.Current;

    internal T GetService<T>() where T : notnull => _serviceProvider.GetRequiredService<T>();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _mainWindow = new MainWindow(
            _serviceProvider.GetRequiredService<ViewModels.ShellViewModel>(),
            _serviceProvider.GetRequiredService<ViewModels.MixerViewModel>(),
            _serviceProvider.GetRequiredService<INavigationService>(),
            _serviceProvider.GetRequiredService<DispatcherQueueUiDispatcher>(),
            _serviceProvider.GetRequiredService<IAudioMeterFeed>(),
            _serviceProvider.GetRequiredService<IAudioEngineService>(),
            _serviceProvider.GetRequiredService<Tray.TrayFlyoutController>());

        bool startMinimized = Environment.GetCommandLineArgs()
            .Any(static arg => string.Equals(arg, MinimizedArgument, StringComparison.OrdinalIgnoreCase));

        if (startMinimized)
        {
            _mainWindow.AppWindow.Hide();
        }
        else
        {
            _mainWindow.Activate();
        }

        _ = InitializeAudioEngineAsync();
    }

    internal void ExitApplication()
    {
        _mainWindow?.PrepareForExit();
        _serviceProvider.Dispose();
        Exit();
    }

    private async Task InitializeAudioEngineAsync()
    {
        try
        {
            ProfileCoordinatorService profileCoordinator = _serviceProvider.GetRequiredService<ProfileCoordinatorService>();
            await profileCoordinator.InitializeAsync();

            IAudioEngineService engineService = _serviceProvider.GetRequiredService<IAudioEngineService>();
            await engineService.StartAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            ILogger<App> logger = _serviceProvider.GetRequiredService<ILogger<App>>();
            LogStartupFailure(logger, ex.Message);
        }
    }

    private void OnAppUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        WriteCrashLogSafe(UiCrashCategory, args.Exception?.ToString() ?? args.Message);
    }

    private void OnDomainUnhandledException(object? sender, System.UnhandledExceptionEventArgs args)
    {
        WriteCrashLogSafe(DomainCrashCategory, args.ExceptionObject?.ToString() ?? string.Empty);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        WriteCrashLogSafe(TaskCrashCategory, args.Exception.ToString());
        args.SetObserved();
    }

    private static void WriteCrashLogSafe(string category, string details)
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string folder = Path.Combine(appData, AppDataFolderName);
            Directory.CreateDirectory(folder);
            string logPath = Path.Combine(folder, CrashLogFileName);
            string entry = $"[{category}] {details}{Environment.NewLine}{Environment.NewLine}";
            File.AppendAllText(logPath, entry);
        }
        catch (IOException)
        {
            // Logging failure must never mask the original exception.
        }
        catch (UnauthorizedAccessException)
        {
            // Logging failure must never mask the original exception.
        }
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Error, Message = "Audio engine startup failed: {ErrorMessage}")]
    private static partial void LogStartupFailure(ILogger logger, string errorMessage);
}
