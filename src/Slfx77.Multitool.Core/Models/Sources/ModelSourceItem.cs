using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Pairs immutable occurrence metadata with the exact already-retained source that resolves it.</summary>
/// <remarks>
///     This is a borrowed view, not a session or lease. Its caller must retain the existing source owner
///     (for example a BrowserLease) through probing, reading, companion use and disposal of all opened streams.
/// </remarks>
public sealed class ModelSourceItem
{
    /// <summary>Retains the complete reference without resolving or falling back to a path match.</summary>
    /// <param name="source">The caller's retained source; ownership does not transfer.</param>
    /// <param name="entry">Immutable metadata including any exact occurrence token.</param>
    /// <exception cref="ArgumentException">The reference belongs to another source or declares a negative length.</exception>
    public ModelSourceItem(IAssetSource source, AssetEntry entry)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(entry.Reference);
        if (!StringComparer.Ordinal.Equals(source.Id, entry.Reference.SourceId))
        {
            throw new ArgumentException("The occurrence must belong to the retained source.", nameof(entry));
        }

        if (entry.Length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(entry), "Asset length cannot be negative.");
        }

        Source = source;
        Entry = entry;
    }

    /// <summary>The borrowed source instance; this view never disposes it.</summary>
    public IAssetSource Source { get; }

    /// <summary>The original immutable metadata, including container provenance.</summary>
    public AssetEntry Entry { get; }

    /// <summary>The complete original occurrence, passed unchanged to the retained source.</summary>
    public AssetReference Reference => Entry.Reference;

    /// <summary>The declared decoded source length when known.</summary>
    public long? Length => Entry.Length;

    /// <summary>Opens this exact occurrence, leaving stream disposal to the caller.</summary>
    /// <param name="cancellationToken">Cancels opening; the original token is passed to the source.</param>
    /// <returns>A caller-owned stream whose lifetime must remain within the source lease.</returns>
    public ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Source.OpenReadAsync(Reference, cancellationToken);
    }
}
