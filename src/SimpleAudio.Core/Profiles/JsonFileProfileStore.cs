using System.Text.Json;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Profiles;

/// <summary>
/// Atomic JSON file implementation of <see cref="IProfileStore"/> using AOT-safe System.Text.Json source generation.
/// </summary>
public sealed class JsonFileProfileStore : IProfileStore, IDisposable
{
    private const int CurrentSchemaVersion = 1;
    private const int InitialConcurrencyCount = 1;
    private const int MaxConcurrencyCount = 1;
    private const int EmptyCount = 0;
    private const int NotFoundIndex = -1;
    private const string TempFileExtension = ".tmp";

    private readonly string _filePath;
    private readonly SemaphoreSlim _ioGate = new(InitialConcurrencyCount, MaxConcurrencyCount);

    public JsonFileProfileStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
    }

    public async Task<OperationResult<IReadOnlyList<AudioProfile>>> LoadAllAsync(
        CancellationToken cancellationToken = default)
    {
        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadAllCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task<OperationResult> SaveAsync(
        AudioProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            OperationResult<IReadOnlyList<AudioProfile>> loaded =
                await LoadAllCoreAsync(cancellationToken).ConfigureAwait(false);

            List<AudioProfile> profiles = loaded.IsSuccess && loaded.Value is not null
                ? [.. loaded.Value]
                : [];

            int existingIndex = profiles.FindIndex(p => p.Id == profile.Id);
            if (existingIndex != NotFoundIndex)
            {
                profiles[existingIndex] = profile;
            }
            else
            {
                profiles.Add(profile);
            }

            await WriteAtomicAsync(profiles, cancellationToken).ConfigureAwait(false);
            return OperationResult.Success();
        }
        catch (IOException ex)
        {
            return OperationResult.Failure(
                AudioErrorCode.EngineFault,
                AudioErrorKeys.ProfileSaveFailed,
                ex.Message);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public async Task<OperationResult> DeleteAsync(
        ProfileId profileId,
        CancellationToken cancellationToken = default)
    {
        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            OperationResult<IReadOnlyList<AudioProfile>> loaded =
                await LoadAllCoreAsync(cancellationToken).ConfigureAwait(false);

            if (loaded.IsFailure || loaded.Value is null)
            {
                return OperationResult.Failure(
                    loaded.Error?.Code ?? AudioErrorCode.ProfileNotFound,
                    loaded.Error?.MessageKey ?? AudioErrorKeys.ProfileNotFound,
                    loaded.Error?.Details);
            }

            List<AudioProfile> profiles = [.. loaded.Value];
            int removed = profiles.RemoveAll(p => p.Id == profileId);
            if (removed == EmptyCount)
            {
                return OperationResult.Failure(
                    AudioErrorCode.ProfileNotFound,
                    AudioErrorKeys.ProfileNotFound,
                    $"Profile '{profileId}' was not found.");
            }

            await WriteAtomicAsync(profiles, cancellationToken).ConfigureAwait(false);
            return OperationResult.Success();
        }
        catch (IOException ex)
        {
            return OperationResult.Failure(
                AudioErrorCode.EngineFault,
                AudioErrorKeys.ProfileDeleteFailed,
                ex.Message);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    public void Dispose() => _ioGate.Dispose();

    private async Task<OperationResult<IReadOnlyList<AudioProfile>>> LoadAllCoreAsync(
        CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return OperationResult.Success<IReadOnlyList<AudioProfile>>([]);
        }

        try
        {
            await using FileStream stream = File.OpenRead(_filePath);
            ProfileDocumentDto? document = await JsonSerializer.DeserializeAsync(
                stream,
                AudioProfileJsonContext.Default.ProfileDocumentDto,
                cancellationToken).ConfigureAwait(false);

            if (document is null || document.Profiles is null)
            {
                return OperationResult.Failure<IReadOnlyList<AudioProfile>>(
                    AudioErrorCode.ProfileCorrupted,
                    AudioErrorKeys.ProfileFileCorrupted,
                    "Profile document is empty or missing required sections.");
            }

            List<AudioProfile> profiles = new(document.Profiles.Count);
            foreach (AudioProfileDto dto in document.Profiles)
            {
                profiles.Add(MapFromDto(dto));
            }

            return OperationResult.Success<IReadOnlyList<AudioProfile>>(profiles);
        }
        catch (JsonException ex)
        {
            return OperationResult.Failure<IReadOnlyList<AudioProfile>>(
                AudioErrorCode.ProfileCorrupted,
                AudioErrorKeys.ProfileFileCorrupted,
                ex.Message);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<IReadOnlyList<AudioProfile>>(
                AudioErrorCode.ProfileCorrupted,
                AudioErrorKeys.ProfileFileCorrupted,
                ex.Message);
        }
        catch (IOException ex)
        {
            return OperationResult.Failure<IReadOnlyList<AudioProfile>>(
                AudioErrorCode.EngineFault,
                AudioErrorKeys.ProfileLoadFailed,
                ex.Message);
        }
    }

    private async Task WriteAtomicAsync(
        List<AudioProfile> profiles,
        CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        List<AudioProfileDto> dtos = new(profiles.Count);
        foreach (AudioProfile profile in profiles)
        {
            dtos.Add(MapToDto(profile));
        }

        ProfileDocumentDto document = new(CurrentSchemaVersion, dtos);
        string tempPath = $"{_filePath}.{Guid.NewGuid():N}{TempFileExtension}";

        try
        {
            await using (FileStream stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    document,
                    AudioProfileJsonContext.Default.ProfileDocumentDto,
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

    private static AudioProfileDto MapToDto(AudioProfile profile)
    {
        List<OutputProfileEntryDto> outputs = new(profile.Outputs.Count);
        foreach (OutputProfileEntry entry in profile.Outputs)
        {
            outputs.Add(new OutputProfileEntryDto(
                entry.BusId.Value,
                entry.VolumePercent,
                entry.IsMuted,
                entry.IsEnabled,
                entry.GainBoostDecibels));
        }

        List<SourceProfileEntryDto> sources = new(profile.Sources.Count);
        foreach (SourceProfileEntry entry in profile.Sources)
        {
            List<string> routed = new(entry.RoutedOutputs.Count);
            foreach (OutputBusId busId in entry.RoutedOutputs)
            {
                routed.Add(busId.Value);
            }

            sources.Add(new SourceProfileEntryDto(
                entry.SourceId.Value,
                entry.VolumePercent,
                entry.IsMuted,
                entry.IsDirectMonitoringEnabled,
                routed,
                entry.GainBoostDecibels));
        }

        return new AudioProfileDto(
            profile.Id.Value,
            profile.Name,
            profile.Description,
            profile.IconGlyph,
            profile.Shortcut,
            profile.MasterClockBusId?.Value,
            outputs,
            sources);
    }

    private static AudioProfile MapFromDto(AudioProfileDto dto)
    {
        List<OutputProfileEntry> outputs = new(dto.Outputs?.Count ?? EmptyCount);
        if (dto.Outputs is not null)
        {
            foreach (OutputProfileEntryDto entry in dto.Outputs)
            {
                outputs.Add(new OutputProfileEntry(
                    new OutputBusId(entry.BusId),
                    Math.Clamp(entry.VolumePercent, VolumeLevel.MinPercent, VolumeLevel.MaxPercent),
                    entry.IsMuted,
                    entry.IsEnabled,
                    GainBoost.FromDecibels(entry.GainBoostDecibels ?? GainBoost.MinDecibels).Decibels));
            }
        }

        List<SourceProfileEntry> sources = new(dto.Sources?.Count ?? EmptyCount);
        if (dto.Sources is not null)
        {
            foreach (SourceProfileEntryDto entry in dto.Sources)
            {
                List<OutputBusId> routed = new(entry.RoutedOutputs?.Count ?? EmptyCount);
                if (entry.RoutedOutputs is not null)
                {
                    foreach (string busId in entry.RoutedOutputs)
                    {
                        routed.Add(new OutputBusId(busId));
                    }
                }

                sources.Add(new SourceProfileEntry(
                    new SourceId(entry.SourceId),
                    Math.Clamp(entry.VolumePercent, VolumeLevel.MinPercent, VolumeLevel.MaxPercent),
                    entry.IsMuted,
                    entry.IsDirectMonitoringEnabled,
                    routed,
                    GainBoost.FromDecibels(entry.GainBoostDecibels ?? GainBoost.MinDecibels).Decibels));
            }
        }

        return new AudioProfile
        {
            Id = new ProfileId(dto.Id),
            Name = dto.Name,
            Description = dto.Description ?? string.Empty,
            IconGlyph = string.IsNullOrWhiteSpace(dto.IconGlyph)
                ? AudioProfile.DefaultIconGlyph
                : dto.IconGlyph.Trim(),
            Shortcut = dto.Shortcut,
            MasterClockBusId = string.IsNullOrWhiteSpace(dto.MasterClockBusId)
                ? null
                : new OutputBusId(dto.MasterClockBusId),
            Outputs = outputs,
            Sources = sources,
        };
    }
}
