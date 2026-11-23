using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Provides observable retryable cleanup through the real browser source ownership API.</summary>
/// <param name="id">The identity of this source.</param>
/// <param name="attempts">Controlled attempts, followed by immediately successful cleanup if retried again.</param>
internal sealed class BrowserSessionRetirementTestSource(
    string id,
    params BrowserSessionRetirementTestAttempt[] attempts) : IAssetSource
{
    private int _disposeCount;
    private int _successfulDisposeCount;

    /// <summary>Counts all cleanup attempts, including failures, cancellations, and accidental repeats.</summary>
    internal int DisposeCount => Volatile.Read(ref _disposeCount);

    /// <summary>Counts successful resource cleanup independently of failed attempts.</summary>
    internal int SuccessfulDisposeCount => Volatile.Read(ref _successfulDisposeCount);

    /// <summary>Identifies this source independently of its session generation.</summary>
    public string Id => id;

    /// <summary>Uses the source identity as its display name.</summary>
    public string DisplayName => id;

    /// <summary>Compares fixture paths exactly.</summary>
    public StringComparer PathComparer => StringComparer.Ordinal;

    /// <summary>Rejects enumeration because this source exercises resource ownership.</summary>
    /// <param name="prefix">Unused path prefix.</param>
    /// <param name="cancellationToken">Unused enumeration cancellation.</param>
    /// <returns>No enumeration is supplied.</returns>
    /// <exception cref="NotSupportedException">Enumeration is outside this fixture's scope.</exception>
    public IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects reads because cleanup is the controlled resource operation.</summary>
    /// <param name="reference">Unused asset reference.</param>
    /// <param name="cancellationToken">Unused read cancellation.</param>
    /// <returns>No stream is supplied.</returns>
    /// <exception cref="NotSupportedException">Reading is outside this fixture's scope.</exception>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    /// <summary>Records each actual cleanup attempt and executes its independently controlled outcome.</summary>
    /// <returns>Completion of the attempted source cleanup.</returns>
    public async ValueTask DisposeAsync()
    {
        var attempt = Interlocked.Increment(ref _disposeCount) - 1;
        if (attempt < attempts.Length)
        {
            await attempts[attempt].RunAsync();
        }

        Interlocked.Increment(ref _successfulDisposeCount);
    }
}
