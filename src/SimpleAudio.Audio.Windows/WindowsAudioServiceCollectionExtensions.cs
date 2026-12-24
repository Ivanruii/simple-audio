using Microsoft.Extensions.DependencyInjection;
using SimpleAudio.Audio.Windows.Clock;
using SimpleAudio.Audio.Windows.Dsp;
using SimpleAudio.Audio.Windows.Metering;
using SimpleAudio.Audio.Windows.SystemIntegration;
using SimpleAudio.Audio.Windows.Wasapi;
using SimpleAudio.Core.Abstractions;

namespace SimpleAudio.Audio.Windows;

/// <summary>
/// Registers the Windows WASAPI / CoreAudio / ASIO engine adapters against <see cref="SimpleAudio.Core"/> ports.
/// </summary>
public static class WindowsAudioServiceCollectionExtensions
{
    public static IServiceCollection AddWindowsAudioEngine(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<WasapiDeviceDiscoveryService>();
        services.AddSingleton<IDeviceDiscoveryService>(sp => sp.GetRequiredService<WasapiDeviceDiscoveryService>());

        services.AddSingleton<WasapiAudioSessionService>();
        services.AddSingleton<IAudioSessionService>(sp => sp.GetRequiredService<WasapiAudioSessionService>());
        services.AddSingleton<WindowsPerAppAudioRouter>();
        services.AddSingleton<EqualizerApoGainBoostAdapter>();

        services.AddSingleton<WindowsAudioMeterFeed>();
        services.AddSingleton<IAudioMeterFeed>(sp => sp.GetRequiredService<WindowsAudioMeterFeed>());

        services.AddSingleton<WindowsAudioEngineService>();
        services.AddSingleton<IAudioEngineService>(sp => sp.GetRequiredService<WindowsAudioEngineService>());
        services.AddSingleton<IMasterClockService>(sp => sp.GetRequiredService<WindowsAudioEngineService>());

        services.AddSingleton<IStartupRegistrationService, WindowsStartupRegistrationService>();

        return services;
    }
}
