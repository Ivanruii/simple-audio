using System.Globalization;
using System.Text;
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
    private const string MainWindowInitCrashCategory = "MainWindow.InitializeComponent";
    private const string DomainCrashCategory = "AppDomain.UnhandledException";
    private const string TaskCrashCategory = "TaskScheduler.UnobservedTaskException";
    private const string MessageLabel = "Message";
    private const string HResultLabel = "HResult";
    private const string ExceptionLabel = "Exception";
    private const string InnerExceptionLabel = "InnerException";
    private const string HexFormat = "X8";
    private const string NoneValue = "(none)";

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

    internal void PrepareForUpdateRestart()
    {
        _mainWindow?.PrepareForExit();
    }

    private async Task InitializeAudioEngineAsync()
    {
        try
        {
            ProfileCoordinatorService profileCoordinator = _serviceProvider.GetRequiredService<ProfileCoordinatorService>();
            await profileCoordinator.InitializeAsync();

            AppSettingsCoordinator settingsCoordinator = _serviceProvider.GetRequiredService<AppSettingsCoordinator>();
            await settingsCoordinator.InitializeAsync();

            IAudioEngineService engineService = _serviceProvider.GetRequiredService<IAudioEngineService>();
            await engineService.StartAsync();

            if (engineService.CurrentSettings.AutoCheckForUpdates)
            {
                _ = CheckForUpdatesOnStartupAsync();
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            ILogger<App> logger = _serviceProvider.GetRequiredService<ILogger<App>>();
            LogStartupFailure(logger, ex.Message);
        }
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
        try
        {
            IAppUpdateService updateService = _serviceProvider.GetRequiredService<IAppUpdateService>();
            _ = await updateService.CheckForUpdatesAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException or TaskCanceledException)
        {
            ILogger<App> logger = _serviceProvider.GetRequiredService<ILogger<App>>();
            LogStartupUpdateCheckFailure(logger, ex.Message);
        }
    }

    private void OnAppUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        WriteCrashLogSafe(UiCrashCategory, FormatExceptionDetails(args.Exception, args.Message));
    }

    private void OnDomainUnhandledException(object? sender, System.UnhandledExceptionEventArgs args)
    {
        Exception? exception = args.ExceptionObject as Exception;
        string details = exception is not null
            ? FormatExceptionDetails(exception, exception.Message)
            : args.ExceptionObject?.ToString() ?? NoneValue;

        WriteCrashLogSafe(DomainCrashCategory, details);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        WriteCrashLogSafe(TaskCrashCategory, FormatExceptionDetails(args.Exception, args.Exception.Message));
        args.SetObserved();
    }

    internal static void LogMainWindowInitFailure(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        WriteCrashLogSafe(MainWindowInitCrashCategory, FormatExceptionDetails(exception, exception.Message));
    }

    private static string FormatExceptionDetails(Exception? exception, string? message)
    {
        StringBuilder builder = new();
        _ = builder.Append(MessageLabel).Append(": ").AppendLine(string.IsNullOrWhiteSpace(message) ? NoneValue : message);

        if (exception is not null)
        {
            _ = builder.Append(HResultLabel).Append(": 0x").AppendLine(exception.HResult.ToString(HexFormat, CultureInfo.InvariantCulture));
            _ = builder.Append(ExceptionLabel).Append(": ").AppendLine(exception.ToString());

            Exception? inner = exception.InnerException;
            while (inner is not null)
            {
                _ = builder.Append(InnerExceptionLabel).Append(" (0x").Append(inner.HResult.ToString(HexFormat, CultureInfo.InvariantCulture)).Append("): ").AppendLine(inner.ToString());
                inner = inner.InnerException;
            }
        }

        return builder.ToString().TrimEnd();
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

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "Startup update check failed: {ErrorMessage}")]
    private static partial void LogStartupUpdateCheckFailure(ILogger logger, string errorMessage);
}
