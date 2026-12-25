using System.Globalization;
using System.Security;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.Audio.Windows.Dsp;

/// <summary>
/// Per-target result of applying Equalizer APO +dB boost rules.
/// </summary>
public sealed class EqualizerApoApplyResult
{
    public static EqualizerApoApplyResult None { get; } = new(false, [], []);

    private readonly HashSet<OutputBusId> _appliedOutputIds;
    private readonly HashSet<SourceId> _appliedSourceIds;

    public EqualizerApoApplyResult(
        bool writeSucceeded,
        HashSet<OutputBusId> appliedOutputIds,
        HashSet<SourceId> appliedSourceIds)
    {
        WriteSucceeded = writeSucceeded;
        _appliedOutputIds = appliedOutputIds;
        _appliedSourceIds = appliedSourceIds;
    }

    public bool WriteSucceeded { get; }

    public bool IsOutputApplied(OutputBusId outputId) =>
        WriteSucceeded && _appliedOutputIds.Contains(outputId);

    public bool IsSourceApplied(SourceId sourceId) =>
        WriteSucceeded && _appliedSourceIds.Contains(sourceId);
}

/// <summary>
/// Optional Equalizer APO integration adapter that writes managed per-device and per-process +dB preamp rules
/// atomically without modifying unrelated user EQ configuration.
/// </summary>
public sealed class EqualizerApoGainBoostAdapter : IDisposable
{
    private const string RegistryKeyPath = @"SOFTWARE\EqualizerAPO";
    private const string ConfigPathValueName = "ConfigPath";
    private const string DefaultInstallRelativeDir = @"EqualizerAPO\config";
    private const string MainConfigFileName = "config.txt";
    private const string ManagedRulesFileName = "simple-audio-boost.txt";
    private const string IncludeDirectiveLine = "Include: simple-audio-boost.txt";
    private const string TempFileExtension = ".tmp";
    private const string WriteProbePrefix = ".simple-audio-probe.";
    private const string ExecutableExtension = ".exe";
    private const string ManagedHeaderComment = "# Managed automatically by SimpleAudio. Changes are overwritten on mixer updates.";
    private const string DeviceDirectivePrefix = "Device: ";
    private const string DeviceAllDirective = "Device: all";
    private const string PreampDirectivePrefix = "Preamp: +";
    private const string DecibelsSuffix = " dB";
    private const string ProcessFilterPrefix = "If: Process == \"";
    private const string ProcessFilterSuffix = "\"";
    private const string EndIfDirective = "EndIf";
    private const string OneDecimalFormat = "0.0";
    private const int EmptyCount = 0;

    private readonly ILogger<EqualizerApoGainBoostAdapter> _logger;
    private readonly Lock _fileGate = new();
    private readonly string? _configDirectory;
    private string _lastWrittenContent = string.Empty;
    private HashSet<OutputBusId> _lastAppliedOutputs = [];
    private HashSet<SourceId> _lastAppliedSources = [];
    private bool _isWritable;
    private bool _disposed;

    public EqualizerApoGainBoostAdapter(ILogger<EqualizerApoGainBoostAdapter> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
        _configDirectory = DetectConfigDirectory();

        if (!string.IsNullOrWhiteSpace(_configDirectory))
        {
            AudioLog.EqualizerApoDetected(_logger, _configDirectory);
            _isWritable = ProbeDirectoryWritable(_configDirectory);
        }
    }

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_configDirectory) && Directory.Exists(_configDirectory);

    public bool IsWritable => IsAvailable && _isWritable;

    /// <summary>
    /// Writes active +dB boost rules into Equalizer APO when available and enabled.
    /// Returns per-target rule status so DSP fallback remains active for targets not covered by Equalizer APO.
    /// </summary>
    public EqualizerApoApplyResult ApplyBoostRules(RoutingSnapshot snapshot, bool isEnabled)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (!isEnabled)
        {
            ClearRules();
            return EqualizerApoApplyResult.None;
        }

        lock (_fileGate)
        {
            if (_disposed || !IsAvailable || string.IsNullOrWhiteSpace(_configDirectory))
            {
                return EqualizerApoApplyResult.None;
            }

            string rulesContent = BuildRulesContent(
                snapshot,
                out int activeRuleCount,
                out HashSet<OutputBusId> appliedOutputs,
                out HashSet<SourceId> appliedSources);

            if (string.Equals(rulesContent, _lastWrittenContent, StringComparison.Ordinal))
            {
                return _isWritable && activeRuleCount > EmptyCount
                    ? new EqualizerApoApplyResult(true, _lastAppliedOutputs, _lastAppliedSources)
                    : EqualizerApoApplyResult.None;
            }

            try
            {
                string managedPath = Path.Combine(_configDirectory, ManagedRulesFileName);
                WriteFileAtomic(managedPath, rulesContent);

                if (activeRuleCount > EmptyCount)
                {
                    EnsureIncludeDirective(_configDirectory);
                }

                _isWritable = true;
                _lastWrittenContent = rulesContent;
                _lastAppliedOutputs = appliedOutputs;
                _lastAppliedSources = appliedSources;
                AudioLog.EqualizerApoRulesUpdated(_logger, activeRuleCount);

                return activeRuleCount > EmptyCount
                    ? new EqualizerApoApplyResult(true, appliedOutputs, appliedSources)
                    : EqualizerApoApplyResult.None;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                if (ex is UnauthorizedAccessException or SecurityException)
                {
                    _isWritable = false;
                }

                AudioLog.EqualizerApoWriteWarning(_logger, ex.Message);
                return EqualizerApoApplyResult.None;
            }
        }
    }

    public void ClearRules()
    {
        lock (_fileGate)
        {
            if (!IsAvailable || string.IsNullOrWhiteSpace(_configDirectory))
            {
                return;
            }

            if (string.IsNullOrEmpty(_lastWrittenContent))
            {
                return;
            }

            try
            {
                string managedPath = Path.Combine(_configDirectory, ManagedRulesFileName);
                string emptyRules = $"{ManagedHeaderComment}{Environment.NewLine}";
                WriteFileAtomic(managedPath, emptyRules);
                _lastWrittenContent = string.Empty;
                _lastAppliedOutputs = [];
                _lastAppliedSources = [];
                _isWritable = true;
                AudioLog.EqualizerApoRulesUpdated(_logger, EmptyCount);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                if (ex is UnauthorizedAccessException or SecurityException)
                {
                    _isWritable = false;
                }

                AudioLog.EqualizerApoWriteWarning(_logger, ex.Message);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        ClearRules();
        _disposed = true;
    }

    private static string? DetectConfigDirectory()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(RegistryKeyPath);
            if (key?.GetValue(ConfigPathValueName) is string configuredPath &&
                !string.IsNullOrWhiteSpace(configuredPath) &&
                Directory.Exists(configuredPath))
            {
                return configuredPath;
            }
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Fall through to default Program Files location.
        }

        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            string fallback = Path.Combine(programFiles, DefaultInstallRelativeDir);
            if (Directory.Exists(fallback))
            {
                return fallback;
            }
        }

        return null;
    }

    private static bool ProbeDirectoryWritable(string configDirectory)
    {
        string probePath = Path.Combine(configDirectory, $"{WriteProbePrefix}{Guid.NewGuid():N}{TempFileExtension}");
        try
        {
            File.WriteAllText(probePath, string.Empty, Encoding.UTF8);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(probePath))
                {
                    File.Delete(probePath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                // Ignore cleanup failure for probe file.
            }
        }
    }

    private static string BuildRulesContent(
        RoutingSnapshot snapshot,
        out int activeRuleCount,
        out HashSet<OutputBusId> appliedOutputs,
        out HashSet<SourceId> appliedSources)
    {
        StringBuilder builder = new();
        builder.AppendLine(ManagedHeaderComment);
        activeRuleCount = EmptyCount;
        appliedOutputs = [];
        appliedSources = [];

        foreach (OutputBus output in snapshot.Outputs)
        {
            if (!output.CanReceiveAudio ||
                output.IsMuted ||
                !output.GainBoost.IsActive ||
                string.IsNullOrWhiteSpace(output.HardwareDeviceName))
            {
                continue;
            }

            builder.Append(DeviceDirectivePrefix);
            builder.AppendLine(output.HardwareDeviceName);
            builder.Append(PreampDirectivePrefix);
            builder.Append(output.GainBoost.Decibels.ToString(OneDecimalFormat, CultureInfo.InvariantCulture));
            builder.AppendLine(DecibelsSuffix);
            builder.AppendLine();
            appliedOutputs.Add(output.Id);
            activeRuleCount++;
        }

        foreach (AudioSource source in snapshot.Sources)
        {
            if (!source.CanEmitAudio || source.IsMuted || !source.GainBoost.IsActive)
            {
                continue;
            }

            if (source.Kind == AudioSourceKind.PhysicalInput && !string.IsNullOrWhiteSpace(source.DisplayName))
            {
                builder.Append(DeviceDirectivePrefix);
                builder.AppendLine(source.DisplayName);
                builder.Append(PreampDirectivePrefix);
                builder.Append(source.GainBoost.Decibels.ToString(OneDecimalFormat, CultureInfo.InvariantCulture));
                builder.AppendLine(DecibelsSuffix);
                builder.AppendLine();
                appliedSources.Add(source.Id);
                activeRuleCount++;
            }
            else if (source.Kind == AudioSourceKind.Application && !string.IsNullOrWhiteSpace(source.ProcessName))
            {
                string executableName = source.ProcessName.EndsWith(ExecutableExtension, StringComparison.OrdinalIgnoreCase)
                    ? source.ProcessName
                    : $"{source.ProcessName}{ExecutableExtension}";

                builder.AppendLine(DeviceAllDirective);
                builder.Append(ProcessFilterPrefix);
                builder.Append(executableName);
                builder.AppendLine(ProcessFilterSuffix);
                builder.Append(PreampDirectivePrefix);
                builder.Append(source.GainBoost.Decibels.ToString(OneDecimalFormat, CultureInfo.InvariantCulture));
                builder.AppendLine(DecibelsSuffix);
                builder.AppendLine(EndIfDirective);
                builder.AppendLine();
                appliedSources.Add(source.Id);
                activeRuleCount++;
            }
        }

        return builder.ToString();
    }

    private static void EnsureIncludeDirective(string configDirectory)
    {
        string mainConfigPath = Path.Combine(configDirectory, MainConfigFileName);
        string existingContent = File.Exists(mainConfigPath)
            ? File.ReadAllText(mainConfigPath, Encoding.UTF8)
            : string.Empty;

        if (existingContent.Contains(IncludeDirectiveLine, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string updatedContent = string.IsNullOrEmpty(existingContent)
            ? $"{IncludeDirectiveLine}{Environment.NewLine}"
            : $"{existingContent.TrimEnd()}{Environment.NewLine}{IncludeDirectiveLine}{Environment.NewLine}";

        WriteFileAtomic(mainConfigPath, updatedContent);
    }

    private static void WriteFileAtomic(string targetPath, string content)
    {
        string tempPath = $"{targetPath}.{Guid.NewGuid():N}{TempFileExtension}";
        try
        {
            File.WriteAllText(tempPath, content, Encoding.UTF8);
            File.Move(tempPath, targetPath, overwrite: true);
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
