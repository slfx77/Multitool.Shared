// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using PackedRange = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneUploadPacking.PackedRange;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Pins how the scene texture graph packs copy footprints into shared staging pages and charges them.</summary>
/// <remarks>
///     Footprint lengths follow D3D12's copyable-footprint rules, worked by hand: every row padded to a 256-byte pitch,
///     every subresource on a 512-byte offset, the last row unpadded. A 64 x 64 RGBA8 level is 16,384 bytes; its full
///     seven-level chain is 32,260 (levels at 0, 16,384, 24,576, 28,672, 30,720, 31,744 and 32,256, the last 4 bytes
///     long); a 32 x 32 level is 31 x 256 + 128 = 8,064 bytes; the white fallback pixel is 4. Every expectation is
///     computed from the documented rule, never by calling the packer twice. The native graph's use of these layouts
///     (copies from the shifted offsets, the adapter's size for each page) needs a device and is exercised by the
///     gallery's texture probes; this suite covers the arithmetic headless.
/// </remarks>
public sealed class SceneTextureUploadPackingTests
{
    /// <summary>The copy footprint of a 64 x 64 RGBA8 texture with its full seven-level chain.</summary>
    private const int FullChain64 = 32_260;

    /// <summary>The copy footprint of a single-level 64 x 64 RGBA8 texture.</summary>
    private const int Single64 = 16_384;

    /// <summary>The copy footprint of a single-level 32 x 32 RGBA8 texture (128-byte rows on a 256-byte pitch).</summary>
    private const int Single32 = 8_064;

    /// <summary>The copy footprint of the private one-pixel white fallback.</summary>
    private const int White = 4;

    /// <summary>The placement granule a committed upload buffer is allocated in (64 KiB).</summary>
    private const ulong Granule = 65_536;

    /// <summary>
    ///     Footprints share one page in resource order, each starting on the next 512-byte boundary after the previous
    ///     end, so every subresource offset inside each texture stays a multiple of 512.
    /// </summary>
    [Fact]
    public void PacksFootprintsInOrderOnTexturePlacementOffsets()
    {
        int[] lengths = [FullChain64, Single64, Single32, White];

        var layout = SceneUploadPacking.PackTextureFootprints(lengths, TestContext.Current.CancellationToken);

        Assert.Equal([
            new PackedRange(0, 0, FullChain64), new PackedRange(0, 32_768, Single64),
            new PackedRange(0, 49_152, Single32), new PackedRange(0, 57_344, White)
        ], layout.Ranges);
        Assert.Equal([57_348], layout.PageLengths);
        Assert.All(layout.Ranges, static range => Assert.Equal(0, range.Offset % 512));
    }

    /// <summary>
    ///     The texture alignment is D3D12_TEXTURE_DATA_PLACEMENT_ALIGNMENT, and the buffers' 256-byte range alignment
    ///     would misplace a texture: the second full chain would start at 32,512 and its level 1 at 48,896, both 256 past
    ///     a 512-byte boundary, an offset D3D12 refuses as a copy source.
    /// </summary>
    [Fact]
    public void BufferRangeAlignmentWouldMisplaceATextureFootprint()
    {
        int[] lengths = [FullChain64, FullChain64];
        var token = TestContext.Current.CancellationToken;

        var buffers = SceneUploadPacking.Pack(lengths, SceneUploadPacking.PageBytes, SceneUploadPacking.RangeAlignment,
            token);
        var textures = SceneUploadPacking.PackTextureFootprints(lengths, token);

        Assert.Equal(512, SceneUploadPacking.TextureFootprintAlignment);
        Assert.Equal(32_512, buffers.Ranges[1].Offset);
        Assert.Equal(256, (buffers.Ranges[1].Offset + Single64) % 512);
        Assert.Equal(32_768, textures.Ranges[1].Offset);
        Assert.Equal(0, (textures.Ranges[1].Offset + Single64) % 512);
    }

    /// <summary>
    ///     4,096 single-level 64 x 64 footprints fill a 64 MiB page exactly (the last ends on the page size and stays),
    ///     and the 4,097th opens a new page.
    /// </summary>
    [Fact]
    public void ClosesAPageOnlyWhenTheNextFootprintWouldEndPastIt()
    {
        var lengths = Enumerable.Repeat(Single64, 4_097).ToArray();

        var layout = SceneUploadPacking.PackTextureFootprints(lengths, TestContext.Current.CancellationToken);

        Assert.Equal([67_108_864, Single64], layout.PageLengths);
        Assert.Equal(new PackedRange(0, 67_092_480, Single64), layout.Ranges[4_095]);
        Assert.Equal(new PackedRange(1, 0, Single64), layout.Ranges[4_096]);
    }

    /// <summary>A footprint longer than a page gets a page of exactly its length, and packing resumes on a fresh page.</summary>
    [Fact]
    public void GivesAFootprintLargerThanAPageAPageOfItsOwn()
    {
        int[] lengths = [Single64, SceneUploadPacking.PageBytes + 4, Single64];

        var layout = SceneUploadPacking.PackTextureFootprints(lengths, TestContext.Current.CancellationToken);

        Assert.Equal([
            new PackedRange(0, 0, Single64), new PackedRange(1, 0, SceneUploadPacking.PageBytes + 4),
            new PackedRange(2, 0, Single64)
        ], layout.Ranges);
        Assert.Equal([Single64, SceneUploadPacking.PageBytes + 4, Single64], layout.PageLengths);
    }

    /// <summary>
    ///     A thousand single-level 64 x 64 textures share one 16,384,000-byte page, charged 250 granules by one query.
    ///     The near miss is the old rule, one upload buffer and so one 64 KiB granule per texture: 65,536,000 bytes, four
    ///     times the staging actually allocated.
    /// </summary>
    [Fact]
    public void ChargesEachPageOnceInsteadOfEachTexture()
    {
        var lengths = Enumerable.Repeat(Single64, 1_000).ToArray();
        var calls = 0;

        var layout = SceneUploadPacking.PackTextureFootprints(lengths, TestContext.Current.CancellationToken);
        var packed = SceneUploadPacking.SumPageCharges(layout.PageLengths, length =>
        {
            calls++;
            return BufferAllocation(length);
        });
        var perTexture = SceneUploadPacking.SumPageCharges(lengths, BufferAllocation);

        Assert.Equal([16_384_000], layout.PageLengths);
        Assert.Equal(1, calls);
        Assert.Equal(16_384_000UL, packed);
        Assert.Equal(65_536_000UL, perTexture);
    }

    /// <summary>
    ///     2,049 full-chain 64 x 64 footprints pack 2,048 to a page on a 32,768-byte stride: the full page ends at
    ///     67,108,356 and is charged 1,024 granules, the second holds one footprint and is charged one granule, 67,174,400
    ///     bytes against 134,283,264 for one buffer per texture.
    /// </summary>
    [Fact]
    public void ChargesPartiallyFilledPagesInWholeGranules()
    {
        var lengths = Enumerable.Repeat(FullChain64, 2_049).ToArray();

        var layout = SceneUploadPacking.PackTextureFootprints(lengths, TestContext.Current.CancellationToken);

        Assert.Equal([67_108_356, FullChain64], layout.PageLengths);
        Assert.Equal(new PackedRange(0, 67_076_096, FullChain64), layout.Ranges[2_047]);
        Assert.Equal(new PackedRange(1, 0, FullChain64), layout.Ranges[2_048]);
        Assert.Equal(67_174_400UL, SceneUploadPacking.SumPageCharges(layout.PageLengths, BufferAllocation));
        Assert.Equal(134_283_264UL, SceneUploadPacking.SumPageCharges(lengths, BufferAllocation));
    }

    /// <summary>No page charges nothing; null inputs are refused and an overflowing total throws.</summary>
    [Fact]
    public void SumsPageChargesWithCheckedArithmetic()
    {
        int[] two = [1, 1];

        Assert.Equal(0UL, SceneUploadPacking.SumPageCharges([], BufferAllocation));
        Assert.Throws<ArgumentNullException>(() => SceneUploadPacking.SumPageCharges(null!, BufferAllocation));
        Assert.Throws<ArgumentNullException>(() => SceneUploadPacking.SumPageCharges(two, null!));
        Assert.Throws<OverflowException>(() => SceneUploadPacking.SumPageCharges(two, static _ => ulong.MaxValue));
    }

    /// <summary>An empty footprint is refused, as every packed range must be positive.</summary>
    [Fact]
    public void RefusesAnEmptyFootprint()
    {
        int[] lengths = [White, 0];

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneUploadPacking.PackTextureFootprints(lengths, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Stands in for the adapter-reported size of a committed upload buffer, which D3D12 places on 64 KiB: the
    ///     length rounded up to whole granules.
    /// </summary>
    /// <param name="length">The buffer's logical length.</param>
    /// <returns>The length in whole 64 KiB granules.</returns>
    private static ulong BufferAllocation(int length)
    {
        return ((ulong)length + Granule - 1) / Granule * Granule;
    }
}
