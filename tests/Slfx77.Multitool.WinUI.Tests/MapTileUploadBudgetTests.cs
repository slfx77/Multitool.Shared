// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Maps;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Pins how many queued tiles one upload tick takes: at most 48 tiles or 24 MiB, at least one tile.</summary>
/// <remarks>
///     Expected counts are worked by hand: 48 quarter-MiB tiles are 12 MiB, so the tile limit binds first; 24 tiles of
///     1 MiB reach 24 MiB exactly and a 25th would exceed it. Near miss: a budget of bytes alone takes all 60 quarter-MiB
///     tiles (15 MiB) in one tick.
/// </remarks>
public sealed class MapTileUploadBudgetTests
{
    private const long Mebibyte = 1L << 20;

    private static readonly long[] OneLargeTile = [32 * Mebibyte];
    private static readonly long[] LargeThenSmall = [32 * Mebibyte, Mebibyte];
    private static readonly long[] SmallThenLarge = [Mebibyte, 32 * Mebibyte];
    private static readonly long[] NothingQueued = [];
    private static readonly long[] NegativeSize = [-1];

    /// <summary>60 queued tiles of 0.25 MiB upload 48 in a tick, and the timer keeps running for the rest.</summary>
    [Fact]
    public void SixtyQuarterMebibyteTilesUploadFortyEight()
    {
        var queued = Enumerable.Repeat(Mebibyte / 4, 60).ToList();
        var plan = MapTileUploadBudget.Default.Plan(queued);
        Assert.Equal(48, plan.Uploads);
        Assert.Equal(12 * Mebibyte, plan.Bytes);
        Assert.True(plan.TimerRuns);
    }

    /// <summary>Near miss: a byte-only budget would upload all 60 quarter-MiB tiles in one tick.</summary>
    [Fact]
    public void AByteOnlyBudgetWouldUploadThemAll()
    {
        var queued = Enumerable.Repeat(Mebibyte / 4, 60).ToList();
        var byteOnly = new MapTileUploadBudget(int.MaxValue, MapTileUploadBudget.DefaultMaximumBytes).Plan(queued);
        Assert.Equal(60, byteOnly.Uploads);
        Assert.NotEqual(byteOnly.Uploads, MapTileUploadBudget.Default.Plan(queued).Uploads);
    }

    /// <summary>30 queued tiles of 1 MiB upload 24 in a tick: exactly 24 MiB.</summary>
    [Fact]
    public void ThirtyOneMebibyteTilesUploadTwentyFour()
    {
        var plan = MapTileUploadBudget.Default.Plan(Enumerable.Repeat(Mebibyte, 30).ToList());
        Assert.Equal(24, plan.Uploads);
        Assert.Equal(24 * Mebibyte, plan.Bytes);
        Assert.True(plan.TimerRuns);
    }

    /// <summary>A single 32 MiB tile still uploads, alone, so the queue never stalls behind it.</summary>
    [Fact]
    public void ASingleLargeTileUploadsAlone()
    {
        var alone = MapTileUploadBudget.Default.Plan(OneLargeTile);
        Assert.Equal(1, alone.Uploads);
        Assert.False(alone.TimerRuns);
        var first = MapTileUploadBudget.Default.Plan(LargeThenSmall);
        Assert.Equal(1, first.Uploads);
        Assert.True(first.TimerRuns);
        var later = MapTileUploadBudget.Default.Plan(SmallThenLarge);
        Assert.Equal(1, later.Uploads);
    }

    /// <summary>An empty queue uploads nothing and says the timer may stop; tiles without content count as tiles.</summary>
    [Fact]
    public void AnEmptyQueueLetsTheTimerStop()
    {
        var plan = MapTileUploadBudget.Default.Plan(NothingQueued);
        Assert.Equal(0, plan.Uploads);
        Assert.False(plan.TimerRuns);
        var empties = MapTileUploadBudget.Default.Plan(Enumerable.Repeat(0L, 50).ToList());
        Assert.Equal(48, empties.Uploads);
        Assert.True(empties.TimerRuns);
    }

    /// <summary>
    ///     The defaults are the World tab's; limits and byte counts out of range are refused, a negative byte count under
    ///     the name of the list that holds it.
    /// </summary>
    [Fact]
    public void DefaultsAndRangesArePinned()
    {
        Assert.Equal(48, MapTileUploadBudget.Default.MaximumTiles);
        Assert.Equal(24 * Mebibyte, MapTileUploadBudget.Default.MaximumBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapTileUploadBudget(0, Mebibyte));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapTileUploadBudget(1, 0));
        var negative = Assert.Throws<ArgumentOutOfRangeException>(() => MapTileUploadBudget.Default.Plan(NegativeSize));
        Assert.Equal("queuedBytes", negative.ParamName);
    }
}
