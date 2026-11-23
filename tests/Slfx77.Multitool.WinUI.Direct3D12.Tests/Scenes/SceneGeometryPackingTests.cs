using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using PackedRange = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneUploadPacking.PackedRange;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Pins how the scene geometry graph packs placement and index ranges into shared upload pages.</summary>
/// <remarks>
///     Every expectation is computed by hand from the documented rule (ranges in order, each on the alignment, a page
///     closing when the next range would end past it, an oversized range on a page of its own), never by calling the
///     packer twice. The native graph's charge and views over these layouts are proved on a device by the gallery's
///     buffer probe; this suite covers the arithmetic headless.
/// </remarks>
public sealed class SceneGeometryPackingTests
{
    /// <summary>Ranges share one page in order, each starting on the next 256-byte boundary after the previous end.</summary>
    [Fact]
    public void PacksRangesInOrderOnAlignedOffsets()
    {
        int[] lengths = [100, 300, 1, 256];

        var layout = SceneUploadPacking.Pack(lengths, 4096, 256, TestContext.Current.CancellationToken);

        Assert.Equal([
            new PackedRange(0, 0, 100), new PackedRange(0, 256, 300), new PackedRange(0, 768, 1),
            new PackedRange(0, 1024, 256)
        ], layout.Ranges);
        Assert.Equal([1280], layout.PageLengths);
    }

    /// <summary>
    ///     A range that would end past the page opens a new one, a later range may still fill the new page, and a range
    ///     ending exactly at the page size stays on it (the boundary a strict comparison would get wrong).
    /// </summary>
    [Fact]
    public void OpensAPageOnlyWhenTheNextRangeWouldEndPastIt()
    {
        int[] overflowing = [600, 300, 200];
        int[] exact = [512, 512];

        var opened = SceneUploadPacking.Pack(overflowing, 1024, 256, TestContext.Current.CancellationToken);
        var filled = SceneUploadPacking.Pack(exact, 1024, 256, TestContext.Current.CancellationToken);

        Assert.Equal([new PackedRange(0, 0, 600), new PackedRange(1, 0, 300), new PackedRange(1, 512, 200)],
            opened.Ranges);
        Assert.Equal([600, 712], opened.PageLengths);
        Assert.Equal([new PackedRange(0, 0, 512), new PackedRange(0, 512, 512)], filled.Ranges);
        Assert.Equal([1024], filled.PageLengths);
    }

    /// <summary>A range longer than a page gets a page of exactly its length, and packing resumes on a fresh page.</summary>
    [Fact]
    public void GivesAnOversizedRangeAPageOfItsOwn()
    {
        int[] lengths = [100, 5000, 100];

        var layout = SceneUploadPacking.Pack(lengths, 1024, 256, TestContext.Current.CancellationToken);

        Assert.Equal([new PackedRange(0, 0, 100), new PackedRange(1, 0, 5000), new PackedRange(2, 0, 100)],
            layout.Ranges);
        Assert.Equal([100, 5000, 100], layout.PageLengths);
    }

    /// <summary>A page ending within one alignment of Int32.MaxValue closes instead of overflowing the next offset.</summary>
    [Fact]
    public void ClosesAPageNearInt32MaxInsteadOfOverflowing()
    {
        int[] lengths = [int.MaxValue - 10, 100];

        var layout = SceneUploadPacking.Pack(lengths, 1024, 256, TestContext.Current.CancellationToken);

        Assert.Equal([new PackedRange(0, 0, int.MaxValue - 10), new PackedRange(1, 0, 100)], layout.Ranges);
        Assert.Equal([int.MaxValue - 10, 100], layout.PageLengths);
    }

    /// <summary>
    ///     Forty thousand 24-vertex placements (3,648 bytes, 3,840 aligned) fill 64 MiB pages 17,476 at a time: the
    ///     charge is three pages, not forty thousand allocation granules.
    /// </summary>
    [Fact]
    public void PacksManySmallPlacementsIntoFewPages()
    {
        var lengths = Enumerable.Repeat(24 * 152, 40_000).ToArray();

        var layout = SceneUploadPacking.Pack(lengths, SceneUploadPacking.PageBytes, SceneUploadPacking.RangeAlignment,
            TestContext.Current.CancellationToken);

        Assert.Equal([17_475 * 3840 + 3648, 17_475 * 3840 + 3648, 5_047 * 3840 + 3648], layout.PageLengths);
        Assert.Equal(new PackedRange(0, 17_475 * 3840, 3648), layout.Ranges[17_475]);
        Assert.Equal(new PackedRange(1, 0, 3648), layout.Ranges[17_476]);
        Assert.Equal(new PackedRange(2, 5_047 * 3840, 3648), layout.Ranges[^1]);
    }

    /// <summary>No range packs no page.</summary>
    [Fact]
    public void EmptyInputPacksNoPage()
    {
        var layout = SceneUploadPacking.Pack([], 1024, 256, TestContext.Current.CancellationToken);

        Assert.Empty(layout.Ranges);
        Assert.Empty(layout.PageLengths);
    }

    /// <summary>Empty ranges, a non-positive page size and an alignment that is not a power of two are refused.</summary>
    [Fact]
    public void RefusesInadmissibleInputs()
    {
        int[] empty = [16, 0];
        int[] one = [16];
        var token = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentOutOfRangeException>(() => SceneUploadPacking.Pack(empty, 1024, 256, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneUploadPacking.Pack(one, 0, 256, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneUploadPacking.Pack(one, 1024, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneUploadPacking.Pack(one, 1024, 96, token));
        Assert.Throws<ArgumentNullException>(() => SceneUploadPacking.Pack(null!, 1024, 256, token));
    }

    /// <summary>A canceled pack stops before returning a layout.</summary>
    [Fact]
    public void HonorsCancellation()
    {
        int[] lengths = [16];

        Assert.Throws<OperationCanceledException>(() =>
            SceneUploadPacking.Pack(lengths, 1024, 256, new CancellationToken(true)));
    }
}
