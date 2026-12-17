using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Supplies observable streams while keeping source disposal separate from stream disposal.</summary>
/// <param name="open">The stream factory for each actual operation.</param>
internal sealed class OriginalExportTestSource(Func<CancellationToken, Stream> open) : IAssetSource
{
    /// <summary>The number of payload opens performed by the operation.</summary>
    internal int Opens { get; private set; }

    /// <summary>The number of source disposal calls, which belong only to the caller.</summary>
    internal int Disposals { get; private set; }

    /// <summary>An exact reference for the synthetic payload.</summary>
    internal AssetReference Reference => new(Id, "records/00000000");

    /// <summary>The unique immutable source identity.</summary>
    public string Id { get; } = "export-test-" + Guid.NewGuid().ToString("N");

    /// <summary>The fixture label, which is not an export identity.</summary>
    public string DisplayName => "Synthetic export source";

    /// <summary>The exact virtual-path comparison policy.</summary>
    public StringComparer PathComparer => StringComparer.Ordinal;

    /// <summary>Rejects implicit enumeration because an export request must already select an exact identity.</summary>
    /// <param name="prefix">Unused enumeration prefix.</param>
    /// <param name="cancellationToken">Unused enumeration token.</param>
    /// <returns>No sequence; this fixture always throws.</returns>
    public IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException("Original export must not enumerate its source.");
    }

    /// <summary>Opens the requested stream with the operation's original cancellation token.</summary>
    /// <param name="reference">The exact fixture reference.</param>
    /// <param name="cancellationToken">The token forwarded to the fixture factory.</param>
    /// <returns>The newly owned stream, without a new source owner.</returns>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        if (reference != Reference)
        {
            throw new ArgumentException("Unexpected fixture reference.", nameof(reference));
        }

        Opens++;
        return ValueTask.FromResult(open(cancellationToken));
    }

    /// <summary>Counts only source-owner disposal; returned streams have independent ownership.</summary>
    /// <returns>A completed retirement observation.</returns>
    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}
