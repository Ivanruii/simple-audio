namespace SimpleAudio.Core.Models;

/// <summary>
/// Centralized localizable message keys for typed <see cref="AudioError"/> failures across all layers.
/// </summary>
public static class AudioErrorKeys
{
    public const string SourceNotFound = "Error.SourceNotFound";
    public const string SourceUnavailable = "Error.SourceUnavailable";
    public const string OutputNotFound = "Error.OutputNotFound";
    public const string OutputUnavailable = "Error.OutputUnavailable";
    public const string UnsupportedSampleRate = "Error.UnsupportedSampleRate";
    public const string UnsupportedBufferSize = "Error.UnsupportedBufferSize";
    public const string ProfileNotFound = "Error.ProfileNotFound";
    public const string ProfileSaveFailed = "Error.ProfileSaveFailed";
    public const string ProfileDeleteFailed = "Error.ProfileDeleteFailed";
    public const string ProfileFileCorrupted = "Error.ProfileFileCorrupted";
    public const string ProfileLoadFailed = "Error.ProfileLoadFailed";
    public const string SettingsFileCorrupted = "Error.SettingsFileCorrupted";
    public const string SettingsLoadFailed = "Error.SettingsLoadFailed";
    public const string SettingsSaveFailed = "Error.SettingsSaveFailed";
    public const string EngineDisposed = "Error.EngineDisposed";
    public const string AudioEngineStartFailed = "Error.AudioEngineStartFailed";
    public const string StartupRegistryUnavailable = "Error.StartupRegistryUnavailable";
    public const string ProcessPathUnavailable = "Error.ProcessPathUnavailable";
    public const string StartupRegistryFailed = "Error.StartupRegistryFailed";
    public const string UpdateNotInstalled = "Error.UpdateNotInstalled";
    public const string UpdateNotReady = "Error.UpdateNotReady";
    public const string UpdateCheckFailed = "Error.UpdateCheckFailed";
    public const string UpdateDownloadFailed = "Error.UpdateDownloadFailed";
}
