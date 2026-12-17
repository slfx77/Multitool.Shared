// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.WinUI.Maps;
using Xunit;
using Layer = Slfx77.Multitool.WinUI.Maps.MapTileStatusText.Layer;
using Status = Slfx77.Multitool.WinUI.Maps.MapTileStatusText.LayerStatus;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the status-line prefix that says why a visible tiled layer is empty: "label: building" or "label: failed:
///     reason" ahead of the coordinates, in document order, nothing for ready or hidden layers.
/// </summary>
/// <remarks>
///     The format strings are the shared catalog's en-US values of <c>Map.TileLayerBuilding</c> and
///     <c>Map.TileLayerFailed</c>. Near miss: dropping a failed layer's reason leaves the text unable to say why.
/// </remarks>
public sealed class MapTileStatusTextTests
{
    private const string Building = "{0}: building";
    private const string Failed = "{0}: failed: {1}";
    private const string Coordinates = "12, 34 units";

    /// <summary>A building layer's status comes ahead of the coordinates.</summary>
    [Fact]
    public void ABuildingLayerLeadsTheStatusLine()
    {
        var prefix = Prefix(new Layer("Top view", true, Status.Building, null));
        Assert.Equal("Top view: building", prefix);
        Assert.Equal("Top view: building  ·  12, 34 units", MapTileStatusText.Compose(prefix, Coordinates));
        Assert.Equal("Top view: building", MapTileStatusText.Compose(prefix, ""));
    }

    /// <summary>A failed layer's status carries its reason. Near miss: the same text without the reason differs.</summary>
    [Fact]
    public void AFailedLayerShowsItsReason()
    {
        var prefix = Prefix(new Layer("Top view", true, Status.Failed, "Level LEVEL1.MIF failed to build."));
        Assert.Equal("Top view: failed: Level LEVEL1.MIF failed to build.", prefix);
        var withoutReason = Prefix(new Layer("Top view", true, Status.Failed, null));
        Assert.Equal("Top view: failed:", withoutReason);
        Assert.NotEqual(withoutReason, prefix);
    }

    /// <summary>A ready layer adds nothing, and the status line is the coordinates alone.</summary>
    [Fact]
    public void AReadyLayerAddsNothing()
    {
        var prefix = Prefix(new Layer("Top view", true, Status.Ready, "detail"));
        Assert.Null(prefix);
        Assert.Equal(Coordinates, MapTileStatusText.Compose(prefix, Coordinates));
    }

    /// <summary>Two layers that are not ready appear in document order; a ready layer between them adds nothing.</summary>
    [Fact]
    public void TwoLayersAppearInDocumentOrder()
    {
        var prefix = Prefix(new Layer("Upper band", true, Status.Failed, "Out of memory."),
            new Layer("Middle band", true, Status.Ready, null), new Layer("Lower band", true, Status.Building, null));
        Assert.Equal("Upper band: failed: Out of memory.  ·  Lower band: building", prefix);
    }

    /// <summary>A hidden layer's status is not shown.</summary>
    [Fact]
    public void AHiddenLayersStatusIsNotShown()
    {
        Assert.Null(Prefix(new Layer("Top view", false, Status.Building, null)));
        Assert.Equal("Shown: building",
            Prefix(new Layer("Hidden", false, Status.Failed, "x"), new Layer("Shown", true, Status.Building, null)));
    }

    /// <summary>Composes a prefix with the en-US formats in the invariant culture.</summary>
    /// <param name="layers">The tiled layers that report a status, in document order.</param>
    /// <returns>The prefix, or null.</returns>
    private static string? Prefix(params Layer[] layers)
    {
        return MapTileStatusText.Prefix(layers, Building, Failed, CultureInfo.InvariantCulture);
    }
}
