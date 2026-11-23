using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Supplies exact small occurrences and records source borrowing, probe opens and stream retirement.</summary>
internal sealed class ModelOutputTestSource : IAssetSource
{
    private readonly Dictionary<AssetReference, byte[]> _payloads = new();
    private bool _disposed;

    /// <summary>The original complete references supplied to payload opening.</summary>
    internal List<AssetReference> Opened { get; } = [];

    /// <summary>The observed stream and source cleanup order.</summary>
    internal List<string> Events { get; } = [];

    /// <summary>The number of retired probe streams.</summary>
    internal int StreamDisposals { get; private set; }

    /// <summary>The number of explicit source retirements.</summary>
    internal int SourceDisposals { get; private set; }

    /// <summary>An optional read callback used to request cancellation or emulate a damaged stream.</summary>
    internal Action? OnRead { get; set; }

    /// <summary>An optional failure for a selected occurrence before its stream opens.</summary>
    internal Func<AssetReference, Exception?>? OpenFailure { get; set; }

    /// <summary>The fixture's stable identity, unrelated to physical filenames.</summary>
    public string Id => "planner-fixture";

    /// <summary>A display label that must never become an output filename.</summary>
    public string DisplayName => "Display label is not a path";

    /// <summary>The exact ordinal source-path semantics.</summary>
    public StringComparer PathComparer => StringComparer.Ordinal;

    /// <summary>Enumerates fixture metadata without opening payloads.</summary>
    /// <param name="prefix">An optional relative directory boundary.</param>
    /// <param name="cancellationToken">Cancels metadata enumeration.</param>
    /// <returns>The complete original occurrence identities.</returns>
    public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var (reference, payload) in _payloads)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (AssetPath.IsWithin(reference.Path, prefix ?? "", PathComparer))
            {
                yield return new AssetEntry(reference, payload.Length);
            }
        }

        await Task.CompletedTask;
    }

    /// <summary>Opens only an exact registered identity and leaves stream ownership with the planner.</summary>
    /// <param name="reference">The original source, path and occurrence identity.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>A counted read-only stream, or the configured occurrence failure.</returns>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        Opened.Add(reference);
        if (OpenFailure?.Invoke(reference) is { } failure)
        {
            throw failure;
        }

        var stream = new ModelOutputTestStream(_payloads[reference], OnRead, OnStreamDisposed);
        return ValueTask.FromResult<Stream>(stream);
    }

    /// <summary>Records source retirement separately from the planner's stream retirement.</summary>
    /// <returns>Immediate fixture cleanup completion.</returns>
    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        SourceDisposals++;
        Events.Add("source");
        return ValueTask.CompletedTask;
    }

    /// <summary>Adds a complete occurrence while retaining a private payload copy.</summary>
    /// <param name="path">The source-relative identity, independent of its physical mapping.</param>
    /// <param name="payload">The content signature; null supplies one supported four-byte model.</param>
    /// <param name="occurrence">The optional archive or resource occurrence identity.</param>
    /// <returns>An exact borrowed input carrying bounded metadata.</returns>
    internal ModelSourceItem Add(string path, byte[]? payload = null, string? occurrence = null)
    {
        var reference = new AssetReference(Id, path, occurrence);
        var bytes = (payload ?? "MDL1"u8.ToArray()).ToArray();
        _payloads.Add(reference, bytes);
        return new ModelSourceItem(this, new AssetEntry(reference, bytes.Length, Provenance: occurrence));
    }

    /// <summary>Records one stream retirement before the caller may release its retained source lease.</summary>
    private void OnStreamDisposed()
    {
        StreamDisposals++;
        Events.Add("stream");
    }
}
