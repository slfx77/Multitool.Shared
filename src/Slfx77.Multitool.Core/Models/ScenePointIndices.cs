namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns the mapping from split primitive vertices to an explicit source point domain.</summary>
/// <remarks>
///     Distinct source points remain distinct even at equal positions. Unused points and gaps remain
///     in PointCount; neither construction nor validation welds vertices or renumbers source identities.
///     An optional ordinal domain identity explicitly shares original points across primitives in one mesh;
///     absent identities keep every primitive independent, regardless of equal counts or positions.
/// </remarks>
public sealed class ScenePointIndices
{
    /// <summary>The default maximum number of copied vertex-to-point entries.</summary>
    public const int DefaultMaximumVertices = 16 * 1024 * 1024;

    /// <summary>Copies exact point indices without inferring identity from positions or other attributes.</summary>
    /// <param name="pointCount">The nonnegative original point-domain size, including unused points.</param>
    /// <param name="values">One source point index per primitive vertex, in vertex order.</param>
    /// <param name="maximumVertices">The maximum copied entry count, checked during enumeration.</param>
    /// <param name="sourceDomainId">
    ///     Optional nonblank ordinal identity shared only within the containing mesh.
    ///     Matching declarations require equal point counts and equal positions for every repeated source index.
    /// </param>
    /// <exception cref="ArgumentException">
    ///     An index is outside the declared point domain, the copy exceeds its limit,
    ///     or the supplied domain identity is blank.
    /// </exception>
    public ScenePointIndices(int pointCount, IEnumerable<int> values, int maximumVertices = DefaultMaximumVertices,
        string? sourceDomainId = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pointCount);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumVertices);
        ArgumentNullException.ThrowIfNull(values);
        if (sourceDomainId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceDomainId);
        }

        var copy = new List<int>(Math.Min(4, maximumVertices));
        foreach (var value in values)
        {
            if (copy.Count == maximumVertices)
            {
                throw new ArgumentOutOfRangeException(nameof(values), "The point-index copy exceeds its vertex limit.");
            }

            if (value < 0 || value >= pointCount)
            {
                throw new ArgumentOutOfRangeException(nameof(values),
                    "A point index is outside the declared source domain.");
            }

            if (copy.Count == copy.Capacity)
            {
                copy.Capacity = (int)Math.Min(maximumVertices, (long)copy.Capacity * 2);
            }

            copy.Add(value);
        }

        PointCount = pointCount;
        Values = copy.AsReadOnly();
        SourceDomainId = sourceDomainId;
    }

    /// <summary>The explicit source point-domain size, including points unused by this primitive.</summary>
    public int PointCount { get; }

    /// <summary>Owned vertex-major indices into the original point domain.</summary>
    public IReadOnlyList<int> Values { get; }

    /// <summary>Optional ordinal source-domain identity scoped to the containing mesh; null keeps this primitive independent.</summary>
    public string? SourceDomainId { get; }
}
