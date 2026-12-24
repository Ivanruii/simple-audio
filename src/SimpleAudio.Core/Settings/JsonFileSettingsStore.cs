using System.Text.Json;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Settings;

/// <summary>
/// Atomic JSON file implementation of <see cref="ISettingsStore"/> using AOT-safe System.Text.Json source generation.
/// </summary>
public sealed class JsonFileSettingsStore : ISettingsStore, IDisposable
{
    private const int CurrentSchemaVersion = 1;
    private const int InitialConcurrencyCount = 1;
    private const int MaxConcurrencyCount = 1;
    private const bool DefaultAutoCheckForUpdates = true;
    private const string TempFileExtension = ".tmp";
    private const string EmptySettingsMessage = "Settings document is empty.";

    private readonly string _filePath;
    private readonly SemaphoreSlim _ioGate = new(InitialConcurrencyCount, MaxConcurrencyCount);

    public JsonFileSettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
    }

    public async Task<OperationResult<AudioEngineSettings>> LoadAsync(
        CancellationToken cancellationToken = default)
    {
        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task<OperationResult> SaveAsync(
        AudioEngineSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        OperationResult validation = settings.Validate();
        if (validation.IsFailure)
        {
            return validation;
        }

        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await WriteAtomicAsync(settings, cancellationToken).ConfigureAwait(false);
            return OperationResult.Success();
        }
        catch (IOException ex)
        {
            return OperationResult.Failure(
                AudioErrorCode.EngineFault,
                AudioErrorKeys.SettingsSaveFailed,
                ex.Message);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public void Dispose() => _ioGate.Dispose();

    private async Task<OperationResult<AudioEngineSettings>> LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return OperationResult.Success(new AudioEngineSettings());
        }

        try
        {
            await using FileStream stream = File.OpenRead(_filePath);
            AudioEngineSettingsDto? dto = await JsonSerializer.DeserializeAsync(
                stream,
                AudioSettingsJsonContext.Default.AudioEngineSettingsDto,
                cancellationToken).ConfigureAwait(false);

            if (dto is null)
            {
                return OperationResult.Failure<AudioEngineSettings>(
                    AudioErrorCode.InvalidFormat,
                    AudioErrorKeys.SettingsFileCorrupted,
                    EmptySettingsMessage);
            }

            AudioEngineSettings settings = new()
            {
                SampleRateHz = dto.SampleRateHz,
                BufferSizeSamples = dto.BufferSizeSamples,
                ClockSyncMode = dto.ClockSyncMode,
                AutoReconnectUsb = dto.AutoReconnectUsb,
                LaunchOnStartupMinimized = dto.LaunchOnStartupMinimized,
                ShowLevelMeters = dto.ShowLevelMeters,
                IsAdvancedMixerMode = dto.IsAdvancedMixerMode,
                AutoCheckForUpdates = dto.AutoCheckForUpdates ?? DefaultAutoCheckForUpdates,
                GainBoostMode = dto.GainBoostMode ?? GainBoostBackendMode.Automatic,
            };

            OperationResult validation = settings.Validate();
            if (validation.IsFailure)
            {
                return OperationResult.Failure<AudioEngineSettings>(
                    validation.Error?.Code ?? AudioErrorCode.InvalidFormat,
                    validation.Error?.MessageKey ?? AudioErrorKeys.SettingsFileCorrupted,
                    validation.Error?.Details);
            }

            return OperationResult.Success(settings);
        }
        catch (JsonException ex)
        {
            return OperationResult.Failure<AudioEngineSettings>(
                AudioErrorCode.InvalidFormat,
                AudioErrorKeys.SettingsFileCorrupted,
                ex.Message);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<AudioEngineSettings>(
                AudioErrorCode.InvalidFormat,
                AudioErrorKeys.SettingsFileCorrupted,
                ex.Message);
        }
        catch (IOException ex)
        {
            return OperationResult.Failure<AudioEngineSettings>(
                AudioErrorCode.EngineFault,
                AudioErrorKeys.SettingsLoadFailed,
                ex.Message);
        }
    }

    private async Task WriteAtomicAsync(AudioEngineSettings settings, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        AudioEngineSettingsDto dto = new(
            CurrentSchemaVersion,
            settings.SampleRateHz,
            settings.BufferSizeSamples,
            settings.ClockSyncMode,
            settings.AutoReconnectUsb,
            settings.LaunchOnStartupMinimized,
            settings.ShowLevelMeters,
            settings.IsAdvancedMixerMode,
            settings.AutoCheckForUpdates,
            settings.GainBoostMode);

        string tempPath = $"{_filePath}.{Guid.NewGuid():N}{TempFileExtension}";

        try
        {
            await using (FileStream stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    dto,
                    AudioSettingsJsonContext.Default.AudioEngineSettingsDto,
                    cancellationToken).ConfigureAwait(false);

                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
