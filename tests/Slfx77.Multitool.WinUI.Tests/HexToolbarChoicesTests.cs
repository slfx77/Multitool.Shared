// SPDX-License-Identifier: 0BSD
// Owned AWE adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the hex toolbar's mode and encoding lists against AWE Contents' order and keys and against Core's enums,
///     without XAML or a window.
/// </summary>
public sealed class HexToolbarChoicesTests
{
    /// <summary>Catches the modes reordered from AWE's Hex then Text, or captioned by another key.</summary>
    [Fact]
    public void ModesFollowAweOrderAndKeys()
    {
        (HexViewMode Mode, string Key)[] expected =
        [
            (HexViewMode.Hex, "AssetContent.Hex"),
            (HexViewMode.Text, "AssetContent.Text")
        ];

        Assert.Equal(expected, HexToolbarChoices.Modes);
        Assert.Equal(0, HexToolbarChoices.ModeIndex(HexViewMode.Hex));
        Assert.Equal(1, HexToolbarChoices.ModeIndex(HexViewMode.Text));
    }

    /// <summary>
    ///     Catches the encodings reordered from AWE's UTF-8, UTF-16 LE, UTF-16 BE, Latin-1, or a key swapped.
    /// </summary>
    [Fact]
    public void EncodingsFollowAweOrderAndKeys()
    {
        (AssetContentEncoding Encoding, string Key)[] expected =
        [
            (AssetContentEncoding.Utf8, "AssetContent.Utf8"),
            (AssetContentEncoding.Utf16LittleEndian, "AssetContent.Utf16Le"),
            (AssetContentEncoding.Utf16BigEndian, "AssetContent.Utf16Be"),
            (AssetContentEncoding.Latin1, "AssetContent.Latin1")
        ];

        Assert.Equal(expected, HexToolbarChoices.Encodings);
        Assert.Equal(0, HexToolbarChoices.EncodingIndex(AssetContentEncoding.Utf8));
        Assert.Equal(3, HexToolbarChoices.EncodingIndex(AssetContentEncoding.Latin1));
    }

    /// <summary>Catches a mode or encoding Core adds that the toolbar cannot show, or one listed twice.</summary>
    [Fact]
    public void EveryCoreValueIsListedOnce()
    {
        Assert.Equal(Enum.GetValues<HexViewMode>().Order(),
            HexToolbarChoices.Modes.Select(choice => choice.Mode).Order());
        Assert.Equal(Enum.GetValues<AssetContentEncoding>().Order(),
            HexToolbarChoices.Encodings.Select(choice => choice.Encoding).Order());
    }

    /// <summary>Catches an unlisted value selecting the first item instead of being refused.</summary>
    [Fact]
    public void UnlistedValuesAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HexToolbarChoices.ModeIndex((HexViewMode)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexToolbarChoices.EncodingIndex((AssetContentEncoding)99));
    }
}
