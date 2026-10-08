// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks legend ordinals, initial visibility and category admission.</summary>
public sealed class MapLegendTests
{
    private static readonly string[] CategoryOrder = ["static", "sound", "marker"];

    /// <summary>Ordinals follow the supplied order, lookups are ordinal, and only visible-by-default categories are listed.</summary>
    [Fact]
    public void LegendKeepsOrderOrdinalsAndDefaultVisibility()
    {
        var categories = new List<MapCategory>
        {
            new("static", "Static", Vector4.One),
            new("sound", "Sound", Vector4.One, visibleByDefault: false),
            new("marker", "Map marker", new Vector4(1, 1, 1, .5f), iconKey: "marker.city")
        };
        var legend = new MapLegend(categories);
        categories.Clear();

        Assert.Equal(CategoryOrder, legend.Categories.Select(static category => category.Id));
        Assert.True(legend.TryGetIndex("sound", out var sound));
        Assert.Equal(1, sound);
        Assert.False(legend.TryGetIndex("SOUND", out var missing));
        Assert.Equal(-1, missing);
        Assert.True(legend.DefaultVisibleIds.SetEquals(["static", "marker"]));
        Assert.Equal("marker.city", legend.Categories[2].IconKey);
        Assert.Empty(MapLegend.Empty.Categories);
    }

    /// <summary>Repeated identities and oversized legends are rejected before a document can refer to them.</summary>
    [Fact]
    public void LegendRejectsRepeatedIdentitiesAndTooManyCategories()
    {
        var category = new MapCategory("static", "Static", Vector4.One);
        Assert.Throws<ArgumentException>(() =>
            new MapLegend([category, new MapCategory("static", "Other", Vector4.Zero)]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapLegend(Enumerable.Repeat(category, MapLimits.MaximumCategories + 1).ToArray()));
        Assert.Throws<ArgumentException>(() => new MapLegend([category, null!]));
    }

    /// <summary>Category text and colors are validated with the map's existing straight-alpha color rule.</summary>
    [Fact]
    public void CategoryRejectsInvalidColorAndText()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapCategory("a", "A", new Vector4(2, 0, 0, 1)));
        Assert.Throws<ArgumentException>(() => new MapCategory("  ", "A", Vector4.One));
        Assert.Throws<ArgumentNullException>(() => new MapCategory("a", null!, Vector4.One));
        Assert.Throws<ArgumentException>(() => new MapCategory("a", "A", Vector4.One, iconKey: ""));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapCategory(new string('x', MapLimits.MaximumTextLength + 1), "A", Vector4.One));
        Assert.Equal(string.Empty, new MapCategory("a", string.Empty, Vector4.One).Label);
    }
}
