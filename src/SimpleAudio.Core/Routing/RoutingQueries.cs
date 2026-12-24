using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Routing;

/// <summary>
/// Pure filtering and search helpers over an immutable <see cref="RoutingSnapshot"/>.
/// </summary>
public static class RoutingQueries
{
    public static IReadOnlyList<AudioSource> FilterSources(
        RoutingSnapshot snapshot,
        SourceFilterKind filterKind,
        string? searchQuery = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        string trimmedQuery = searchQuery?.Trim() ?? string.Empty;
        List<AudioSource> results = [];

        foreach (AudioSource source in snapshot.Sources)
        {
            if (!MatchesSourceFilter(source.Kind, filterKind))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(trimmedQuery) && !MatchesSearch(source.DisplayName, source.Subtitle, trimmedQuery))
            {
                continue;
            }

            results.Add(source);
        }

        return results;
    }

    public static IReadOnlyList<OutputBus> FilterOutputs(
        RoutingSnapshot snapshot,
        DeviceFilterKind filterKind,
        string? searchQuery = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (filterKind == DeviceFilterKind.Inputs)
        {
            return [];
        }

        string trimmedQuery = searchQuery?.Trim() ?? string.Empty;
        List<OutputBus> results = [];

        foreach (OutputBus output in snapshot.Outputs)
        {
            bool matchesKind = filterKind switch
            {
                DeviceFilterKind.All => true,
                DeviceFilterKind.Outputs => true,
                DeviceFilterKind.VirtualChannels => output.Kind == OutputBusKind.VirtualOutput,
                _ => false,
            };

            if (!matchesKind)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(trimmedQuery) && !MatchesSearch(output.DisplayName, output.HardwareDeviceName, trimmedQuery))
            {
                continue;
            }

            results.Add(output);
        }

        return results;
    }

    public static IReadOnlyList<AudioSource> FilterInputDevices(
        RoutingSnapshot snapshot,
        DeviceFilterKind filterKind,
        string? searchQuery = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (filterKind == DeviceFilterKind.Outputs)
        {
            return [];
        }

        string trimmedQuery = searchQuery?.Trim() ?? string.Empty;
        List<AudioSource> results = [];

        foreach (AudioSource source in snapshot.Sources)
        {
            bool matchesKind = filterKind switch
            {
                DeviceFilterKind.All => source.Kind is AudioSourceKind.PhysicalInput or AudioSourceKind.VirtualChannel,
                DeviceFilterKind.Inputs => source.Kind == AudioSourceKind.PhysicalInput,
                DeviceFilterKind.VirtualChannels => source.Kind == AudioSourceKind.VirtualChannel,
                _ => false,
            };

            if (!matchesKind)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(trimmedQuery) && !MatchesSearch(source.DisplayName, source.Subtitle, trimmedQuery))
            {
                continue;
            }

            results.Add(source);
        }

        return results;
    }

    private static bool MatchesSourceFilter(AudioSourceKind sourceKind, SourceFilterKind filterKind) =>
        filterKind switch
        {
            SourceFilterKind.All => true,
            SourceFilterKind.Applications => sourceKind is AudioSourceKind.Application or AudioSourceKind.VirtualChannel,
            SourceFilterKind.Inputs => sourceKind == AudioSourceKind.PhysicalInput,
            _ => false,
        };

    private static bool MatchesSearch(string primary, string secondary, string query) =>
        primary.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        secondary.Contains(query, StringComparison.OrdinalIgnoreCase);
}
