// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Supplies tiny exact occurrences and records borrowed source and owned stream retirement.</summary>
internal sealed class ModelPackageTestSource : IAssetSource
{
    private readonly Dictionary<AssetReference, byte[]> _payloads = new();

    /// <summary>The ordered source/cache lifetime observations.</summary>
    internal List<string> Events { get; } = [];

    /// <summary>The original references supplied to every probe and full open.</summary>
    internal List<AssetReference> Opened { get; } = [];

    /// <summary>Every owned stream opened by an operation.</summary>
    internal List<ModelPackageTestStream> Streams { get; } = [];

    /// <summary>The caller's source retirement count.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>An optional failure for each full-input retirement; bounded recognition is unaffected.</summary>
    internal Exception? FullInputDisposeFailure { get; set; }

    /// <summary>The stable source identity.</summary>
    public string Id => "package-fixture";

    /// <summary>A label that must never be treated as a physical path.</summary>
    public string DisplayName => "Borrowed package fixture";

    /// <summary>The exact virtual-path comparer.</summary>
    public StringComparer PathComparer => StringComparer.Ordinal;

    /// <summary>Enumerates metadata only.</summary>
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

    /// <summary>Opens only the complete registered occurrence and leaves its ownership with the operation.</summary>
    public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(DisposeCalls != 0, this);
        cancellationToken.ThrowIfCancellationRequested();
        Opened.Add(reference);
        var number = Opened.Count;
        var stream = new ModelPackageTestStream(_payloads[reference], () => Events.Add("stream:" + number))
        {
            DisposeFailure = number % 2 == 0 ? FullInputDisposeFailure : null
        };
        Streams.Add(stream);
        return ValueTask.FromResult<Stream>(stream);
    }

    /// <summary>Records explicit caller retirement separately from input-stream cleanup.</summary>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        Events.Add("source");
        return ValueTask.CompletedTask;
    }

    /// <summary>Adds an independently identified occurrence without accessing disk.</summary>
    internal ModelSourceItem Add(string path = "model.nif", string occurrence = "entry:7", byte[]? bytes = null)
    {
        var reference = new AssetReference(Id, path, occurrence);
        var payload = bytes?.ToArray() ?? "MDL1"u8.ToArray();
        _payloads.Add(reference, payload);
        return new ModelSourceItem(this, new AssetEntry(reference, payload.Length, Provenance: occurrence));
    }
}
