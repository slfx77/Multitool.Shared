namespace Slfx77.Multitool.DevTools;

/// <summary>Stores explicitly reviewed complexity claims separately from source measurements.</summary>
public sealed record ReviewLedger
{
    /// <summary>Gets the ledger schema revision.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets pending, reviewed, stale, and removed method review records.</summary>
    public List<MethodReview> Methods { get; init; } = [];
}
