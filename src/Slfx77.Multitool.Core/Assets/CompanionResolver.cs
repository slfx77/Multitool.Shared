namespace Slfx77.Multitool.Core.Assets;

/// <summary>Finds source-relative companions without silently choosing ambiguous basenames.</summary>
public static class CompanionResolver
{
    /// <summary>Finds exact sibling matches first, otherwise returns every matching basename.</summary>
    /// <param name="source">The asset's source.</param>
    /// <param name="owner">The asset requiring a companion.</param>
    /// <param name="fileName">The companion's basename.</param>
    /// <param name="cancellationToken">Cancels catalog enumeration.</param>
    /// <returns>Exact sibling matches, or all basename candidates when no sibling exists.</returns>
    public static async ValueTask<IReadOnlyList<AssetEntry>> FindAsync(IAssetSource source,
        AssetReference owner, string fileName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (!StringComparer.Ordinal.Equals(source.Id, owner.SourceId) || fileName.IndexOfAny(['/', '\\']) >= 0)
        {
            throw new ArgumentException("Companions require an owning source and a basename.");
        }

        var separator = owner.Path.LastIndexOf('/');
        var sibling = separator < 0 ? fileName : owner.Path[..(separator + 1)] + fileName;
        var exact = new List<AssetEntry>();
        var candidates = new List<AssetEntry>();
        await foreach (var entry in source.EnumerateAsync(cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            var path = entry.Reference.Path;
            if (source.PathComparer.Equals(path, sibling))
            {
                exact.Add(entry);
            }
            else if (source.PathComparer.Equals(path[(path.LastIndexOf('/') + 1)..], fileName))
            {
                candidates.Add(entry);
            }
        }

        return (exact.Count > 0 ? exact : candidates).OrderBy(entry => entry.Reference.Path, source.PathComparer)
            .ToArray();
    }
}
