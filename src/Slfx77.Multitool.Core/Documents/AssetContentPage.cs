namespace Slfx77.Multitool.Core.Documents;

/// <summary>A bounded owned snapshot of original bytes, independent of any reader cursor or source lifetime.</summary>
public sealed class AssetContentPage
{
    private readonly byte[] _bytes;

    /// <summary>Copies one validated byte window without retaining mutable caller storage.</summary>
    /// <param name="offset">The nonnegative original offset of the first byte.</param>
    /// <param name="totalLength">The complete nonnegative declared asset length.</param>
    /// <param name="bytes">The original window, no larger than the reader's maximum page and wholly inside the asset.</param>
    /// <exception cref="ArgumentOutOfRangeException">The offset, total length or window extent is invalid.</exception>
    public AssetContentPage(long offset, long totalLength, ReadOnlySpan<byte> bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalLength);
        if (offset < 0 || offset > totalLength)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        if (bytes.Length > AssetContentReader.MaximumReadBytes || bytes.Length > totalLength - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes));
        }

        _bytes = bytes.ToArray();
        Offset = offset;
        TotalLength = totalLength;
    }

    /// <summary>The exact original byte offset, including the complete length for an empty final page.</summary>
    public long Offset { get; }

    /// <summary>The complete asset length against which the page was read.</summary>
    public long TotalLength { get; }

    /// <summary>The independently owned original bytes, unaffected by subsequent reads or reader retirement.</summary>
    public ReadOnlyMemory<byte> Bytes => _bytes;
}
