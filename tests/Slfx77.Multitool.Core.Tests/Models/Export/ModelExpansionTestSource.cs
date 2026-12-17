using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes original metadata and counts enumeration retirement without providing any readable payload.</summary>
internal sealed class ModelExpansionTestSource : IAssetSource
{
    private readonly List<AssetEntry> _entries = [];

    /// <summary>Creates a metadata fixture with the source's own virtual path comparison policy.</summary>
    /// <param name="comparer">The optional source path comparer; null uses ordinal comparison.</param>
    internal ModelExpansionTestSource(StringComparer? comparer = null)
    {
        PathComparer = comparer ?? StringComparer.Ordinal;
    }

    /// <summary>The number of attempted payload opens, which must stay zero during expansion.</summary>
    internal int OpenCalls { get; private set; }

    /// <summary>The number of started metadata enumerations.</summary>
    internal int EnumerationStarts { get; private set; }

    /// <summary>The number of completed or disposed metadata enumerations.</summary>
    internal int EnumerationDisposals { get; private set; }

    /// <summary>The number of explicit source disposals, independent of enumeration retirement.</summary>
    internal int SourceDisposals { get; private set; }

    /// <summary>The normalized prefix received from the expansion helper.</summary>
    internal string? LastPrefix { get; private set; }

    /// <summary>Allows one test to simulate a source returning entries outside the requested prefix.</summary>
    internal bool IgnorePrefix { get; init; }

    /// <summary>The stable source identity used by every occurrence.</summary>
    public string Id => "expansion-fixture";

    /// <summary>A display label that does not participate in physical or virtual input mapping.</summary>
    public string DisplayName => "Metadata only";

    /// <summary>The source's virtual path identity policy.</summary>
    public StringComparer PathComparer { get; }

    /// <summary>Yields metadata beneath the requested virtual directory and records cleanup on every exit path.</summary>
    /// <param name="prefix">The optional source-relative directory boundary.</param>
    /// <param name="cancellationToken">Cancels between metadata entries.</param>
    /// <returns>The original immutable metadata objects without opening content.</returns>
    public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EnumerationStarts++;
        LastPrefix = prefix;
        try
        {
            foreach (var entry in _entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IgnorePrefix || AssetPath.IsWithin(entry.Reference.Path, prefix ?? string.Empty, PathComparer))
                {
                    yield return entry;
                }
            }

            await Task.CompletedTask;
        }
        finally
        {
            EnumerationDisposals++;
        }
    }

    /// <summary>Fails any attempted payload read so metadata-only tests cannot accidentally decode their fixture.</summary>
    /// <param name="reference">The occurrence incorrectly requested by the caller.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>No stream; metadata expansion is never authorized to open one.</returns>
    /// <exception cref="InvalidOperationException">A payload open was attempted.</exception>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        OpenCalls++;
        throw new InvalidOperationException("Metadata expansion must not open payloads.");
    }

    /// <summary>Records explicit owner retirement separately from enumeration disposal.</summary>
    /// <returns>Immediate cleanup completion.</returns>
    public ValueTask DisposeAsync()
    {
        SourceDisposals++;
        return ValueTask.CompletedTask;
    }

    /// <summary>Adds an immutable metadata occurrence without allocating payload bytes.</summary>
    /// <param name="path">The original virtual path.</param>
    /// <param name="occurrence">An optional opaque archive or resource-language identity.</param>
    /// <param name="provenance">Optional original source metadata.</param>
    /// <returns>The exact metadata object returned by enumeration.</returns>
    internal AssetEntry Add(string path, string? occurrence = null, string? provenance = null)
    {
        var entry = new AssetEntry(new AssetReference(Id, path, occurrence), null, "model/test", provenance);
        _entries.Add(entry);
        return entry;
    }
}
