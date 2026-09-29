using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains coverage totals without accumulating every item's complete source census in batch memory.</summary>
public sealed class ModelCoverageSummary
{
    /// <summary>Copies constant-sized counts and the bounded provenance description.</summary>
    /// <param name="coverage">The completed independent source census.</param>
    public ModelCoverageSummary(ModelSourceCoverage coverage)
    {
        ArgumentNullException.ThrowIfNull(coverage);
        Total = coverage.TotalCount;
        Typed = coverage.TypedCount;
        NativeOnly = coverage.NativeOnlyCount;
        Dropped = coverage.DroppedCount;
        Evidence = coverage.CensusEvidence;
    }

    /// <summary>The complete independent denominator.</summary>
    public int Total { get; }

    /// <summary>The number represented by typed state.</summary>
    public int Typed { get; }

    /// <summary>The number retained only as native state.</summary>
    public int NativeOnly { get; }

    /// <summary>The number explicitly omitted with reasons.</summary>
    public int Dropped { get; }

    /// <summary>The bounded description of the independent census source.</summary>
    public string Evidence { get; }
}
