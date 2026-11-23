// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Inspects admitted DDS headers and authored mip extents without owning source data.</summary>
internal static class DdsImageInspection
{
    /// <summary>Validates headers and the exact level-zero extent without decoding or copying image pixels.</summary>
    internal static DdsImageInfo Inspect(ReadOnlySpan<byte> content, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = DdsHeaderReader.ReadHeader(content, content.Length);
        var level = header.Levels[0];
        var channels = header.Layout.Channels;
        if (header.Compression == "BC1")
        {
            channels = Bc1BlockInspector.UsesTransparency(content.Slice((int)level.EncodedOffset, (int)level.EncodedLength),
                header.Width, header.Height, cancellationToken)
                ? "RGBA"
                : "RGB";
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new DdsImageInfo(header.Width, header.Height, header.DeclaredMipCount, header.HasMipCountFlag,
            (int)level.EncodedOffset, (int)level.EncodedLength, (int)level.RowPitch, header.Layout, channels,
            header.AlphaMode);
    }

    /// <summary>Reads metadata from header bytes without requiring or validating any image payload.</summary>
    internal static DdsImageInfo InspectHeader(ReadOnlySpan<byte> content, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = DdsHeaderReader.ReadHeader(content, null);
        var level = header.Levels[0];
        if (level.EncodedLength > int.MaxValue || level.RowPitch > int.MaxValue)
        {
            throw new InvalidDataException("The DDS level-zero extent exceeds supported metadata limits.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DdsImageInfo(header.Width, header.Height, header.DeclaredMipCount, header.HasMipCountFlag,
            (int)level.EncodedOffset, (int)level.EncodedLength, (int)level.RowPitch, header.Layout,
            header.Compression == "BC1" ? "RGBA" : header.Layout.Channels, header.AlphaMode);
    }

    /// <summary>Reads at most 148 header bytes and validates every declared mip extent without buffering image payloads.</summary>
    internal static DdsMipChainInfo InspectMipChain(Stream input, CancellationToken cancellationToken = default)
    {
        return InspectMipChainCore(input, false, cancellationToken);
    }

    /// <summary>Shares the same complete extent validation with the explicit signed-BC5 inspection route.</summary>
    /// <param name="input">Borrowed seekable source, restored before return or failure.</param>
    /// <param name="allowBc5Snorm">Whether the signed-only caller also admits the two explicit BC5 SNORM identities.</param>
    /// <param name="cancellationToken">Cancels header reads and each declared level.</param>
    /// <returns>Validated source extents without retaining or reading image payloads.</returns>
    internal static DdsMipChainInfo InspectMipChainCore(Stream input, bool allowBc5Snorm,
        CancellationToken cancellationToken)
    {
        var start = DdsStreamReader.RequireStream(input, cancellationToken);
        try
        {
            var available = input.Length - start;
            var header = DdsHeaderReader.ReadStreamHeader(input, available, cancellationToken, allowBc5Snorm);
            var count = (int)Math.Max(1u, header.DeclaredMipCount);
            var first = header.Levels[0];
            if (count > 1 && header.Layout.BlockBytes == 0 &&
                first.RowPitch != (long)first.Width * (header.BitsPerPixel / 8))
            {
                throw new NotSupportedException(
                    "A padded DDS mip chain requires an explicit lower-level row alignment adapter.");
            }

            var levels = new DdsMipLevelInfo[count];
            levels[0] = first;
            var width = first.Width;
            var height = first.Height;
            var offset = first.EncodedOffset + first.EncodedLength;
            for (var level = 1; level < count; level++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
                var pitch = header.Layout.BlockBytes == 0
                    ? (long)width * (header.BitsPerPixel / 8)
                    : ((long)width + 3) / 4 * header.Layout.BlockBytes;
                var rows = header.Layout.BlockBytes == 0 ? height : ((long)height + 3) / 4;
                var length = pitch * rows; // Lower dimensions cannot exceed the already admitted level-zero extent.
                if (offset > available || length > available - offset)
                {
                    throw new InvalidDataException("An authored DDS mip level extends beyond the borrowed source.");
                }

                levels[level] = new DdsMipLevelInfo(level, width, height, pitch, offset, length);
                offset += length;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new DdsMipChainInfo(header.DeclaredMipCount, header.HasMipCountFlag, header.Layout, header.AlphaMode,
                levels);
        }
        finally
        {
            input.Position = start;
        }
    }
}
