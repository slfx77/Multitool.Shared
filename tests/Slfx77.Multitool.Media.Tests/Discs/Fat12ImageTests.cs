using System.Text;
using Slfx77.Multitool.Media.Discs;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Discs;

/// <summary>Exercises authored FAT12 bytes, independent cursors and fail-closed metadata admission.</summary>
public sealed class Fat12ImageTests
{
    private static readonly string[] ExpectedNestedPaths = ["FIRST.TXT", "SUBDIR/INNER/SHORT~1.BIN", "EMPTY.DAT"];
    private static readonly string[] ExpectedOemNames = ["áFILE.TXT", "σFILE.TXT"];

    /// <summary>Decodes adjacent packed odd/even values and exposes only the final file byte, not cluster slack.</summary>
    /// <param name="end">A valid low or high end-of-chain marker.</param>
    [Theory]
    [InlineData(0xFF8)]
    [InlineData(0xFFF)]
    public void FragmentedOddAndEvenClustersRetainExactPayload(int end)
    {
        var fixture = new Fat12TestImage();
        fixture.Root(0, "FRAG.BIN", 2, 1053);
        fixture.SetFat(2, 5);
        fixture.SetFat(5, 3);
        fixture.SetFat(3, end);
        fixture.Bytes.AsSpan(fixture.ClusterOffset(2), 512).Fill(0x12);
        fixture.Bytes.AsSpan(fixture.ClusterOffset(5), 512).Fill(0x35);
        fixture.Bytes.AsSpan(fixture.ClusterOffset(3), 512).Fill(0x73);
        // Literal packed pair 2/3 independently checks that the fixture retains the neighboring nibble.
        Assert.Equal(new byte[] { 0x05, (byte)((end & 15) << 4), (byte)(end >> 4) }, fixture.Bytes[515..518]);
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        var entry = Assert.Single(image.Entries);
        Assert.Equal("FRAG.BIN", entry.FullName);
        Assert.Equal(1053, entry.Length);
        using var stream = image.OpenEntry(entry, TestContext.Current.CancellationToken);
        var actual = ReadAll(stream);
        Assert.Equal(1053, actual.Length);
        Assert.All(actual[..512], value => Assert.Equal(0x12, value));
        Assert.All(actual[512..1024], value => Assert.Equal(0x35, value));
        Assert.All(actual[1024..], value => Assert.Equal(0x73, value));
        Assert.Equal(-1, stream.ReadByte());
        stream.Position = 510;
        var boundary = new byte[4];
        stream.ReadExactly(boundary);
        Assert.Equal(new byte[] { 0x12, 0x12, 0x35, 0x35 }, boundary);
    }

    /// <summary>An odd FAT entry straddling a sector boundary still joins the right physical clusters.</summary>
    [Fact]
    public void PackedEntryAcrossFatSectorBoundaryIsReadCompletely()
    {
        var fixture = new Fat12TestImage(350);
        fixture.Root(0, "BOUNDARY.BIN", 2, 1025);
        fixture.SetFat(2, 341);
        fixture.SetFat(341, 342);
        fixture.SetFat(342, 0xFFF);
        fixture.Bytes.AsSpan(fixture.ClusterOffset(2), 512).Fill(11);
        fixture.Bytes.AsSpan(fixture.ClusterOffset(341), 512).Fill(22);
        fixture.Payload(342, [33]);
        Assert.Equal(0x60, fixture.Bytes[1023]);
        Assert.Equal(0x15, fixture.Bytes[1024]);
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        using var stream = image.OpenEntry(Assert.Single(image.Entries), TestContext.Current.CancellationToken);
        var actual = ReadAll(stream);
        Assert.Equal(1025, actual.Length);
        Assert.Equal(11, actual[511]);
        Assert.Equal(22, actual[512]);
        Assert.Equal(22, actual[1023]);
        Assert.Equal(33, actual[1024]);
    }

    /// <summary>Catalog traversal skips deleted, label, LFN, dot and post-terminator rows while retaining aliases.</summary>
    [Fact]
    public void NestedDirectoriesRetainAuthoredFileOrderAndEmptyFiles()
    {
        var fixture = new Fat12TestImage();
        fixture.Root(0, "VOLUME", 0, 0, 0x08);
        fixture.Bytes[fixture.Root(1, "DELETED.BIN", 99, 999)] = 0xE5;
        fixture.Root(2, "IGNORED", 99, 999, 0x0F);
        fixture.Root(3, "FIRST.TXT", 2, 1);
        fixture.Root(4, "SUBDIR", 4, 0, 0x10);
        fixture.Root(5, "EMPTY.DAT", 0, 0);
        fixture.Root(7, "AFTEREND.BIN", 99, 999);
        fixture.SetFat(2, 0xFFF);
        fixture.SetFat(4, 0xFFF);
        fixture.SetFat(6, 0xFFF);
        fixture.SetFat(7, 0xFFF);
        fixture.Directory(4, 0, ".", 4, 0, 0x10);
        fixture.Directory(4, 1, "..", 0, 0, 0x10);
        fixture.Directory(4, 2, "INNER", 6, 0, 0x10);
        fixture.Directory(6, 0, ".", 6, 0, 0x10);
        fixture.Directory(6, 1, "..", 4, 0, 0x10);
        fixture.Directory(6, 2, "SHORT~1.BIN", 7, 2, 0x07);
        fixture.Payload(2, [1]);
        fixture.Payload(7, [2, 3]);
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        Assert.Equal(ExpectedNestedPaths,
            image.Entries.Select(entry => entry.FullName));
        using var nested = image.OpenEntry(image.Entries[1], TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 2, 3 }, ReadAll(nested));
        using var empty = image.OpenEntry(image.Entries[2], TestContext.Current.CancellationToken);
        Assert.Equal(0, empty.Length);
        Assert.Equal(0, empty.Read(new byte[1]));
    }

    /// <summary>Subdirectory records may continue into a noncontiguous second cluster.</summary>
    [Fact]
    public void FragmentedDirectoryChainContinuesAfterDeletedSlots()
    {
        var fixture = new Fat12TestImage();
        fixture.Root(0, "SUB", 4, 0, 0x10);
        fixture.SetFat(4, 9);
        fixture.SetFat(9, 0xFFF);
        fixture.SetFat(2, 0xFFF);
        for (var slot = 0; slot < 16; slot++)
        {
            fixture.Bytes[fixture.ClusterOffset(4) + slot * 32] = 0xE5;
        }

        fixture.Directory(9, 0, "LATE.BIN", 2, 1);
        fixture.Payload(2, [77]);
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        var entry = Assert.Single(image.Entries);
        Assert.Equal("SUB/LATE.BIN", entry.FullName);
        using var stream = image.OpenEntry(entry, TestContext.Current.CancellationToken);
        Assert.Equal(77, stream.ReadByte());
    }

    /// <summary>Accepts the documented recursion boundary and refuses the next genuine directory level.</summary>
    /// <param name="depth">The number of independently allocated subdirectories below the root.</param>
    [Theory]
    [InlineData(32)]
    [InlineData(33)]
    public void DirectoryDepthIsBounded(int depth)
    {
        var fixture = Fat12TestImage.NestedDirectories(depth);
        if (depth == 33)
        {
            AssertInvalid(fixture);
            return;
        }

        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        Assert.Equal(string.Join('/', Enumerable.Repeat("D", depth)) + "/LEAF.BIN",
            Assert.Single(image.Entries).FullName);
    }

    /// <summary>Local OEM decoding and the escaped first byte do not require global encoding registration.</summary>
    [Fact]
    public void ShortNamesUseRequestedEncodingAndEscapedFirstByte()
    {
        var fixture = new Fat12TestImage();
        var first = fixture.Root(0, "XFILE.TXT", 0, 0);
        var second = fixture.Root(1, "XFILE.TXT", 0, 0);
        fixture.Bytes[first] = 0xA0;
        fixture.Bytes[second] = 0x05;
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var oem = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        Assert.Equal(ExpectedOemNames, oem.Entries.Select(entry => entry.Name));
        using var latin = Fat12Image.Open(file.Path, Encoding.Latin1, TestContext.Current.CancellationToken);
        Assert.Equal("\u00A0FILE.TXT", latin.Entries[0].Name);
        Assert.Equal("åFILE.TXT", latin.Entries[1].Name);
    }

    /// <summary>Valid preallocation is traversed for safety but never exposed beyond the declared extent.</summary>
    [Fact]
    public void MultipleSectorClustersAndAllocatedTailStayBounded()
    {
        var fixture = new Fat12TestImage(sectorsPerCluster: 2);
        fixture.Root(0, "TAIL.BIN", 2, 3);
        fixture.SetFat(2, 5);
        fixture.SetFat(5, 0xFFF);
        fixture.Payload(2, [1, 2, 3, 4]);
        fixture.Payload(5, [9, 9, 9]);
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        using var stream = image.OpenEntry(Assert.Single(image.Entries), TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 1, 2, 3 }, ReadAll(stream));
    }

    /// <summary>Two borrowers have independent positions and closing either does not close the image.</summary>
    [Fact]
    public void EntryStreamsSeekIndependentlyAndRemainReadOnly()
    {
        var fixture = PayloadFixture();
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        var entry = Assert.Single(image.Entries);
        using var first = image.OpenEntry(entry, TestContext.Current.CancellationToken);
        using var second = image.OpenEntry(entry, TestContext.Current.CancellationToken);
        Assert.True(first.CanRead);
        Assert.True(first.CanSeek);
        Assert.False(first.CanWrite);
        Assert.Equal(10, first.ReadByte());
        Assert.Equal(3, second.Seek(-1, SeekOrigin.End));
        Assert.Equal(40, second.ReadByte());
        Assert.Equal(20, first.ReadByte());
        Assert.Equal(1, first.Seek(-1, SeekOrigin.Current));
        Assert.Equal(0, first.Seek(0, SeekOrigin.Begin));
        Assert.Throws<NotSupportedException>(() => first.WriteByte(99));
        Assert.Throws<NotSupportedException>(() => first.SetLength(1));
        second.Dispose();
        using var third = image.OpenEntry(entry, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 10, 20, 30, 40 }, ReadAll(third));
    }

    /// <summary>Copied record values and another image's real row never authorize reads from this owner.</summary>
    [Fact]
    public void EntryAuthorityIsReferenceScopedToItsImage()
    {
        using var file = new SourceReadTestFile(PayloadFixture().Bytes);
        using var first = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        using var second = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        var entry = Assert.Single(first.Entries);
        Assert.Equal(entry, Assert.Single(second.Entries));
        Assert.Throws<ArgumentException>(() =>
            first.OpenEntry(second.Entries[0], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => first.OpenEntry(entry with { }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            first.OpenEntry(entry with { Length = long.MaxValue }, TestContext.Current.CancellationToken));
    }

    /// <summary>Owner retirement refuses every remaining borrower, including empty and already exhausted files.</summary>
    /// <param name="empty">Whether the retained borrower has no physical clusters.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisposedOwnerInvalidatesReadsEvenAtEnd(bool empty)
    {
        var fixture = empty ? new Fat12TestImage() : PayloadFixture();
        if (empty)
        {
            fixture.Root(0, "EMPTY", 0, 0);
        }

        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        var entry = Assert.Single(image.Entries);
        using var stream = image.OpenEntry(entry, TestContext.Current.CancellationToken);
        stream.Position = stream.Length;
        image.Dispose();
        Assert.Throws<ObjectDisposedException>(() => stream.Read(new byte[1]));
        Assert.Throws<ObjectDisposedException>(() => stream.Read(Array.Empty<byte>()));
        Assert.Throws<ObjectDisposedException>(() => image.OpenEntry(entry, TestContext.Current.CancellationToken));
    }

    /// <summary>Catalog cancellation is separate from retained entry and per-call asynchronous cancellation.</summary>
    /// <returns>Completion after canceled reads leave the cursor and uncanceled sibling unchanged.</returns>
    [Fact]
    public async Task CancellationDoesNotChangeOtherStreamsOrConsumeBytes()
    {
        using var file = new SourceReadTestFile(PayloadFixture().Bytes);
        using var catalogCancellation = new CancellationTokenSource();
        using var entryCancellation = new CancellationTokenSource();
        using var callCancellation = new CancellationTokenSource();
        using var image = Fat12Image.Open(file.Path, catalogCancellation.Token);
        await catalogCancellation.CancelAsync();
        var entry = Assert.Single(image.Entries);
        using var first = image.OpenEntry(entry, entryCancellation.Token);
        using var second = image.OpenEntry(entry, TestContext.Current.CancellationToken);
        var buffer = new byte[4];
        await callCancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            first.ReadAsync(buffer.AsMemory(), callCancellation.Token).AsTask());
        Assert.Equal(0, first.Position);
        Assert.Equal(10, first.ReadByte());
        await entryCancellation.CancelAsync();
        var canceled = Assert.ThrowsAny<OperationCanceledException>(() => first.Read(buffer));
        Assert.Equal(entryCancellation.Token, canceled.CancellationToken);
        Assert.ThrowsAny<OperationCanceledException>(() => first.Seek(0, SeekOrigin.Begin));
        Assert.Equal(new byte[] { 10, 20, 30, 40 }, ReadAll(second));
    }

    /// <summary>Pre-cancellation is observed before an input handle or entry stream can be published.</summary>
    [Fact]
    public void PreCanceledOpenDoesNotRequireAnExistingFile()
    {
        var token = new CancellationToken(true);
        Assert.ThrowsAny<OperationCanceledException>(() => Fat12Image.Open("does-not-exist-fat12.img", token));
        using var file = new SourceReadTestFile(PayloadFixture().Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        Assert.ThrowsAny<OperationCanceledException>(() => image.OpenEntry(Assert.Single(image.Entries), token));
    }

    /// <summary>Invalid BPB geometry and boot markers never publish a partial catalog.</summary>
    /// <param name="offset">The malformed BPB field.</param>
    /// <param name="value">The replacement byte or word value.</param>
    /// <param name="word">Whether the field is sixteen bits wide.</param>
    [Theory]
    [InlineData(11, 0, true)]
    [InlineData(11, 513, true)]
    [InlineData(13, 0, false)]
    [InlineData(13, 3, false)]
    [InlineData(14, 0, true)]
    [InlineData(16, 0, false)]
    [InlineData(17, 0, true)]
    [InlineData(19, 4, true)]
    [InlineData(22, 0, true)]
    [InlineData(510, 0, true)]
    public void InvalidHeaderIsRejected(int offset, int value, bool word)
    {
        var fixture = new Fat12TestImage();
        if (word)
        {
            fixture.Write16(offset, value);
        }
        else
        {
            fixture.Bytes[offset] = checked((byte)value);
        }

        AssertInvalid(fixture);
    }

    /// <summary>A complete physical image still needs enough FAT bits for every declared data cluster.</summary>
    [Fact]
    public void UndersizedFatIsRejected()
    {
        AssertInvalid(new Fat12TestImage(400, fatSectors: 1));
    }

    /// <summary>The supported 32 KiB cluster boundary is distinct from otherwise valid 64 KiB geometry.</summary>
    /// <param name="sectorsPerCluster">The independently allocated physical cluster size in sectors.</param>
    [Theory]
    [InlineData(64)]
    [InlineData(128)]
    public void ClusterByteLimitIsEnforced(int sectorsPerCluster)
    {
        var fixture = new Fat12TestImage(1, checked((byte)sectorsPerCluster));
        fixture.Root(0, "LIMIT.BIN", 2, 1);
        fixture.SetFat(2, 0xFFF);
        fixture.Payload(2, [42]);
        if (sectorsPerCluster == 128)
        {
            AssertInvalid(fixture);
            return;
        }

        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        using var stream = image.OpenEntry(Assert.Single(image.Entries), TestContext.Current.CancellationToken);
        Assert.Equal(42, stream.ReadByte());
        Assert.Equal(-1, stream.ReadByte());
    }

    /// <summary>The maximum FAT12 cluster count determines valid indices; a hard-coded 0xFF0 ceiling would lose data.</summary>
    /// <param name="cluster">A high successor still within the maximum valid data-cluster index.</param>
    [Theory]
    [InlineData(0xFF0)]
    [InlineData(0xFF5)]
    public void HighClusterWithinFat12DataRegionRemainsReadable(int cluster)
    {
        var fixture = new Fat12TestImage(4084);
        fixture.Root(0, "BOUNDARY.BIN", 2, 513);
        fixture.SetFat(2, cluster);
        fixture.SetFat(cluster, 0xFFF);
        fixture.Payload(cluster, [91]);
        using var file = new SourceReadTestFile(fixture.Bytes);
        using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        using var stream = image.OpenEntry(Assert.Single(image.Entries), TestContext.Current.CancellationToken);
        stream.Position = 512;
        Assert.Equal(91, stream.ReadByte());
        Assert.Equal(-1, stream.ReadByte());
    }

    /// <summary>The next cluster count is FAT16 regardless of an otherwise plausible FAT12 header.</summary>
    [Fact]
    public void Fat16ClusterCountIsNotAdmittedAsFat12()
    {
        AssertInvalid(new Fat12TestImage(4085));
    }

    /// <summary>Physical truncation is rejected before metadata or a declared file extent can escape.</summary>
    /// <param name="length">The retained prefix, including a nearly complete data region.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(511)]
    [InlineData(700)]
    [InlineData(14847)]
    public void TruncatedImagesAreRejected(int length)
    {
        using var file = new SourceReadTestFile(PayloadFixture().Bytes[..length]);
        var error = Record.Exception(() =>
        {
            using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        });
        Assert.True(error is InvalidDataException or EndOfStreamException);
    }

    /// <summary>Free, reserved, bad, out-of-volume and prematurely terminal links cannot supply a live file.</summary>
    /// <param name="next">The invalid allocation successor.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(26)]
    [InlineData(0xFF0)]
    [InlineData(0xFF6)]
    [InlineData(0xFF7)]
    [InlineData(0xFFF)]
    public void InvalidLiveChainIsRejected(int next)
    {
        var fixture = new Fat12TestImage();
        fixture.Root(0, "BROKEN.BIN", 2, 513);
        fixture.SetFat(2, next);
        AssertInvalid(fixture);
    }

    /// <summary>Live loops, directory aliases and shared file allocation never expand indefinitely or overlap silently.</summary>
    /// <param name="kind">The independently authored cyclic or crosslinked layout.</param>
    [Theory]
    [InlineData("file-cycle")]
    [InlineData("directory-cycle")]
    [InlineData("file-crosslink")]
    [InlineData("directory-crosslink")]
    public void CyclesAndCrosslinksAreRejected(string kind)
    {
        var fixture = PayloadFixture();
        if (kind == "file-cycle")
        {
            fixture.SetFat(2, 3);
            fixture.SetFat(3, 2);
        }
        else if (kind == "directory-cycle")
        {
            fixture.Root(0, "SUB", 4, 0, 0x10);
            fixture.SetFat(4, 0xFFF);
            fixture.Directory(4, 0, "AGAIN", 4, 0, 0x10);
        }
        else if (kind == "file-crosslink")
        {
            fixture.Root(1, "OTHER.BIN", 2, 4);
        }
        else
        {
            fixture.Root(1, "SUB", 2, 0, 0x10);
        }

        AssertInvalid(fixture);
    }

    /// <summary>File size and starting cluster must describe a valid empty or allocated file.</summary>
    /// <param name="cluster">The authored first cluster.</param>
    /// <param name="length">The authored file length.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(26, 1)]
    [InlineData(2, 0)]
    public void ContradictoryFileExtentIsRejected(int cluster, int length)
    {
        var fixture = new Fat12TestImage();
        fixture.Root(0, "EXTENT.BIN", cluster, length);
        fixture.SetFat(2, 0xFFF);
        AssertInvalid(fixture);
    }

    /// <summary>Declared FAT mirrors must agree on live entries, while unrelated unused padding is ignored.</summary>
    /// <param name="addressable">Whether the changed bits describe a real data cluster.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MirrorComparisonDistinguishesEntriesFromPadding(bool addressable)
    {
        var fixture = PayloadFixture();
        if (addressable)
        {
            fixture.SetFat(2, 0xFF8, 1);
            AssertInvalid(fixture);
        }
        else
        {
            fixture.Bytes[(1 + 2 * fixture.FatSectors) * 512 - 1] = 0xA5;
            using var file = new SourceReadTestFile(fixture.Bytes);
            using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
            Assert.Single(image.Entries);
        }
    }

    /// <summary>Authors one tiny valid file for ownership and refusal controls.</summary>
    private static Fat12TestImage PayloadFixture()
    {
        var fixture = new Fat12TestImage();
        fixture.Root(0, "ONE.BIN", 2, 4);
        fixture.SetFat(2, 0xFFF);
        fixture.Payload(2, [10, 20, 30, 40]);
        return fixture;
    }

    /// <summary>Consumes only the small declared entry, avoiding a decoder or output-file oracle.</summary>
    private static byte[] ReadAll(Stream stream)
    {
        using var output = new MemoryStream();
        stream.CopyTo(output);
        return output.ToArray();
    }

    /// <summary>Requires semantic admission refusal and disposes any unexpectedly returned image on assertion failure.</summary>
    private static void AssertInvalid(Fat12TestImage fixture)
    {
        using var file = new SourceReadTestFile(fixture.Bytes);
        Assert.Throws<InvalidDataException>(() =>
        {
            using var image = Fat12Image.Open(file.Path, TestContext.Current.CancellationToken);
        });
    }
}
