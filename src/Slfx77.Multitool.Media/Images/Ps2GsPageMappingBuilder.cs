// SPDX-License-Identifier: 0BSD
// Hardware-address composition from Sony GS User's Manual v6.0 (April 2002),
// sections 8.1-8.3.4 (pp. 161-169) and 8.6 (pp. 172-175).
// Historical donor provenance remains in Ps2GsUploadMapping.NOTICE.md.
// The authored replacement uses root 0BSD; historical imports are not relicensed.

namespace Slfx77.Multitool.Media.Images;

/// <summary>Composes indexed and CT32 addresses in the same GS page while preserving the public upload packing.</summary>
internal static class Ps2GsPageMappingBuilder
{
    /// <summary>Maps indexed bytes through GS memory into the existing CT32 upload rectangle.</summary>
    /// <param name="width">The original logical image width.</param>
    /// <param name="height">The original logical image height.</param>
    /// <returns>New upload-position-to-source-byte labels, with zero in unfilled slots.</returns>
    /// <remarks>Legacy page packing, unchecked dimension arithmetic and truncation remain boundary behavior.</remarks>
    internal static int[] BuildConv8To32Mapping(int width, int height)
    {
        return BuildPageMapping(width, height, false);
    }

    /// <summary>Maps indexed nibbles through GS memory into the existing CT32 upload rectangle.</summary>
    /// <param name="width">The original logical image width.</param>
    /// <param name="height">The original logical image height.</param>
    /// <returns>New upload-position-to-source-nibble labels, with zero in unfilled slots.</returns>
    /// <remarks>Legacy page packing, unchecked dimension arithmetic and truncation remain boundary behavior.</remarks>
    internal static int[] BuildConv4To32Mapping(int width, int height)
    {
        return BuildPageMapping(width, height, true);
    }

    /// <summary>Projects the historical source and upload rectangles through a fixed GS page of position labels.</summary>
    private static int[] BuildPageMapping(int width, int height, bool fourBit)
    {
        const int inputPageWidth = 128;
        var inputPageHeight = fourBit ? 128 : 64;
        var uploadLanes = fourBit ? 8 : 4;
        var uploadRowLength = 64 * uploadLanes;
        var pagesAcross = (width - 1) / inputPageWidth + 1;
        var pagesDown = (height - 1) / inputPageHeight + 1;

        // These rectangles are the former API's packing contract, including the transposed
        // T4 subpage rectangle and floor division of incomplete upload rows. They are not a
        // new hardware eligibility rule and must not be rounded up to cover missing pixels.
        var sourceRowLength = pagesAcross == 1 ? width : inputPageWidth;
        var sourceRows = pagesDown == 1 ? height : inputPageHeight;
        int destinationRowLength;
        int destinationRows;
        if (fourBit)
        {
            destinationRowLength = pagesDown == 1 ? height * 4 : uploadRowLength;
            destinationRows = pagesAcross == 1 ? width / 4 : 32;
        }
        else
        {
            destinationRowLength = pagesAcross == 1 ? width * 2 : uploadRowLength;
            destinationRows = pagesDown == 1 ? height / 2 : 32;
        }

        var destinationPageRows = fourBit ? 32 : destinationRows;
        var mapping = new int[width * height];

        for (var pageY = 0; pageY < pagesDown; pageY++)
        {
            for (var pageX = 0; pageX < pagesAcross; pageX++)
            {
                var page = new int[inputPageWidth * inputPageHeight];
                var sourceStart = sourceRowLength * inputPageHeight * pagesAcross * pageY + sourceRowLength * pageX;
                FillIndexedPage(page, mapping.Length, sourceRows, sourceRowLength,
                    sourceRowLength * pagesAcross, sourceStart, fourBit);
                var destinationStart = destinationRowLength * destinationPageRows * pagesAcross * pageY +
                                       destinationRowLength * pageX;
                ReadUploadPage(page, mapping, destinationRows, destinationRowLength,
                    destinationRowLength * pagesAcross, destinationStart, uploadLanes);
            }
        }

        return mapping;
    }

    /// <summary>Writes source position labels through indexed addresses, retaining incomplete-page zero fill.</summary>
    private static void FillIndexedPage(int[] page, int sourceLength, int rows, int columns,
        int rowStride, int firstSource, bool fourBit)
    {
        for (var row = 0; row < rows; row++)
        {
            var sourceStart = firstSource + row * rowStride;
            for (var column = 0; column < columns; column++)
            {
                var sourceIndex = sourceStart + column;
                if (sourceIndex < sourceLength)
                {
                    // Preserve the former identity-array and fixed-page index failures.
                    var linearPageIndex = row * 128 + column;
                    if (sourceIndex < 0 || (uint)linearPageIndex >= (uint)page.Length)
                    {
                        throw new IndexOutOfRangeException();
                    }

                    var address = fourBit
                        ? Indexed4NibbleOffset(column, row)
                        : Indexed8ByteOffset(column, row);
                    page[address] = sourceIndex;
                }
            }
        }
    }

    /// <summary>Reads the selected CT32 transfer rectangle from the same physical page.</summary>
    private static void ReadUploadPage(int[] page, int[] mapping, int rows, int columns,
        int rowStride, int firstDestination, int lanes)
    {
        for (var row = 0; row < rows; row++)
        {
            var destinationStart = firstDestination + row * rowStride;
            for (var column = 0; column < columns; column++)
            {
                var destinationIndex = destinationStart + column;
                if (destinationIndex < mapping.Length)
                {
                    var linearPageIndex = row * 64 * lanes + column;
                    if ((uint)linearPageIndex >= (uint)page.Length)
                    {
                        throw new IndexOutOfRangeException();
                    }

                    var word = Color32WordOffset(column / lanes, row);
                    mapping[destinationIndex] = page[word * lanes + column % lanes];
                }
            }
        }
    }

    /// <summary>Addresses a CT32 word within its 64 by 32 page (manual section 8.3.1, p. 164).</summary>
    private static int Color32WordOffset(int x, int y)
    {
        var block = InterleaveBlock32(x / 8, y / 8);
        var column = y % 8 / 2;
        var word = (x & 1) | ((x & 6) << 1) | ((y & 1) << 1);
        return block * 64 + column * 16 + word;
    }

    /// <summary>Addresses an indexed byte within its 128 by 64 page (section 8.3.3, pp. 166-167).</summary>
    private static int Indexed8ByteOffset(int x, int y)
    {
        var block = InterleaveBlock32(x / 16, y / 16);
        var column = y % 16 / 4;
        var word = IndexedColumnWord(x, y);
        var lane = ((x >> 3) & 1) * 2 + ((y >> 1) & 1);
        return block * 256 + column * 64 + word * 4 + lane;
    }

    /// <summary>Addresses an indexed nibble within its 128 by 128 page (section 8.3.4, pp. 168-169).</summary>
    internal static int Indexed4NibbleOffset(int x, int y)
    {
        var block = Standard16Block(x / 32, y / 16);
        var column = y % 16 / 4;
        var word = IndexedColumnWord(x, y);
        var lane = ((x >> 3) & 3) * 2 + ((y >> 1) & 1);
        return block * 512 + column * 128 + word * 8 + lane;
    }

    /// <summary>Interleaves the page's eight by four block coordinates for CT32 and T8.</summary>
    private static int InterleaveBlock32(int x, int y)
    {
        return (x & 1) | ((y & 1) << 1) | ((x & 2) << 1) | ((y & 2) << 2) | ((x & 4) << 2);
    }

    /// <summary>Interleaves the four by eight standard CT16/T4 block coordinates (pp. 165 and 168).</summary>
    internal static int Standard16Block(int x, int y)
    {
        return (y & 1) | ((x & 1) << 1) | ((y & 2) << 1) | ((x & 2) << 2) | ((y & 4) << 2);
    }

    /// <summary>Composes the indexed column word, including its alternating-column XOR (pp. 167 and 169).</summary>
    private static int IndexedColumnWord(int x, int y)
    {
        var word = (x & 1) | ((x & 6) << 1) | ((y & 1) << 1);
        return word ^ ((((y >> 1) ^ (y >> 2)) & 1) << 3);
    }
}
