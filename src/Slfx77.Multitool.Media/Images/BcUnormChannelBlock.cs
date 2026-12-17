namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes the common unsigned channel block used by BC3 alpha, BC4 red and BC5 red/green.</summary>
internal static class BcUnormChannelBlock
{
    /// <summary>Builds the endpoint-ordered byte palette and unpacks sixteen little-endian three-bit selectors.</summary>
    /// <param name="block">At least eight borrowed bytes: two unsigned endpoints followed by six selector bytes.</param>
    /// <param name="values">At least sixteen output bytes receiving one top-left, row-major channel block.</param>
    /// <remarks>
    ///     Interpolation uses integer division without rounding. Descending endpoints provide six interpolated
    ///     entries; increasing or equal endpoints provide four interpolated entries followed by zero and 255.
    ///     Callers admit source and destination extents before invoking this allocation-free block primitive.
    /// </remarks>
    internal static void Decode(ReadOnlySpan<byte> block, Span<byte> values)
    {
        Span<byte> palette = stackalloc byte[8];
        palette[0] = block[0];
        palette[1] = block[1];
        if (palette[0] > palette[1])
        {
            for (var index = 1; index <= 6; index++)
            {
                palette[index + 1] = (byte)(((7 - index) * palette[0] + index * palette[1]) / 7);
            }
        }
        else
        {
            for (var index = 1; index <= 4; index++)
            {
                palette[index + 1] = (byte)(((5 - index) * palette[0] + index * palette[1]) / 5);
            }

            palette[6] = 0;
            palette[7] = byte.MaxValue;
        }

        ulong indices = 0;
        for (var index = 0; index < 6; index++)
        {
            indices |= (ulong)block[index + 2] << (index * 8);
        }

        for (var pixel = 0; pixel < 16; pixel++)
        {
            values[pixel] = palette[(int)((indices >> (pixel * 3)) & 7)];
        }
    }
}
