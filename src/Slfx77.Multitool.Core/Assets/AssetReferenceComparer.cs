namespace Slfx77.Multitool.Core.Assets;

/// <summary>Compares complete references using source-specific paths and ordinal source and occurrence tokens.</summary>
public sealed class AssetReferenceComparer : IEqualityComparer<AssetReference>, IComparer<AssetReference>
{
    private readonly StringComparer _pathComparer;

    /// <summary>Retains a source's path rules without applying them to source or occurrence identity.</summary>
    /// <param name="pathComparer">Consistent path equality, hashing and ordering supplied by the source.</param>
    /// <exception cref="ArgumentNullException">The path comparer is null.</exception>
    public AssetReferenceComparer(StringComparer pathComparer)
    {
        ArgumentNullException.ThrowIfNull(pathComparer);
        _pathComparer = pathComparer;
    }

    /// <summary>Orders source, path and occurrence in that order, with null references and null occurrence tokens first.</summary>
    /// <param name="x">The first reference, or null.</param>
    /// <param name="y">The second reference, or null.</param>
    /// <returns>A negative value, zero or a positive value for preceding, equal or following references.</returns>
    public int Compare(AssetReference? x, AssetReference? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var source = StringComparer.Ordinal.Compare(x.SourceId, y.SourceId);
        if (source != 0)
        {
            return source;
        }

        var path = _pathComparer.Compare(x.Path, y.Path);
        return path != 0 ? path : StringComparer.Ordinal.Compare(x.OccurrenceId, y.OccurrenceId);
    }

    /// <summary>Checks complete identity, permitting path aliases only under the supplied source comparer.</summary>
    /// <param name="x">The first reference, or null.</param>
    /// <param name="y">The second reference, or null.</param>
    /// <returns>Whether source, path and occurrence identities agree.</returns>
    public bool Equals(AssetReference? x, AssetReference? y)
    {
        return ReferenceEquals(x, y) ||
               (x is not null && y is not null && StringComparer.Ordinal.Equals(x.SourceId, y.SourceId) &&
                _pathComparer.Equals(x.Path, y.Path) && StringComparer.Ordinal.Equals(x.OccurrenceId, y.OccurrenceId));
    }

    /// <summary>Hashes the same three fields and comparison policies used by equality.</summary>
    /// <param name="obj">A non-null complete reference.</param>
    /// <returns>A process-local identity hash.</returns>
    /// <exception cref="ArgumentNullException">The reference is null.</exception>
    public int GetHashCode(AssetReference obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        return HashCode.Combine(StringComparer.Ordinal.GetHashCode(obj.SourceId), _pathComparer.GetHashCode(obj.Path),
            obj.OccurrenceId is null ? 0 : StringComparer.Ordinal.GetHashCode(obj.OccurrenceId));
    }
}
