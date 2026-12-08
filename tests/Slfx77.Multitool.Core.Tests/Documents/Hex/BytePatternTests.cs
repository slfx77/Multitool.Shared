// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     Search patterns: hexadecimal with 0x prefixes, spaces and dashes; partial bytes and other characters rejected;
///     the 4096-byte limit; text in each encoding with strict failures; and ASCII case folding per code unit only.
///     Every expected byte is written out by hand.
/// </summary>
public sealed class BytePatternTests
{
    /// <summary>Each accepted hexadecimal form gives the same two bytes, matched exactly.</summary>
    /// <param name="text">The typed hexadecimal.</param>
    [Theory]
    [InlineData("4D5A")]
    [InlineData("4d 5a")]
    [InlineData("0x4D5A")]
    [InlineData("0x4D 0x5A")]
    [InlineData("4D-5A")]
    [InlineData(" 0X4d-0x5A ")]
    [InlineData("4D\t5A")]
    public void HexAcceptsPrefixesSpacesAndDashes(string text)
    {
        var pattern = BytePattern.ParseHex(text);

        Assert.Equal(new byte[] { 0x4D, 0x5A }, pattern.Bytes.ToArray());
        Assert.Equal(2, pattern.Length);
        Assert.False(pattern.IsCaseFolded);
    }

    /// <summary>No byte, a lone digit, a separator inside a byte, a bare or misplaced 0x, or a non-digit is rejected.</summary>
    /// <param name="text">The typed hexadecimal.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" - ")]
    [InlineData("4D5")]
    [InlineData("4 D5A")]
    [InlineData("4D-5")]
    [InlineData("4G")]
    [InlineData("0x")]
    [InlineData("0x 4D")]
    [InlineData("4D0x5A")]
    [InlineData("4D,5A")]
    public void HexRejectsPartialBytesAndOtherCharacters(string text)
    {
        Assert.Throws<FormatException>(() => BytePattern.ParseHex(text));
    }

    /// <summary>4096 bytes are accepted from hex or raw bytes; 4097 are rejected as too long, not as malformed.</summary>
    [Fact]
    public void PatternsHoldAtMost4096Bytes()
    {
        var largest = BytePattern.ParseHex(string.Concat(Enumerable.Repeat("A5", 4096)));
        Assert.Equal(4096, largest.Length);
        Assert.All(largest.Bytes.ToArray(), value => Assert.Equal(0xA5, value));
        Assert.Equal(4096, BytePattern.FromBytes(new byte[4096]).Length);
        Assert.Equal(4096, BytePattern.MaximumBytes);

        var tooLong = Assert.Throws<ArgumentException>(() =>
            BytePattern.ParseHex(string.Concat(Enumerable.Repeat("A5", 4097))));
        Assert.Equal("text", tooLong.ParamName);
        Assert.Throws<ArgumentException>(() => BytePattern.FromBytes(new byte[4097]));
        Assert.Throws<ArgumentException>(() => BytePattern.FromBytes([]));
        Assert.Throws<ArgumentException>(() =>
            BytePattern.FromText(new string('a', 4097), AssetContentEncoding.Utf8, true));
        Assert.Throws<ArgumentNullException>(() => BytePattern.ParseHex(null!));
    }

    /// <summary>"Hé" encodes as each encoding writes it, with no byte order mark.</summary>
    /// <param name="encoding">The selected encoding.</param>
    /// <param name="expected">The bytes written out by hand.</param>
    [Theory]
    [InlineData(AssetContentEncoding.Utf8, new byte[] { 0x48, 0xC3, 0xA9 })]
    [InlineData(AssetContentEncoding.Utf16LittleEndian, new byte[] { 0x48, 0x00, 0xE9, 0x00 })]
    [InlineData(AssetContentEncoding.Utf16BigEndian, new byte[] { 0x00, 0x48, 0x00, 0xE9 })]
    [InlineData(AssetContentEncoding.Latin1, new byte[] { 0x48, 0xE9 })]
    public void TextIsEncodedInTheSelectedEncoding(AssetContentEncoding encoding, byte[] expected)
    {
        var pattern = BytePattern.FromText("Hé", encoding, true);

        Assert.Equal(expected, pattern.Bytes.ToArray());
        Assert.False(pattern.IsCaseFolded);
        Assert.True(pattern.IsMatch(expected));
    }

    /// <summary>
    ///     A character the encoding cannot hold, an unpaired surrogate, empty text, null text and an undefined encoding
    ///     are rejected instead of being replaced.
    /// </summary>
    [Fact]
    public void TextThatCannotBeEncodedStrictlyIsRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            BytePattern.FromText("€", AssetContentEncoding.Latin1, true));
        Assert.ThrowsAny<ArgumentException>(() =>
            BytePattern.FromText("a\uD800", AssetContentEncoding.Utf8, true));
        Assert.ThrowsAny<ArgumentException>(() =>
            BytePattern.FromText("\uDC00", AssetContentEncoding.Utf16LittleEndian, false));
        Assert.Throws<ArgumentException>(() => BytePattern.FromText("", AssetContentEncoding.Utf8, true));
        Assert.Throws<ArgumentNullException>(() => BytePattern.FromText(null!, AssetContentEncoding.Utf8, true));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BytePattern.FromText("a", (AssetContentEncoding)99, true));
    }

    /// <summary>
    ///     Ignoring case in UTF-8 folds 'a' and 'Z' only: the digit and the two bytes of 'é' still match exactly, so
    ///     'É' (C3 89) and 0x11 (the digit with its case bit flipped) do not match.
    /// </summary>
    [Fact]
    public void IgnoringCaseFoldsAsciiLettersOnly()
    {
        var pattern = BytePattern.FromText("aZ1é", AssetContentEncoding.Utf8, false);
        var exact = BytePattern.FromText("aZ1é", AssetContentEncoding.Utf8, true);

        Assert.True(pattern.IsCaseFolded);
        Assert.Equal(new byte[] { 0x61, 0x5A, 0x31, 0xC3, 0xA9 }, pattern.Bytes.ToArray());
        Assert.True(pattern.IsMatch([0x41, 0x7A, 0x31, 0xC3, 0xA9]));
        Assert.True(pattern.IsMatch([0x61, 0x5A, 0x31, 0xC3, 0xA9, 0xFF]));
        Assert.False(pattern.IsMatch([0x41, 0x7A, 0x31, 0xC3, 0x89]));
        Assert.False(pattern.IsMatch([0x41, 0x7A, 0x11, 0xC3, 0xA9]));
        Assert.False(pattern.IsMatch([0x61, 0x5A, 0x31, 0xC3]));
        Assert.False(exact.IsCaseFolded);
        Assert.False(exact.IsMatch([0x41, 0x7A, 0x31, 0xC3, 0xA9]));
        Assert.False(BytePattern.FromText("é", AssetContentEncoding.Latin1, false).IsCaseFolded);
        Assert.False(BytePattern.FromText("12-", AssetContentEncoding.Utf8, false).IsCaseFolded);
    }

    /// <summary>
    ///     In UTF-16 a code unit is a letter only when its high byte is zero. 'A' folds in both byte orders, while
    ///     U+4100, whose high byte happens to be 0x41, is not a letter and matches exactly.
    /// </summary>
    [Fact]
    public void Utf16FoldsWholeCodeUnits()
    {
        var little = BytePattern.FromText("A", AssetContentEncoding.Utf16LittleEndian, false);
        var big = BytePattern.FromText("A", AssetContentEncoding.Utf16BigEndian, false);
        var ideograph = BytePattern.FromText("䄀", AssetContentEncoding.Utf16LittleEndian, false);

        Assert.True(little.IsMatch([0x41, 0x00]));
        Assert.True(little.IsMatch([0x61, 0x00]));
        Assert.False(little.IsMatch([0x61, 0x20]));
        Assert.Equal(new byte[] { 0x00, 0x41 }, big.Bytes.ToArray());
        Assert.True(big.IsMatch([0x00, 0x61]));
        Assert.False(big.IsMatch([0x20, 0x61]));
        Assert.Equal(new byte[] { 0x00, 0x41 }, ideograph.Bytes.ToArray());
        Assert.False(ideograph.IsCaseFolded);
        Assert.False(ideograph.IsMatch([0x00, 0x61]));
    }

    /// <summary>
    ///     The search box rule: hex mode parses hexadecimal and ignores Match case; in text mode a 0x prefix still means
    ///     hexadecimal, and anything else is text.
    /// </summary>
    [Fact]
    public void CreateFollowsTheSearchBoxRules()
    {
        Assert.Equal(new byte[] { 0x4D }, BytePattern.Create("4D", true, AssetContentEncoding.Utf8, true).Bytes.ToArray());
        Assert.Equal(new byte[] { 0x4D },
            BytePattern.Create("0x4D", false, AssetContentEncoding.Utf8, true).Bytes.ToArray());
        Assert.Equal(new byte[] { 0x34, 0x44 },
            BytePattern.Create("4D", false, AssetContentEncoding.Utf8, true).Bytes.ToArray());
        Assert.False(BytePattern.Create("6D", true, AssetContentEncoding.Utf8, false).IsCaseFolded);
        Assert.True(BytePattern.Create("m", false, AssetContentEncoding.Utf8, false).IsCaseFolded);
        Assert.Throws<FormatException>(() => BytePattern.Create("zz", true, AssetContentEncoding.Utf8, true));
        Assert.Throws<ArgumentNullException>(() => BytePattern.Create(null!, false, AssetContentEncoding.Utf8, true));
    }

    /// <summary>Raw bytes are copied, so changing the caller's array afterward leaves the pattern alone.</summary>
    [Fact]
    public void RawBytesAreCopied()
    {
        byte[] input = [1, 2, 3];

        var pattern = BytePattern.FromBytes(input);
        input[0] = 9;

        Assert.Equal(new byte[] { 1, 2, 3 }, pattern.Bytes.ToArray());
        Assert.False(pattern.IsCaseFolded);
        Assert.True(pattern.IsMatch([1, 2, 3, 4]));
        Assert.False(pattern.IsMatch([9, 2, 3]));
    }
}
