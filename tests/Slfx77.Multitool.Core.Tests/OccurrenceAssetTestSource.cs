using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Resolves complete synthetic references to independently owned bytes without any path-only fallback.</summary>
internal sealed class OccurrenceAssetTestSource : IAssetSource
{
    private readonly AssetEntry[] _entries;
    private readonly Dictionary<AssetReference, byte[]> _payloads;
    private bool _disposed;

    /// <summary>Clones fixture payloads and rejects foreign or duplicate complete identities.</summary>
    /// <param name="id">The fixture's exact source identity.</param>
    /// <param name="pathComparer">Path comparison rules used consistently for enumeration and reads.</param>
    /// <param name="assets">Source-order occurrences with independent payloads.</param>
    /// <exception cref="ArgumentException">An entry belongs to another source or duplicates an existing identity.</exception>
    internal OccurrenceAssetTestSource(string id, StringComparer pathComparer,
        params (AssetReference Reference, byte[] Payload)[] assets)
    {
        Id = id;
        PathComparer = pathComparer;
        _payloads = new Dictionary<AssetReference, byte[]>(new AssetReferenceComparer(pathComparer));
        _entries = new AssetEntry[assets.Length];
        for (var index = 0; index < assets.Length; index++)
        {
            var (reference, payload) = assets[index];
            if (!StringComparer.Ordinal.Equals(reference.SourceId, id))
            {
                throw new ArgumentException("A fixture asset belongs to another source.", nameof(assets));
            }

            _payloads.Add(reference, payload.ToArray());
            _entries[index] = new AssetEntry(reference, payload.Length, Provenance: reference.OccurrenceId);
        }
    }

    /// <summary>The number of successfully resolved payload opens.</summary>
    internal int Opens { get; private set; }

    /// <summary>The exact fixture source identity.</summary>
    public string Id { get; }

    /// <summary>A display label independent of asset identity.</summary>
    public string DisplayName => "Strict occurrence source";

    /// <summary>The source's path comparison policy.</summary>
    public StringComparer PathComparer { get; }

    /// <summary>Enumerates every original occurrence beneath the requested path without deduplicating names.</summary>
    /// <param name="prefix">An optional source-relative directory.</param>
    /// <param name="cancellationToken">Cancels before and between fixture entries.</param>
    /// <returns>Metadata in the fixed original fixture order.</returns>
    /// <exception cref="ObjectDisposedException">The source has been disposed.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled enumeration.</exception>
    public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = AssetPath.Normalize(prefix ?? "");
        foreach (var entry in _entries)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            if (AssetPath.IsWithin(entry.Reference.Path, normalized, PathComparer))
            {
                yield return entry;
            }
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <summary>Opens only an exact stored occurrence, including the distinction between null and non-null tokens.</summary>
    /// <param name="reference">The complete reference to resolve.</param>
    /// <param name="cancellationToken">Cancels before resolving or counting an open.</param>
    /// <returns>A caller-owned read-only stream over fixture-owned immutable bytes.</returns>
    /// <exception cref="ArgumentException">The reference belongs to another source.</exception>
    /// <exception cref="FileNotFoundException">The complete identity is unknown, even if the path exists.</exception>
    /// <exception cref="ObjectDisposedException">The source has been disposed.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the read.</exception>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();
        if (!StringComparer.Ordinal.Equals(reference.SourceId, Id))
        {
            throw new ArgumentException("The fixture reference belongs to another source.", nameof(reference));
        }

        if (!_payloads.TryGetValue(reference, out var payload))
        {
            throw new FileNotFoundException("The fixture occurrence is unknown.", reference.Path);
        }

        Opens++;
        return ValueTask.FromResult<Stream>(new MemoryStream(payload, false));
    }

    /// <summary>Rejects future operations while existing read streams retain their independent lifetimes.</summary>
    /// <returns>An already completed disposal.</returns>
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }
}
