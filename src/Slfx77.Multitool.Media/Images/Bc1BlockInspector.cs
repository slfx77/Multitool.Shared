using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Inspects already linear BC1 level-zero blocks without decoding or allocating pixel storage.</summary>
public static class Bc1BlockInspector
{
    /// <summary>Reports whether a three-color BC1 block selects its transparent entry for an actual image texel.</summary>
    /// <param name="levelZeroBlocks">
    ///     Exactly one level of eight-byte, little-endian BC1 blocks in row-major order,
    ///     borrowed only until this method returns and kept unchanged by its owner during inspection.
    /// </param>
    /// <param name="width">The positive level-zero image width in texels.</param>
    /// <param name="height">The positive level-zero image height in texels.</param>
    /// <param name="cancellationToken">Cancels before admission, between blocks and before returning.</param>
    /// <returns>
    ///     True only when color endpoint zero is less than or equal to endpoint one and an in-bounds texel
    ///     uses selector three. Selectors outside a partial edge block's image extent are ignored.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Either image dimension is not positive.</exception>
    /// <exception cref="InvalidDataException">The supplied bytes do not exactly match the checked encoded extent.</exception>
    /// <exception cref="OperationCanceledException">Inspection is canceled; no partial classification is returned.</exception>
    /// <remarks>
    ///     Container headers, mip offsets, tiling, endianness conversion and any forced four-color game
    ///     interpretation remain adapter responsibilities. This method shares BC1 endpoint and selector semantics
    ///     with <see cref="S3tcDecoder" /> and performs no color expansion, pixel decoding or successful-path allocation.
    ///     Worst-case work is linear in the encoded block count; auxiliary space is constant.
    /// </remarks>
    public static bool UsesTransparency(ReadOnlySpan<byte> levelZeroBlocks, int width, int height,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var requiredBytes = S3tcDecoder.GetEncodedLength(width, height, S3tcFormat.Bc1PunchThroughAlpha);
        if (levelZeroBlocks.Length != requiredBytes)
        {
            throw new InvalidDataException(
                "BC1 level-zero bytes must exactly match the declared image's complete blocks.");
        }

        var blocksWide = (int)(((long)width + 3) / 4);
        var blocksHigh = (int)(((long)height + 3) / 4);
        var offset = 0;
        for (var blockY = 0; blockY < blocksHigh; blockY++)
        {
            var validRows = Math.Min(4, height - blockY * 4);
            for (var blockX = 0; blockX < blocksWide; blockX++, offset += 8)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var block = levelZeroBlocks.Slice(offset, 8);
                var color0 = BinaryPrimitives.ReadUInt16LittleEndian(block);
                var color1 = BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
                if (color0 > color1)
                {
                    continue;
                }

                var selectors = BinaryPrimitives.ReadUInt32LittleEndian(block[4..]);
                var validColumns = Math.Min(4, width - blockX * 4);
                for (var row = 0; row < validRows; row++)
                {
                    for (var column = 0; column < validColumns; column++)
                    {
                        var shift = (row * 4 + column) * 2;
                        if (((selectors >> shift) & 3) != 3)
                        {
                            continue;
                        }

                        cancellationToken.ThrowIfCancellationRequested();
                        return true;
                    }
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return false;
    }
}
