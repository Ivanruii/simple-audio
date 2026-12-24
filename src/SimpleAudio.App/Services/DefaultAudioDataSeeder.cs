using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;

namespace SimpleAudio.App.Services;

/// <summary>
/// Provides the single standard starter profile persisted on first launch when no user profiles exist yet.
/// </summary>
public static class DefaultAudioDataSeeder
{
    private const string DefaultProfileIdValue = "default";
    private const string DefaultProfileName = "Predeterminado";
    private const string DefaultProfileDescription = "Configuración estándar de audio";
    private const int StandardOutputVolumePercent = 80;

    public static readonly ProfileId DefaultProfileId = new(DefaultProfileIdValue);

    public static IReadOnlyList<AudioProfile> CreateDefaultProfiles()
    {
        return
        [
            new AudioProfile
            {
                Id = DefaultProfileId,
                Name = DefaultProfileName,
                Description = DefaultProfileDescription,
                IconGlyph = AudioProfile.DefaultIconGlyph,
                MasterClockBusId = OutputBusId.A1,
                Outputs =
                [
                    new OutputProfileEntry(OutputBusId.A1, StandardOutputVolumePercent, IsMuted: false, IsEnabled: true),
                    new OutputProfileEntry(OutputBusId.A2, StandardOutputVolumePercent, IsMuted: false, IsEnabled: true),
                    new OutputProfileEntry(OutputBusId.B1, StandardOutputVolumePercent, IsMuted: false, IsEnabled: true),
                ],
                Sources = [],
            },
        ];
    }
}
