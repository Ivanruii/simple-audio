using Microsoft.Win32;

namespace SimpleAudio.Audio.Windows.Asio;

/// <summary>
/// Safe read-only registry enumeration of installed Windows ASIO drivers without loading unmanaged ASIO DLLs prematurely.
/// </summary>
public static class AsioDriverCatalog
{
    private const string AsioRegistrySubKey = @"SOFTWARE\ASIO";
    private const int EmptyCount = 0;

    public static IReadOnlyList<string> GetInstalledDriverNames()
    {
        try
        {
            using RegistryKey? asioKey = Registry.LocalMachine.OpenSubKey(AsioRegistrySubKey, writable: false);
            if (asioKey is null)
            {
                return [];
            }

            string[] subKeys = asioKey.GetSubKeyNames();
            if (subKeys.Length == EmptyCount)
            {
                return [];
            }

            List<string> drivers = new(subKeys.Length);
            foreach (string name in subKeys)
            {
                if (!string.IsNullOrWhiteSpace(name))
                {
                    drivers.Add(name.Trim());
                }
            }

            drivers.Sort(StringComparer.OrdinalIgnoreCase);
            return drivers;
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
        catch (System.Security.SecurityException)
        {
            return [];
        }
    }
}
