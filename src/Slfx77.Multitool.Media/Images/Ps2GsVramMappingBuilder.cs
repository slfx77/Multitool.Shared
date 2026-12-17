// SPDX-License-Identifier: 0BSD
// Hardware-address composition from Sony GS User's Manual v6.0 (April 2002),
// sections 8.1-8.3.4 (pp. 161-169). Historical donor provenance remains in
// Ps2GsUploadMapping.NOTICE.md. Root 0BSD covers the authored replacement only.

namespace Slfx77.Multitool.Media.Images;

/// <summary>Composes T4 and CT16 addresses through the existing padded GS label-storage extent.</summary>
internal static class Ps2GsVramMappingBuilder
{
    /// <summary>Builds a T4-to-CT16 upload map while retaining the former packing and missing-nibble policy.</summary>
    /// <param name="width">The caller-selected indexed width; upload width remains width divided by two.</param>
    /// <param name="height">The caller-selected height; upload height remains height divided by two.</param>
    /// <returns>Fresh upload-nibble-to-source-nibble labels, with minus one for unwritten positions.</returns>
    /// <remarks>Legacy pitches, padded extent, unchecked arithmetic and allocation/indexing failures remain unchanged.</remarks>
    internal static int[] BuildConv4To16Mapping(int width, int height)
    {
        var totalNibbles = width * height;
        var indexedPages = Math.Max(width, 128) / 128 * (Math.Max(height, 128) / 128);
        var colorPages = Math.Max(width / 2, 64) / 64 * (Math.Max(height / 2, 64) / 64);
        var storage = new int[Math.Max(indexedPages * 32, colorPages * 32) * 64 * 8];
        Array.Fill(storage, -1);

        // Preserve the former caller-visible pitch truncation: the indexed width is in
        // 128-texel pages; the CT16 transfer pitch is still the selected 64-pixel-unit value.
        var indexedPitch = Math.Max(width / 128, 1);
        var colorPitch = Math.Max(width / 2 / 128, 1) * 2;
        var sourceIndex = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var page = x / 128 + y / 128 * indexedPitch;
                var address = page * 16384 + Ps2GsPageMappingBuilder.Indexed4NibbleOffset(x % 128, y % 128);
                if (address < storage.Length)
                {
                    storage[address] = sourceIndex;
                }

                sourceIndex++;
            }
        }

        var mapping = new int[totalNibbles];
        Array.Fill(mapping, -1);
        var destination = 0;
        for (var y = 0; y < height / 2; y++)
        {
            for (var x = 0; x < width / 2; x++)
            {
                var page = x / 64 + y / 64 * colorPitch;
                var block = Ps2GsPageMappingBuilder.Standard16Block(x % 64 / 16, y % 64 / 8);
                var column = y % 8 / 2;
                var word = page * 2048 + block * 64 + column * 16 + Ps2Gs16Addressing.ColumnWord(x, y);
                var firstNibble = word * 8 + ((x >> 3) & 1) * 4;
                for (var lane = 0; lane < 4 && destination < mapping.Length; lane++)
                {
                    var address = firstNibble + lane;
                    if (address < storage.Length)
                    {
                        mapping[destination] = storage[address];
                    }

                    destination++;
                }
            }
        }

        return mapping;
    }
}
