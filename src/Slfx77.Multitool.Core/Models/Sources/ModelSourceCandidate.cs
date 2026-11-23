using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Owns a bounded content prefix and immutable metadata, with no source or stream access.</summary>
public sealed class ModelSourceCandidate
{
    /// <summary>The inclusive maximum bytes that planning may read from one source occurrence.</summary>
    public const int MaximumProbeBytes = 64 * 1024;

    private readonly byte[] _content;

    /// <summary>Copies a content prefix so later caller mutations cannot alter probe results.</summary>
    /// <param name="entry">Immutable occurrence metadata, preserved without path reinterpretation.</param>
    /// <param name="content">Bytes starting at source offset zero, at most 64 KiB.</param>
    /// <param name="isComplete">Whether the prefix is known to contain the entire source.</param>
    /// <exception cref="ArgumentException">Content exceeds the probe budget or metadata declares a negative length.</exception>
    public ModelSourceCandidate(AssetEntry entry, ReadOnlySpan<byte> content, bool isComplete = false)
    {
        Validate(entry, content.Length);
        Entry = entry;
        _content = content.ToArray();
        ContentLength = content.Length;
        IsComplete = isComplete;
    }

    /// <summary>Takes the helper's private bounded allocation without exposing or copying its mutable storage.</summary>
    private ModelSourceCandidate(AssetEntry entry, byte[] ownedContent, int contentLength, bool isComplete)
    {
        Validate(entry, contentLength);
        Entry = entry;
        _content = ownedContent;
        ContentLength = contentLength;
        IsComplete = isComplete;
    }

    /// <summary>The original immutable source metadata.</summary>
    public AssetEntry Entry { get; }

    /// <summary>The exact source occurrence represented by these bytes.</summary>
    public AssetReference Reference => Entry.Reference;

    /// <summary>The declared source length, independent of the bounded prefix size.</summary>
    public long? Length => Entry.Length;

    /// <summary>The owned prefix as a read-only span; no mutable array or source handle escapes.</summary>
    public ReadOnlySpan<byte> Content => _content.AsSpan(0, ContentLength);

    /// <summary>The actual bytes obtained, independent of possibly stale declared metadata.</summary>
    public int ContentLength { get; }

    /// <summary>Whether the caller explicitly declared complete content or the helper observed EOF within its byte budget.</summary>
    public bool IsComplete { get; }

    /// <summary>Reads at most 64 KiB from the exact retained occurrence, then disposes only the probe stream.</summary>
    /// <param name="item">A borrowed item whose owner remains retained by the caller.</param>
    /// <param name="cancellationToken">Cancels before opening and between bounded reads.</param>
    /// <returns>An owned candidate without retaining the item, source or stream.</returns>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <exception cref="InvalidDataException">A stream reports an invalid read count.</exception>
    public static async ValueTask<ModelSourceCandidate> CreateAsync(ModelSourceItem item,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        cancellationToken.ThrowIfCancellationRequested();
        await using var input = await item.OpenReadAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = new byte[MaximumProbeBytes];
        var count = 0;
        var complete = false;
        while (count < bytes.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = await input.ReadAsync(bytes.AsMemory(count), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (read < 0 || read > bytes.Length - count)
            {
                throw new InvalidDataException("The source returned an invalid probe read count.");
            }

            if (read == 0)
            {
                complete = true;
                break;
            }

            count += read;
        }

        return new ModelSourceCandidate(item.Entry, bytes, count, complete);
    }

    /// <summary>Rejects impossible metadata and oversized allocations before copying content.</summary>
    private static void Validate(AssetEntry entry, int contentLength)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(entry.Reference);
        if (contentLength > MaximumProbeBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(contentLength), "The content probe exceeds 64 KiB.");
        }

        if (entry.Length < 0)
        {
            throw new ArgumentException("The source declares a negative length.", nameof(entry));
        }
    }
}
