using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Creates an in-memory asset fixture with observable disposal calls and a fixed list of virtual paths.</summary>
/// <param name="id">The identity and display name returned by the fixture.</param>
/// <param name="paths">The paths yielded in the supplied order during enumeration.</param>
internal sealed class TestAssetSource(string id, params string[] paths) : IAssetSource
{
    private int _disposeCount;

    /// <summary>Returns the number of disposal calls, including accidental repeated disposal.</summary>
    public int DisposeCount => _disposeCount;

    /// <summary>Returns the source identity supplied by the test.</summary>
    public string Id => id;

    /// <summary>Uses the test source identity as its display name.</summary>
    public string DisplayName => id;

    /// <summary>Compares fixture paths without case to exercise case-insensitive consumers.</summary>
    public StringComparer PathComparer => StringComparer.OrdinalIgnoreCase;

    /// <summary>Yields every configured path with zero length, checking cancellation before each result.</summary>
    /// <param name="prefix">Ignored by this fixed-list fixture; consumers must apply any required filtering.</param>
    /// <param name="cancellationToken">Stops enumeration before the next configured path.</param>
    public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new AssetEntry(new AssetReference(Id, path), 0);
        }

        await Task.CompletedTask;
    }

    /// <summary>Returns a new empty stream owned by the caller, without validating identity or cancellation.</summary>
    /// <param name="reference">Ignored because this fixture supplies metadata rather than asset bytes.</param>
    /// <param name="cancellationToken">Ignored by the immediate empty-stream fixture operation.</param>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        return ValueTask.FromResult<Stream>(new MemoryStream());
    }

    /// <summary>Atomically records each disposal call so lifecycle tests can detect duplicate source disposal.</summary>
    public ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _disposeCount);
        return ValueTask.CompletedTask;
    }
}
