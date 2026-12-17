// SPDX-License-Identifier: 0BSD
// Owned AWE adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using System.Globalization;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins how a decoded Text-mode page marks undecodable bytes over the settled status, as AWE Contents did, and that
///     the status line words a refused offset as Core's HexOffsetInput does.
/// </summary>
public sealed class HexViewStatusTests
{
    /// <summary>
    ///     Catches a page with undecodable bytes shown as plain Ready, or a match's status lost on a bad page.
    /// </summary>
    [Fact]
    public void InvalidPagesMarkReadyAndFound()
    {
        Assert.Equal(HexViewStatus.InvalidText, HexViewStatus.ForTextPage(HexViewStatus.Ready, true));
        Assert.Equal(HexViewStatus.FoundInvalidText, HexViewStatus.ForTextPage(HexViewStatus.Found, true));
        Assert.Equal(HexViewStatus.InvalidText, HexViewStatus.ForTextPage(HexViewStatus.InvalidText, true));
    }

    /// <summary>Catches a stale invalid-text warning kept after a clean page.</summary>
    [Fact]
    public void CleanPagesClearTheMark()
    {
        Assert.Equal(HexViewStatus.Ready, HexViewStatus.ForTextPage(HexViewStatus.InvalidText, false));
        Assert.Equal(HexViewStatus.Found, HexViewStatus.ForTextPage(HexViewStatus.FoundInvalidText, false));
        Assert.Equal(HexViewStatus.Ready, HexViewStatus.ForTextPage(HexViewStatus.Ready, false));
    }

    /// <summary>
    ///     Catches a page that hides what the user last did (no match, a refused pattern, a cancel, a failure or a
    ///     refused offset, with or without an offset base).
    /// </summary>
    [Theory]
    [InlineData(HexViewStatus.NotFound)]
    [InlineData(HexViewStatus.InvalidPattern)]
    [InlineData(HexViewStatus.Canceled)]
    [InlineData(HexViewStatus.Failed)]
    [InlineData(HexOffsetInput.InvalidOffsetKey)]
    [InlineData(HexOffsetInput.InvalidOffsetRangeKey)]
    public void OtherStatusesStay(string settled)
    {
        Assert.Equal(settled, HexViewStatus.ForTextPage(settled, true));
        Assert.Equal(settled, HexViewStatus.ForTextPage(settled, false));
    }

    /// <summary>
    ///     Catches the status line's refused offset drifting from Core's HexOffsetInput.InvalidOffsetMessage: another
    ///     key, or other arguments, for a source without an offset base or with one. Both go through a catalog that
    ///     writes the key and its arguments as they are, so any difference shows.
    /// </summary>
    [Theory]
    [InlineData(4096L, 0L, HexOffsetInput.InvalidOffsetKey)]
    [InlineData(4096L, 4096L, HexOffsetInput.InvalidOffsetRangeKey)]
    public void ARefusedOffsetReadsAsCoreWordsIt(long length, long offsetBase, string key)
    {
        var catalog = new EchoCatalog();
        var refused = HexViewStatus.RefusedOffset(new HexRowLayout(length, offsetBase));

        Assert.Equal(key, refused.Key);
        Assert.Equal(HexOffsetInput.InvalidOffsetMessage(catalog, length, offsetBase),
            catalog.Format(refused.Key, refused.Arguments));
    }

    /// <summary>A catalog that writes a key and its arguments as they are, so two messages compare exactly.</summary>
    private sealed class EchoCatalog : IStringCatalog
    {
        /// <inheritdoc />
        public CultureInfo Culture => CultureInfo.InvariantCulture;

        /// <inheritdoc />
        public string GetString(string key) => key;

        /// <inheritdoc />
        public string Format(string key, params object?[] arguments) =>
            key + "(" + string.Join(", ", arguments.Select(argument => Convert.ToString(argument, Culture))) + ")";
    }
}
