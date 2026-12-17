// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The Go to offset box: decimal and 0x offsets, offsets above 4 GiB, the length itself accepted, one past it and
///     negative or malformed text refused, and the refusal's message from the shared catalog.
/// </summary>
public sealed class HexOffsetInputTests
{
    private const long EightGibibytes = 0x2_0000_0000;

    /// <summary>Decimal digits and a 0x prefix in either case read as offsets; surrounding white space is ignored.</summary>
    /// <param name="text">The typed text.</param>
    /// <param name="expected">The offset it reads as.</param>
    [Theory]
    [InlineData("0", 0L)]
    [InlineData("1234", 1234L)]
    [InlineData("0x1F", 31L)]
    [InlineData("0X1f", 31L)]
    [InlineData("  42\t", 42L)]
    [InlineData("0x00000010", 16L)]
    [InlineData("4096", 4096L)]
    public void DecimalAndHexOffsetsAreRead(string text, long expected)
    {
        Assert.True(HexOffsetInput.TryParse(text, 4096, out var offset));
        Assert.Equal(expected, offset);
    }

    /// <summary>Offsets above 4 GiB read as longs, in decimal and in hex, up to and including the length.</summary>
    [Fact]
    public void OffsetsAboveFourGibibytesAreRead()
    {
        Assert.True(HexOffsetInput.TryParse("0x100000000", EightGibibytes, out var hex));
        Assert.Equal(4_294_967_296, hex);
        Assert.True(HexOffsetInput.TryParse("8589934592", EightGibibytes, out var end));
        Assert.Equal(EightGibibytes, end);
        Assert.True(HexOffsetInput.TryParse("0x200000000", EightGibibytes, out var hexEnd));
        Assert.Equal(EightGibibytes, hexEnd);
    }

    /// <summary>One past the length, negative values and malformed text are refused, and the offset is left at zero.</summary>
    /// <param name="text">The typed text.</param>
    [Theory]
    [InlineData("4097")]
    [InlineData("0x1001")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0x")]
    [InlineData("0x-1")]
    [InlineData("0x 10")]
    [InlineData("1,000")]
    [InlineData("1_000")]
    [InlineData("1e3")]
    [InlineData("12abc")]
    [InlineData("0xG1")]
    [InlineData("x10")]
    [InlineData("0xFFFFFFFFFFFFFFFF")]
    [InlineData("99999999999999999999")]
    public void OutOfRangeAndMalformedTextIsRefused(string text)
    {
        Assert.False(HexOffsetInput.TryParse(text, 4096, out var offset));
        Assert.Equal(0, offset);
    }

    /// <summary>No text is refused, and a negative length is a caller error.</summary>
    [Fact]
    public void NullTextAndNegativeLengths()
    {
        Assert.False(HexOffsetInput.TryParse(null, 4096, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexOffsetInput.TryParse("1", -1, out _));
    }

    /// <summary>The box shows an offset in invariant decimal, and that text reads back as the same offset.</summary>
    [Fact]
    public void FormatWritesDecimalThatReadsBack()
    {
        var text = HexOffsetInput.Format(4_294_967_296);

        Assert.Equal("4294967296", text);
        Assert.True(HexOffsetInput.TryParse(text, EightGibibytes, out var offset));
        Assert.Equal(4_294_967_296, offset);
        Assert.Throws<ArgumentOutOfRangeException>(() => HexOffsetInput.Format(-1));
    }

    /// <summary>The refusal's message is the shared AssetContent.InvalidOffset text with the length.</summary>
    [Fact]
    public void TheInvalidOffsetMessageNamesTheLength()
    {
        var catalog = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal("AssetContent.InvalidOffset", HexOffsetInput.InvalidOffsetKey);
        Assert.Equal("Enter a byte offset from 0 through 8589934592.",
            HexOffsetInput.InvalidOffsetMessage(catalog, EightGibibytes));
        Assert.Throws<ArgumentNullException>(() => HexOffsetInput.InvalidOffsetMessage(null!, 1));
    }

    /// <summary>
    ///     With an offset base (a slice shown with its dump offsets), the box takes the offset column's values, from the
    ///     base through the base plus the length, returns source offsets, shows the column's value and names the range
    ///     when it refuses.
    /// </summary>
    [Fact]
    public void AnOffsetBaseIsTakenAndShownAsTheColumnShowsIt()
    {
        var catalog = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

        Assert.True(HexOffsetInput.TryParse("0x1000", 4096, 0x1000, out var first));
        Assert.Equal(0, first);
        Assert.True(HexOffsetInput.TryParse("8192", 4096, 0x1000, out var end));
        Assert.Equal(4096, end);
        Assert.False(HexOffsetInput.TryParse("0xFFF", 4096, 0x1000, out _));
        Assert.False(HexOffsetInput.TryParse("8193", 4096, 0x1000, out _));
        Assert.Equal("4112", HexOffsetInput.Format(16, 0x1000));
        Assert.Equal("Enter a byte offset from 4096 through 8192.",
            HexOffsetInput.InvalidOffsetMessage(catalog, 4096, 0x1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexOffsetInput.TryParse("1", 1, long.MaxValue, out _));
    }
}
