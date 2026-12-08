// SPDX-License-Identifier: 0BSD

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

    /// <summary>The embedded en-US strings exactly as the shared catalog loaded them, with no fallback to the key.</summary>
    /// <returns>The en-US key and text pairs.</returns>
    private static IReadOnlyDictionary<string, string> EnglishStrings() => SharedStrings.Resources["en-US"];
}
