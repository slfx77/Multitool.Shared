namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Explicit count budgets for prepared placement mappings and one synchronous triangle query.</summary>
/// <remarks>
///     Counts exclude managed headers, retained document storage and caller-owned pose banks.
///     Query result list/array storage may coexist, each bounded by MaximumResults. No vertex copy is made.
/// </remarks>
public sealed class SceneTriangleInspectionLimits
{
    /// <summary>Retains independent nonnegative limits; zero prohibits the corresponding category.</summary>
    /// <param name="maximumTargets">Maximum selected node placements in the prepared mapping.</param>
    /// <param name="maximumInstances">Maximum selected node/primitive instances.</param>
    /// <param name="maximumTriangles">Maximum total selected triangles, counted before mapping allocation.</param>
    /// <param name="maximumResults">Maximum hit targets returned by one query, without truncation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Any limit is negative.</exception>
    public SceneTriangleInspectionLimits(int maximumTargets, int maximumInstances,
        long maximumTriangles, int maximumResults)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumTargets);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumInstances);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumTriangles);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumResults);
        MaximumTargets = maximumTargets;
        MaximumInstances = maximumInstances;
        MaximumTriangles = maximumTriangles;
        MaximumResults = maximumResults;
    }

    /// <summary>Gets the prepared node-placement bound.</summary>
    public int MaximumTargets { get; }

    /// <summary>Gets the prepared primitive-instance bound.</summary>
    public int MaximumInstances { get; }

    /// <summary>Gets the bound on all selected triangles scanned per query.</summary>
    public long MaximumTriangles { get; }

    /// <summary>Gets the maximum returned hit targets.</summary>
    public int MaximumResults { get; }
}
