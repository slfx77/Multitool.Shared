// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The embedded en-US catalog holds every string the hex view reads: each HexView key with exactly its planned
///     English text, and each AssetContent key the view reuses for its toolbar and status line. A catalog that lacks a
///     key returns the key itself, so without these checks a missing key would show as raw text such as
///     "HexView.Search" and no other test would fail.
/// </summary>
public sealed class SharedStringsHexKeysTests
{
    /// <summary>Each HexView key is in the en-US catalog with its planned text, placeholders included.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="expected">The planned en-US text.</param>
    [Theory]
    [InlineData("HexView.Search", "Search")]
    [InlineData("HexView.SearchHint", "Search...")]
    [InlineData("HexView.SearchText", "Text")]
    [InlineData("HexView.SearchHex", "Hex")]
    [InlineData("HexView.MatchCase", "Match case")]
    [InlineData("HexView.FindPrevious", "Find previous")]
    [InlineData("HexView.FindNext", "Find next")]
    [InlineData("HexView.Results", "{0} of {1}")]
    [InlineData("HexView.ResultsCapped", "{0} of {1}+")]
    [InlineData("HexView.NoResults", "No results")]
    [InlineData("HexView.InvalidHex", "Invalid hex")]
    [InlineData("HexView.Minimap", "Minimap")]
    [InlineData("HexView.ZoomMin", "1x")]
    [InlineData("HexView.ZoomMax", "10x")]
    [InlineData("HexView.Copy", "Copy")]
    [InlineData("HexView.Position", "Offset: 0x{0} - 0x{1} ({2} - {3}) of {4} bytes")]
    [InlineData("HexView.Legend", "Region colors")]
    [InlineData("HexView.MinimapZoom", "Minimap zoom")]
    [InlineData("HexView.ScrollPosition", "Scroll position")]
    [InlineData("HexView.SideScrollPosition", "Horizontal scroll position")]
    [InlineData("HexView.InvalidOffsetRange", "Enter a byte offset from {0} through {1}.")]
    [InlineData("HexView.Shortcut.OpenSearch.Keys", "Ctrl+F")]
    [InlineData("HexView.Shortcut.OpenSearch.Action", "Open the search bar")]
    [InlineData("HexView.Shortcut.FindNext.Keys", "F3")]
    [InlineData("HexView.Shortcut.FindNext.Action", "Find next match")]
    [InlineData("HexView.Shortcut.FindPrevious.Keys", "Shift+F3")]
    [InlineData("HexView.Shortcut.FindPrevious.Action", "Find previous match")]
    [InlineData("HexView.Shortcut.Enter.Keys", "Enter")]
    [InlineData("HexView.Shortcut.Enter.Action", "Search from the search box, or go to the offset typed in the offset box")]
    [InlineData("HexView.Shortcut.ShiftEnter.Keys", "Shift+Enter")]
    [InlineData("HexView.Shortcut.ShiftEnter.Action", "Find previous match from the search box")]
    [InlineData("HexView.Shortcut.CloseSearch.Keys", "Esc")]
    [InlineData("HexView.Shortcut.CloseSearch.Action", "Close the search bar")]
    [InlineData("HexView.Shortcut.ScrollRow.Keys", "Up / Down")]
    [InlineData("HexView.Shortcut.ScrollRow.Action", "Scroll by one row")]
    [InlineData("HexView.Shortcut.ScrollScreen.Keys", "Page Up / Page Down")]
    [InlineData("HexView.Shortcut.ScrollScreen.Action", "Scroll by one screen")]
    [InlineData("HexView.Shortcut.ScrollEnds.Keys", "Home / End")]
    [InlineData("HexView.Shortcut.ScrollEnds.Action", "Scroll to the first or the last row")]
    [InlineData("HexView.Shortcut.ScrollTenRows.Keys", "Ctrl+Mouse wheel")]
    [InlineData("HexView.Shortcut.ScrollTenRows.Action", "Scroll by ten rows")]
    [InlineData("HexView.Shortcut.Copy.Keys", "Ctrl+C")]
    [InlineData("HexView.Shortcut.Copy.Action", "Copy the selected hex or ASCII text")]
    public void HexViewKeysHaveThePlannedText(string key, string expected)
    {
        var text = Assert.Contains(key, EnglishStrings());

        Assert.Equal(expected, text);
    }

    /// <summary>Each AssetContent key the hex view reuses is in the en-US catalog with some text.</summary>
    /// <param name="key">The resource key.</param>
    [Theory]
    [InlineData("AssetContent.View")]
    [InlineData("AssetContent.Hex")]
    [InlineData("AssetContent.Text")]
    [InlineData("AssetContent.Encoding")]
    [InlineData("AssetContent.Utf8")]
    [InlineData("AssetContent.Utf16Le")]
    [InlineData("AssetContent.Utf16Be")]
    [InlineData("AssetContent.Latin1")]
    [InlineData("AssetContent.Previous")]
    [InlineData("AssetContent.Next")]
    [InlineData("AssetContent.Go")]
    [InlineData("AssetContent.Cancel")]
    [InlineData("AssetContent.OffsetHint")]
    [InlineData("AssetContent.InvalidOffset")]
    [InlineData("AssetContent.Range")]
    [InlineData("AssetContent.Ready")]
    [InlineData("AssetContent.Canceled")]
    [InlineData("AssetContent.Failed")]
    [InlineData("AssetContent.Loading")]
    [InlineData("AssetContent.Searching")]
    [InlineData("AssetContent.Found")]
    [InlineData("AssetContent.NotFound")]
    [InlineData("AssetContent.InvalidText")]
    [InlineData("AssetContent.InvalidPattern")]
    public void ReusedAssetContentKeysExist(string key)
    {
        var text = Assert.Contains(key, EnglishStrings());

        Assert.False(string.IsNullOrWhiteSpace(text));
    }

    /// <summary>Every shortcut row names two keys the en-US catalog holds, so no row shows a raw key.</summary>
    [Fact]
    public void EveryShortcutRowNamesCatalogKeys()
    {
        var strings = EnglishStrings();

        Assert.Equal(11, HexViewShortcuts.All.Count);
        Assert.All(HexViewShortcuts.All, row =>
        {
            Assert.Contains(row.KeysKey, strings);
            Assert.Contains(row.ActionKey, strings);
        });
    }

    /// <summary>The embedded en-US strings exactly as the shared catalog loaded them, with no fallback to the key.</summary>
    /// <returns>The en-US key and text pairs.</returns>
    private static IReadOnlyDictionary<string, string> EnglishStrings() => SharedStrings.Resources["en-US"];
}
