namespace SimpleAudio.Core.Models;

/// <summary>
/// Strongly-typed identifier for an output bus (for example, A1, A2, or B1).
/// </summary>
public readonly record struct OutputBusId
{
    private const string PrimaryOutputCode = "A1";
    private const string SecondaryOutputCode = "A2";
    private const string VirtualOutputCode = "B1";

    public string Value { get; }

    public OutputBusId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim().ToUpperInvariant();
    }

    public static OutputBusId A1 { get; } = new(PrimaryOutputCode);
    public static OutputBusId A2 { get; } = new(SecondaryOutputCode);
    public static OutputBusId B1 { get; } = new(VirtualOutputCode);

    public override string ToString() => Value;
}

/// <summary>
/// Strongly-typed identifier for an audio source (physical input, application session, or virtual channel).
/// </summary>
public readonly record struct SourceId
{
    public string Value { get; }

    public SourceId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    public override string ToString() => Value;
}

/// <summary>
/// Strongly-typed identifier for a saved audio profile.
/// </summary>
public readonly record struct ProfileId
{
    public string Value { get; }

    public ProfileId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    public override string ToString() => Value;
}
