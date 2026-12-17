using System.Text;
using Slfx77.Multitool.Core.Documents;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents;

/// <summary>Checks source-byte advancement, safe display and exact bounded search conversion.</summary>
public sealed class AssetContentFormattingTests
{
    /// <summary>
    ///     Bounded lookbehind recovers an earlier valid UTF-8 start without moving a boundary or interpreting malformed
    ///     sequences.
    /// </summary>
    [Fact]
    public void Utf8AlignmentPreservesContainingRuneAndExactBoundaries()
    {
        var bytes = Encoding.UTF8.GetBytes("A😀B");
        foreach (var offset in new long[] { 2, 3, 4 })
        {
            Assert.Equal(1, AssetContentFormatting.AlignTextOffset(bytes, 0, offset, AssetContentEncoding.Utf8));
        }

        foreach (var offset in new long[] { 0, 1, 5, 6 })
        {
            Assert.Equal(offset, AssetContentFormatting.AlignTextOffset(bytes, 0, offset, AssetContentEncoding.Utf8));
        }

        Assert.Equal(101, AssetContentFormatting.AlignTextOffset(bytes, 100, 104, AssetContentEncoding.Utf8));
        Assert.Equal(2,
            AssetContentFormatting.AlignTextOffset(new byte[] { 0xE0, 0x80, 0x80 }, 0, 2, AssetContentEncoding.Utf8));
        Assert.Equal(2,
            AssetContentFormatting.AlignTextOffset(new byte[] { 0xF0, 0x9F, 0x98 }, 0, 2, AssetContentEncoding.Utf8));
    }

    /// <summary>UTF-16 lookbehind aligns both code units and pairs, preserving complete characters after a backward page jump.</summary>
    [Theory]
    [InlineData(AssetContentEncoding.Utf16LittleEndian)]
    [InlineData(AssetContentEncoding.Utf16BigEndian)]
    public void Utf16AlignmentPreservesPairsAndFollowingCharacters(AssetContentEncoding encoding)
    {
        var bytes = AssetContentFormatting.EncodeSearchPattern("A😀Z", encoding);
        foreach (var offset in new long[] { 2, 3, 4, 5 })
        {
            Assert.Equal(2, AssetContentFormatting.AlignTextOffset(bytes, 0, offset, encoding));
        }

        Assert.Equal(0, AssetContentFormatting.AlignTextOffset(bytes, 0, 1, encoding));
        Assert.Equal(6, AssetContentFormatting.AlignTextOffset(bytes, 0, 7, encoding));
        Assert.Equal(8, AssetContentFormatting.AlignTextOffset(bytes, 0, 8, encoding));
        var start = AssetContentFormatting.AlignTextOffset(bytes, 0, 5, encoding);
        var page = AssetContentFormatting.FormatText(bytes.AsSpan((int)start), start, encoding);
        Assert.Equal("😀Z", page.Text);
        Assert.False(page.HadInvalidBytes);
    }

    /// <summary>Alignment requires only a bounded local window and cannot rewrite Latin-1 byte positions.</summary>
    [Fact]
    public void AlignmentRemainsBoundedAndWithinItsInput()
    {
        Assert.Equal(3, AssetContentFormatting.AlignTextOffset(new byte[8], 0, 3, AssetContentEncoding.Latin1));
        Assert.Equal(3,
            AssetContentFormatting.AlignTextOffset(new byte[2], 3, 3, AssetContentEncoding.Utf16LittleEndian));
        Assert.Equal(0, AssetContentFormatting.AlignTextOffset([], 0, 0, AssetContentEncoding.Utf8));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetContentFormatting.AlignTextOffset(new byte[9], 0, 4, AssetContentEncoding.Utf8));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetContentFormatting.AlignTextOffset(new byte[4], 8, 7, AssetContentEncoding.Utf8));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetContentFormatting.AlignTextOffset(new byte[4], 8, 13, AssetContentEncoding.Utf8));
    }

    /// <summary>Hex rows retain large source offsets and expose controls as dots rather than display commands.</summary>
    [Fact]
    public void HexKeepsExactOffsetsAndFixedColumns()
    {
        var bytes = new byte[] { 0x41, 0, 0x7E, 0x7F, 0xFF };
        var text = AssetContentFormatting.FormatHex(bytes, 0x1_0000_0000);
        Assert.Equal(86, text.Length);
        Assert.StartsWith("0000000100000000  41 00 7E 7F FF ", text);
        Assert.EndsWith(" |A.~..           |\n", text);
        Assert.Equal("", AssetContentFormatting.FormatHex([], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetContentFormatting.FormatHex(bytes, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetContentFormatting.FormatHex(bytes, long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetContentFormatting.FormatHex(new byte[65_536], 0));
    }

    /// <summary>UTF-8 page boundaries inside a four-byte scalar consume that complete scalar exactly once.</summary>
    [Fact]
    public void Utf8CompletesCharacterAcrossNormalPageBoundary()
    {
        var original = new string('a', 4095) + "😀next";
        var bytes = Encoding.UTF8.GetBytes(original);
        var first = AssetContentFormatting.FormatText(bytes, 0, AssetContentEncoding.Utf8);
        var second = AssetContentFormatting.FormatText(bytes.AsSpan(first.ConsumedByteCount),
            first.ConsumedByteCount, AssetContentEncoding.Utf8);
        Assert.Equal(4099, first.ConsumedByteCount);
        Assert.Equal(original, first.Text + second.Text);
        Assert.Equal(bytes.Length, first.ConsumedByteCount + second.ConsumedByteCount);
        Assert.False(first.HadInvalidBytes);
        Assert.False(second.HadInvalidBytes);
    }

    /// <summary>Both UTF-16 byte orders preserve a surrogate pair split by the nominal byte boundary.</summary>
    [Theory]
    [InlineData(AssetContentEncoding.Utf16LittleEndian)]
    [InlineData(AssetContentEncoding.Utf16BigEndian)]
    public void Utf16CompletesSurrogatePairAcrossBoundary(AssetContentEncoding encoding)
    {
        var bytes = AssetContentFormatting.EncodeSearchPattern("A😀Z", encoding);
        var first = AssetContentFormatting.FormatText(bytes, 0, encoding, 4);
        var second = AssetContentFormatting.FormatText(bytes.AsSpan(first.ConsumedByteCount), first.ConsumedByteCount,
            encoding, 4);
        Assert.Equal("A😀", first.Text);
        Assert.Equal(6, first.ConsumedByteCount);
        Assert.Equal("Z", second.Text);
        Assert.Equal(2, second.ConsumedByteCount);
        Assert.False(first.HadInvalidBytes);
        Assert.False(second.HadInvalidBytes);
    }

    /// <summary>
    ///     Explicit offsets inside an encoded character retain evidence of the partial bytes instead of silently skipping
    ///     them.
    /// </summary>
    [Fact]
    public void ArbitraryOffsetsMarkIncompleteCharactersAndRealignUtf16()
    {
        var utf8 = Encoding.UTF8.GetBytes("😀Z");
        var insideUtf8 = AssetContentFormatting.FormatText(utf8.AsSpan(2), 2, AssetContentEncoding.Utf8);
        Assert.True(insideUtf8.HadInvalidBytes);
        Assert.Equal(3, insideUtf8.ConsumedByteCount);
        Assert.EndsWith("Z", insideUtf8.Text);
        var utf16 = Encoding.Unicode.GetBytes("A😀Z");
        var odd = AssetContentFormatting.FormatText(utf16.AsSpan(1), 1, AssetContentEncoding.Utf16LittleEndian);
        Assert.Equal("�😀Z", odd.Text);
        Assert.Equal(7, odd.ConsumedByteCount);
        Assert.True(odd.HadInvalidBytes);
        var lowSurrogate =
            AssetContentFormatting.FormatText(utf16.AsSpan(4), 4, AssetContentEncoding.Utf16LittleEndian);
        Assert.Equal("�Z", lowSurrogate.Text);
        Assert.True(lowSurrogate.HadInvalidBytes);
    }

    /// <summary>
    ///     Malformed and truncated input is explicit, while valid layout controls stay readable and bidi controls are
    ///     neutralized.
    /// </summary>
    [Fact]
    public void ReplacementsDistinguishInvalidBytesFromValidControls()
    {
        var malformed =
            AssetContentFormatting.FormatText(new byte[] { 0xFF, 0x41, 0xE2, 0x82 }, 0, AssetContentEncoding.Utf8);
        Assert.Equal("�A�", malformed.Text);
        Assert.Equal(4, malformed.ConsumedByteCount);
        Assert.True(malformed.HadInvalidBytes);
        var oddTail = AssetContentFormatting.FormatText(new byte[] { 0x41 }, 0, AssetContentEncoding.Utf16LittleEndian);
        Assert.Equal("�", oddTail.Text);
        Assert.True(oddTail.HadInvalidBytes);
        var controls = AssetContentFormatting.FormatText(Encoding.UTF8.GetBytes("\0\r\n\t\u202Etext"), 0,
            AssetContentEncoding.Utf8);
        Assert.Equal("�\r\n\t�text", controls.Text);
        Assert.False(controls.HadInvalidBytes);
        var latin = AssetContentFormatting.FormatText(new byte[] { 0xE9, 0x85 }, 0, AssetContentEncoding.Latin1);
        Assert.Equal("é�", latin.Text);
        Assert.False(latin.HadInvalidBytes);
    }

    /// <summary>A matching BOM is consumed only at the source beginning; a later one remains represented in the display.</summary>
    [Theory]
    [InlineData(AssetContentEncoding.Utf8)]
    [InlineData(AssetContentEncoding.Utf16LittleEndian)]
    [InlineData(AssetContentEncoding.Utf16BigEndian)]
    public void BomRemovalIsRestrictedToOriginalStart(AssetContentEncoding encoding)
    {
        var bytes = AssetContentFormatting.EncodeSearchPattern("\uFEFFA", encoding);
        var first = AssetContentFormatting.FormatText(bytes, 0, encoding);
        var later = AssetContentFormatting.FormatText(bytes, 8, encoding);
        Assert.Equal("A", first.Text);
        Assert.Equal("�A", later.Text);
        Assert.Equal(bytes.Length, first.ConsumedByteCount);
        Assert.Equal(bytes.Length, later.ConsumedByteCount);
        Assert.False(first.HadInvalidBytes);
        Assert.False(later.HadInvalidBytes);
    }

    /// <summary>Large supplied spans never bypass the explicitly bounded display page.</summary>
    [Fact]
    public void TextFormattingBoundsOutputAndRejectsUnboundedRequests()
    {
        var bytes = Enumerable.Repeat((byte)'x', 100_000).ToArray();
        var page = AssetContentFormatting.FormatText(bytes, 0, AssetContentEncoding.Utf8, 65_532);
        Assert.Equal(65_532, page.ConsumedByteCount);
        Assert.Equal(65_532, page.Text.Length);
        Assert.Equal(new AssetContentTextPage("", 0, false),
            AssetContentFormatting.FormatText(bytes, 0, AssetContentEncoding.Utf8, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetContentFormatting.FormatText(bytes, 0, AssetContentEncoding.Utf8, 65_533));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetContentFormatting.FormatText(bytes, 0, (AssetContentEncoding)99));
    }

    /// <summary>
    ///     Literal search encoding stays exact, emits no BOM, and never changes unmappable text into an ASCII question
    ///     mark.
    /// </summary>
    [Fact]
    public void SearchEncodingIsStrictAndBounded()
    {
        Assert.Equal(new byte[] { 0xC3, 0xA9 },
            AssetContentFormatting.EncodeSearchPattern("é", AssetContentEncoding.Utf8));
        Assert.Equal(new byte[] { 0xE9, 0 },
            AssetContentFormatting.EncodeSearchPattern("é", AssetContentEncoding.Utf16LittleEndian));
        Assert.Equal(new byte[] { 0, 0xE9 },
            AssetContentFormatting.EncodeSearchPattern("é", AssetContentEncoding.Utf16BigEndian));
        Assert.Equal(new byte[] { 0xE9 }, AssetContentFormatting.EncodeSearchPattern("é", AssetContentEncoding.Latin1));
        Assert.Throws<EncoderFallbackException>(() =>
            AssetContentFormatting.EncodeSearchPattern("😀", AssetContentEncoding.Latin1));
        Assert.Throws<EncoderFallbackException>(() =>
            AssetContentFormatting.EncodeSearchPattern("\uD800", AssetContentEncoding.Utf8));
        Assert.Throws<ArgumentException>(() =>
            AssetContentFormatting.EncodeSearchPattern("", AssetContentEncoding.Utf8));
        Assert.Throws<ArgumentException>(() =>
            AssetContentFormatting.EncodeSearchPattern(new string('a', 4097), AssetContentEncoding.Utf8));
        Assert.Equal(4096,
            AssetContentFormatting.EncodeSearchPattern(new string('é', 2048), AssetContentEncoding.Utf8).Length);
    }

    /// <summary>Hexadecimal search accepts exact byte groups but rejects partial bytes, decorations and oversized patterns.</summary>
    [Fact]
    public void HexSearchRejectsAmbiguousOrMalformedPatterns()
    {
        Assert.Equal(new byte[] { 0xAB, 0xCD, 0x01, 0x02 }, AssetContentFormatting.ParseHexPattern(" abCD\t01 02\r\n"));
        foreach (var text in new[] { "", " ", "A", "A B", "0xFF", "FF-AA", "GG" })
        {
            Assert.Throws<FormatException>(() => AssetContentFormatting.ParseHexPattern(text));
        }

        Assert.Equal(4096, AssetContentFormatting.ParseHexPattern(new string('A', 8192)).Length);
        Assert.Throws<ArgumentException>(() => AssetContentFormatting.ParseHexPattern(new string('A', 8194)));
    }
}
