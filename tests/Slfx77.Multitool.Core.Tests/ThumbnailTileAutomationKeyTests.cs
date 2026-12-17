// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     A tile has an automation identifier only when its adapter gives one, so galleries that give none keep
///     today's automation tree; an adapter can make rows with one name distinct.
/// </summary>
public sealed class ThumbnailTileAutomationKeyTests
{
    [Fact]
    public void TileWithoutKeyHasNone()
    {
        var tile = new ThumbnailCacheTestItem { Reference = 1, DisplayName = "bits.psx" };
        Assert.Equal(string.Empty, tile.AutomationKey);
    }

    [Fact]
    public void AdapterKeysTellRowsWithOneNameApart()
    {
        var first = new KeyedItem("Psx/Ps1/bits.psx") { Reference = 1, DisplayName = "bits.psx" };
        var second = new KeyedItem("Psx/Xbox/bits.psx") { Reference = 2, DisplayName = "bits.psx" };
        Assert.Equal("Item.Psx/Ps1/bits.psx", first.AutomationKey);
        Assert.NotEqual(first.AutomationKey, second.AutomationKey);
    }

    /// <summary>A tile whose adapter names it by path.</summary>
    /// <param name="path">The item's path.</param>
    private sealed class KeyedItem(string path) : ThumbnailItem<int>
    {
        /// <inheritdoc />
        public override string Caption => "thumbnail";

        /// <inheritdoc />
        public override string Badge => string.Empty;

        /// <inheritdoc />
        public override string AutomationKey => "Item." + path;
    }
}
