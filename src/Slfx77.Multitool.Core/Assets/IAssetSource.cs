namespace Slfx77.Multitool.Core.Assets;

/// <summary>A concurrent, read-only asset source with explicit lifetime ownership.</summary>
public interface IAssetSource : IAsyncDisposable
{
    /// <summary>The stable source identity used by its asset references.</summary>
    string Id { get; }

    /// <summary>The user-facing source name.</summary>
    string DisplayName { get; }

    /// <summary>The comparer used for virtual paths in this source.</summary>
    StringComparer PathComparer { get; }

    /// <summary>Enumerates metadata beneath an optional directory without reading payloads.</summary>
    /// <param name="prefix">A relative directory, or null for the source root.</param>
    /// <param name="cancellationToken">Cancels enumeration.</param>
    /// <returns>The matching entries. Ordering is defined by the source.</returns>
    IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null, CancellationToken cancellationToken = default);

    /// <summary>Opens a payload stream owned by the caller.</summary>
    /// <param name="reference">The complete source, path and optional occurrence identity belonging to this source.</param>
    /// <param name="cancellationToken">Cancels opening the stream.</param>
    /// <returns>A readable stream. Callers keep a source lease until it is disposed.</returns>
    /// <remarks>
    ///     Resolve every supplied identity field against this retained source. Reject an unsupported or unknown
    ///     occurrence token; never discard it and fall back to a path match. Path-only references retain each source's
    ///     documented resolution policy. Occurrence tokens are not proof that a caller holds the current source snapshot.
    /// </remarks>
    ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default);
}
