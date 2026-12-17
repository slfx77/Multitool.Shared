using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Tests.Documents;

/// <summary>Admits one complete occurrence and records independent stream ownership without retaining a payload.</summary>
/// <param name="expected">The only accepted source/path/occurrence identity.</param>
/// <param name="open">Creates an independently owned stream retaining the opening token.</param>
internal sealed class AssetContentReadTestSource(
    AssetReference expected,
    Func<CancellationToken, AssetContentReadTestStream> open) : IAssetSource
{
    /// <summary>Successfully opened, caller-owned streams in creation order.</summary>
    internal List<AssetContentReadTestStream> Streams { get; } = [];

    /// <summary>The complete references actually passed to the source.</summary>
    internal List<AssetReference> OpenedReferences { get; } = [];

    /// <summary>The number of source retirement attempts.</summary>
    internal int Disposals { get; private set; }

    /// <summary>The number of upcoming source retirement failures before release succeeds.</summary>
    internal int DisposalFailures { get; set; }

    /// <summary>The exact transient failure returned by an unsuccessful source retirement.</summary>
    internal IOException DisposalFailure { get; } = new("Injected source retirement failure.");

    /// <summary>The exact source identity.</summary>
    public string Id => expected.SourceId;

    /// <summary>A label that is not used for admission.</summary>
    public string DisplayName => "Content reader fixture";

    /// <summary>Fixture paths use ordinal comparisons.</summary>
    public StringComparer PathComparer => StringComparer.Ordinal;

    /// <summary>Provides an empty metadata catalog because reader admission uses the supplied exact reference.</summary>
    /// <param name="prefix">Unused metadata prefix.</param>
    /// <param name="cancellationToken">Cancels enumeration.</param>
    /// <returns>No entries.</returns>
    public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.CompletedTask;
        yield break;
    }

    /// <summary>Rejects path-only aliases and returns a stream only for the exact occurrence.</summary>
    /// <param name="reference">The complete reference received from the reader.</param>
    /// <param name="cancellationToken">The opening token retained by the stream to exercise source implementations.</param>
    /// <returns>An independently owned readable stream.</returns>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Disposals != 0, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (reference != expected)
        {
            throw new FileNotFoundException("Unknown fixture occurrence.");
        }

        var stream = open(cancellationToken);
        OpenedReferences.Add(reference);
        Streams.Add(stream);
        return ValueTask.FromResult<Stream>(stream);
    }

    /// <summary>Records source retirement independently of the streams retained by the reader.</summary>
    /// <returns>Completed retirement, or the exact configured transient source failure.</returns>
    public ValueTask DisposeAsync()
    {
        Disposals++;
        if (DisposalFailures > 0)
        {
            DisposalFailures--;
            return ValueTask.FromException(DisposalFailure);
        }

        return ValueTask.CompletedTask;
    }
}
