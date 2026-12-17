// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class HexDocumentOffsetTests
{
    [Theory]
    [InlineData("3410", true, 13328)]
    [InlineData("3410", false, 3410)]
    [InlineData(" 0x3410 ", true, 13328)]
    [InlineData(" 0X3410 ", false, 13328)]
    [InlineData(" 00000aeF ", true, 2799)]
    [InlineData("100000000", true, 4294967296L)]
    public void FormatChoiceControlsUnprefixedDigits(string input, bool hex, long expected)
    {
        var value = HexDocumentOffset.Normalize(input, hex);
        Assert.True(HexOffsetInput.TryParse(value, long.MaxValue, 0, out var offset));
        Assert.Equal(expected, offset);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("-1")]
    [InlineData("0x")]
    [InlineData("ffff ffff")]
    [InlineData("8000000000000000")]
    [InlineData("0x1001")]
    [InlineData("FFF")]
    public void InvalidOrOutOfRangeOffsetsStayInvalid(string input)
    {
        var value = HexDocumentOffset.Normalize(input, true);
        Assert.False(HexOffsetInput.TryParse(value, 0, 4096, out _));
    }

    [Theory]
    [InlineData(0, 0, "00000000", "0")]
    [InlineData(16, 13312, "00003410", "13328")]
    [InlineData(32, 4294967296L, "100000020", "4294967328")]
    [InlineData(0, long.MaxValue, "7FFFFFFFFFFFFFFF", "9223372036854775807")]
    public void SwitchingNotationPreservesTheBasedPosition(long offset, long offsetBase, string hex, string dec)
    {
        Assert.Equal(hex, HexDocumentOffset.Format(offset, offsetBase, true));
        Assert.Equal(dec, HexDocumentOffset.Format(offset, offsetBase, false));
        foreach (bool hexadecimal in new[] { true, false })
        {
            string value = HexDocumentOffset.Normalize(hexadecimal ? hex : dec, hexadecimal);
            Assert.True(HexOffsetInput.TryParse(value, offset, offsetBase, out long restored));
            Assert.Equal(offset, restored);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothFormatsRejectInvalidPositions(bool hexadecimal)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HexDocumentOffset.Format(-1, 0, hexadecimal));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexDocumentOffset.Format(0, -1, hexadecimal));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexDocumentOffset.Format(1, long.MaxValue, hexadecimal));
    }
}
