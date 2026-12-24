using Microsoft.Extensions.DependencyInjection;
using SimpleAudio.App.Tray;
using SimpleAudio.App.ViewModels;
using SimpleAudio.Audio.Windows;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Profiles;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.App.Services;

/// <summary>
/// Centralized Composition Root configuring all Core, Windows WASAPI/ASIO engine, navigation, tray, and MVVM registrations.
/// </summary>
public static class ServiceCollectionExtensions
{
    private const string AppDataFolderName = "SimpleAudio";
    private const string ProfilesFileName = "profiles.json";
    private const string SettingsFileName = "settings.json";

    public static IServiceCollection AddSimpleAudioServices(this IServiceCollection services)
    {
        services.AddLogging();

        // Core domain state (Single source of truth populated live by WindowsAudioEngineService on startup)
        services.AddSingleton(_ => new AudioRoutingStateStore(RoutingSnapshot.Empty));
        services.AddSingleton<IRoutingController>(sp => sp.GetRequiredService<AudioRoutingStateStore>());
        services.AddSingleton<IVolumeController>(sp => sp.GetRequiredService<AudioRoutingStateStore>());

        // Profile storage in %LocalAppData%\SimpleAudio\profiles.json
        services.AddSingleton<IProfileStore>(_ =>
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profilesFile = Path.Combine(appData, AppDataFolderName, ProfilesFileName);
            return new JsonFileProfileStore(profilesFile);
        });
        services.AddSingleton<ProfileCoordinatorService>();

        // Persisted engine/UI settings in %LocalAppData%\SimpleAudio\settings.json
        services.AddSingleton<ISettingsStore>(_ =>
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string settingsFile = Path.Combine(appData, AppDataFolderName, SettingsFileName);
            return new Core.Settings.JsonFileSettingsStore(settingsFile);
        });
        services.AddSingleton<AppSettingsCoordinator>();

        // Real Windows 11 WASAPI / CoreAudio / ASIO / Startup engine adapters
        services.AddWindowsAudioEngine();

        // UI infrastructure services
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<DispatcherQueueUiDispatcher>();
        services.AddSingleton<IUiDispatcher>(sp => sp.GetRequiredService<DispatcherQueueUiDispatcher>());
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ISystemLauncher, WindowsSystemLauncher>();
        services.AddSingleton<IAppRestartPreparer, AppRestartPreparer>();
        services.AddSingleton<IAppUpdateService, VelopackAppUpdateService>();
        services.AddSingleton<TrayFlyoutController>();

        // MVVM ViewModels (Singletons preserve live subscriptions and smooth 30-60 FPS meter state across navigation)
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<MixerViewModel>();
        services.AddSingleton<DevicesViewModel>();
        services.AddSingleton<ProfilesViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<QuickVolumeFlyoutViewModel>();

        return services;
    }
}
