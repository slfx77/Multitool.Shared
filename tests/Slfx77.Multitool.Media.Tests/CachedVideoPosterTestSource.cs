using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Returns exact synthetic occurrence streams while exposing source and stream ownership separately.</summary>
internal sealed class CachedVideoPosterTestSource : IAssetSource
{
    private readonly Func<Stream> _open;

    /// <summary>Registers one exact occurrence and a factory that transfers each opened stream to its caller.</summary>
    /// <param name="reference">The complete admitted occurrence.</param>
    /// <param name="open">Independent stream factory.</param>
    internal CachedVideoPosterTestSource(AssetReference reference, Func<Stream> open)
    {
        Reference = reference;
        _open = open;
    }

    /// <summary>Gets the admitted source occurrence.</summary>
    internal AssetReference Reference { get; }

    /// <summary>Gets the number of successful opening attempts.</summary>
    internal int OpenCalls { get; private set; }

    /// <summary>Gets whether the caller's source owner has retired.</summary>
    internal bool Disposed { get; private set; }

    /// <summary>Gets the exact registered source identity.</summary>
    public string Id => Reference.SourceId;

    /// <summary>Gets a fixed test label independent of cache identity.</summary>
    public string DisplayName => "Synthetic poster source";

    /// <summary>Uses exact virtual path comparison.</summary>
    public StringComparer PathComparer => StringComparer.Ordinal;

    /// <summary>Rejects enumeration because these tests exercise explicit occurrence reads only.</summary>
    /// <param name="prefix">Unused virtual prefix.</param>
    /// <param name="cancellationToken">Unused enumeration token.</param>
    /// <returns>No enumerable; unsupported access always throws.</returns>
    public IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    /// <summary>Checks all identity fields and caller cancellation before transferring the factory's stream.</summary>
    /// <param name="reference">Requested exact occurrence.</param>
    /// <param name="cancellationToken">Opening cancellation.</param>
    /// <returns>A readable stream owned by the requesting operation.</returns>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (reference != Reference)
        {
            throw new ArgumentException("Unknown test occurrence.", nameof(reference));
        }

        OpenCalls++;
        return ValueTask.FromResult(_open());
    }

    /// <summary>Marks source retirement without claiming ownership of already transferred streams.</summary>
    /// <returns>Completed source retirement.</returns>
    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
