using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Audio.Windows.SystemIntegration;

/// <summary>
/// Manages per-user Windows startup registration via HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// </summary>
public sealed class WindowsStartupRegistrationService : IStartupRegistrationService
{
    private const string RunRegistrySubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RegistryValueName = "SimpleAudio";
    private const string MinimizedArgument = "--minimized";

    private readonly ILogger<WindowsStartupRegistrationService> _logger;

    public WindowsStartupRegistrationService(ILogger<WindowsStartupRegistrationService> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public bool IsRegistered()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunRegistrySubKey, writable: false);
            return key?.GetValue(RegistryValueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            AudioLog.StartupRegistryWarning(_logger, ex.Message);
            return false;
        }
    }

    public OperationResult SetRegistered(bool isEnabled, bool startMinimized = true)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunRegistrySubKey, writable: true);
            if (key is null)
            {
                return OperationResult.Failure(AudioErrorCode.InvalidOperation, AudioErrorKeys.StartupRegistryUnavailable);
            }

            if (!isEnabled)
            {
                key.DeleteValue(RegistryValueName, throwOnMissingValue: false);
                return OperationResult.Success();
            }

            string? processPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(processPath))
            {
                return OperationResult.Failure(AudioErrorCode.InvalidOperation, AudioErrorKeys.ProcessPathUnavailable);
            }

            string command = startMinimized
                ? $"\"{processPath}\" {MinimizedArgument}"
                : $"\"{processPath}\"";

            key.SetValue(RegistryValueName, command, RegistryValueKind.String);
            return OperationResult.Success();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            AudioLog.StartupRegistryWarning(_logger, ex.Message);
            return OperationResult.Failure(AudioErrorCode.EngineFault, AudioErrorKeys.StartupRegistryFailed, ex.Message);
        }
    }
}
