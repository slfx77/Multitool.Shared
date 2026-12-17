// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins what a byte column's selection puts on the clipboard, as BMT Raw View copied it, without XAML.
/// </summary>
public sealed class HexCopyTextTests
{
    /// <summary>
    ///     Catches the ASCII column's row breaks pasted as line breaks, or the dots of CR and LF bytes lost.
    /// </summary>
    [Fact]
    public void AsciiCopyLeavesOutRowBreaksOnly()
    {
        Assert.Equal("ABCDEF", HexCopyText.For("AB\r\nCD\nEF\r", true));
        Assert.Equal("A..B", HexCopyText.For("A.\n.B", true));
    }

    /// <summary>Catches the hex column's rows joined or its cells changed.</summary>
    [Fact]
    public void HexCopyKeepsTheSelectionAsShown()
    {
        Assert.Equal("4D 5A \r\n90 00 ", HexCopyText.For("4D 5A \r\n90 00 ", false));
        Assert.Equal("\n", HexCopyText.For("\n", false));
    }

    /// <summary>
    ///     Catches an empty clipboard write when nothing, or only a row break of the ASCII column, is selected.
    /// </summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("\r\n", true)]
    public void NothingSelectedCopiesNothing(string? selection, bool ascii)
    {
        Assert.Null(HexCopyText.For(selection, ascii));
    }
}
