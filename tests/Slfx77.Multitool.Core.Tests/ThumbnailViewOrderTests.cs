using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Serves real gallery tiles through the production loader in the order their gallery shows them.</summary>
/// <remarks>
///     Each scenario holds the worker in tile 0's decode, as a slow model render does on first display, while it
///     requests the other tiles and may move the view; the order of the following decodes is then recorded.
/// </remarks>
public sealed class ThumbnailViewOrderTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     First display realizes 127 tiles top to bottom, the view and one page kept ready below it; the rows in view
    ///     are served from the top down, then the rows kept ready, instead of from the bottom of the range upward.
    /// </summary>
    [Fact]
    public async Task FirstDisplayServesTheRowsInViewFromTheTop()
    {
        // Nine columns: rows 0 to 6 (tiles 0 to 62) are in view and rows 7 to 14 (tiles 63 to 126) are kept ready.
        var range = new ThumbnailViewRange();
        range.Update(0, 62);
        var served = await ServeAsync(range, 127, request =>
        {
            for (var index = 1; index < 127; index++)
            {
                request(index);
            }
        });

        Assert.Equal(Enumerable.Range(0, 127).ToArray(), served);
    }

    /// <summary>
    ///     Scrolling down one page while work waits serves the new view from the top first, then the kept-ready tiles
    ///     nearest to it; at equal distance the side scrolled toward, realized last, comes first.
    /// </summary>
    [Fact]
    public async Task ScrollingDownOnePageServesTheNewViewFirst()
    {
        // Four columns and three rows in view make a page of 12 tiles; one page is kept ready on each side.
        var range = new ThumbnailViewRange();
        range.Update(0, 11);
        var served = await ServeAsync(range, 36, request =>
        {
            for (var index = 1; index < 24; index++)
            {
                request(index);
            }

            // Tiles 0 to 11 stay realized above the new view; tiles 24 to 35 are realized below it.
            range.Update(12, 23);
            for (var index = 24; index < 36; index++)
            {
                request(index);
            }
        });

        int[] expected =
        [
            0, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23,
            24, 11, 25, 10, 26, 9, 27, 8, 28, 7, 29, 6, 30, 5, 31, 4, 32, 3, 33, 2, 34, 1, 35
        ];
        Assert.Equal(expected, served);
    }

    /// <summary>Tiles that leave the view while they wait lose their place to every tile now in view.</summary>
    [Fact]
    public async Task TileLeavingTheViewWhileWaitingLosesItsPlace()
    {
        var range = new ThumbnailViewRange();
        range.Update(0, 11);
        var served = await ServeAsync(range, 28, request =>
        {
            for (var index = 1; index < 24; index++)
            {
                request(index);
            }

            // Scrolled down one row: tiles 1 to 3 leave the view but stay realized, tiles 24 to 27 are realized.
            range.Update(4, 15);
            for (var index = 24; index < 28; index++)
            {
                request(index);
            }
        });

        int[] expected =
        [
            0, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
            16, 3, 17, 2, 18, 1, 19, 20, 21, 22, 23, 24, 25, 26, 27
        ];
        Assert.Equal(expected, served);
    }

    /// <summary>Tiles that no gallery placed keep the plain newest-first order.</summary>
    [Fact]
    public async Task TilesNoGalleryPlacedKeepNewestFirstOrder()
    {
        var served = await ServeAsync(null, 6, request =>
        {
            for (var index = 1; index < 6; index++)
            {
                request(index);
            }
        });

        Assert.Equal([0, 5, 4, 3, 2, 1], served);
    }

    /// <summary>A tile's rank follows its gallery's view, its distance from the view and its realization.</summary>
    [Fact]
    public void RankFollowsTheViewTheDistanceFromItAndRealization()
    {
        var range = new ThumbnailViewRange();
        var tile = new ThumbnailCacheTestItem { Reference = 30, DisplayName = "30", IsRealized = true };
        Assert.Equal(ThumbnailViewRange.Unplaced, tile.ViewRank);

        // Before the first layout pass the view is unknown, and tiles rank by their index from the top.
        tile.PlaceInView(range, 30);
        Assert.Equal(ThumbnailViewRange.InView + 30, tile.ViewRank);

        range.Update(12, 23);
        Assert.Equal(ThumbnailViewRange.KeptReady + 7, tile.ViewRank);
        Assert.Equal(ThumbnailViewRange.InView, ThumbnailViewRange.Rank(range, 12, true));
        Assert.Equal(ThumbnailViewRange.InView + 11, ThumbnailViewRange.Rank(range, 23, true));
        Assert.Equal(ThumbnailViewRange.KeptReady + 1, ThumbnailViewRange.Rank(range, 11, true));
        Assert.Equal(ThumbnailViewRange.KeptReady + 1, ThumbnailViewRange.Rank(range, 24, true));
        Assert.Equal(ThumbnailViewRange.KeptReady + 12, ThumbnailViewRange.Rank(range, 0, true));
        Assert.Equal(ThumbnailViewRange.Unplaced, ThumbnailViewRange.Rank(range, -1, true));

        range.Update(24, 35);
        Assert.Equal(ThumbnailViewRange.InView + 6, tile.ViewRank);

        tile.IsRealized = false;
        Assert.Equal(ThumbnailViewRange.NotRealized, tile.ViewRank);
    }

    /// <summary>Holds the worker in tile 0's decode while more tiles are requested, then records the order.</summary>
    /// <param name="range">The gallery range that places every tile, or null for tiles no gallery placed.</param>
    /// <param name="count">The number of tiles expected to decode, including the held tile 0.</param>
    /// <param name="whileHeld">Requests tiles by index and may move the view while tile 0 decodes.</param>
    /// <returns>The references in the order the production loader decoded them.</returns>
    private static async Task<int[]> ServeAsync(ThumbnailViewRange? range, int count, Action<Action<int>> whileHeld)
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var served = new ConcurrentQueue<int>();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((reference, _, token) =>
        {
            if (reference == 0)
            {
                entered.TrySetResult();
                if (!release.Wait(WaitLimit, token))
                {
                    throw new TimeoutException("The fixture did not release the first decode.");
                }
            }

            served.Enqueue(reference);
            if (served.Count == count)
            {
                finished.TrySetResult();
            }

            return null;
        }, TestContext.Current.CancellationToken);

        void Request(int index)
        {
            var tile = new ThumbnailCacheTestItem
            {
                Reference = index, DisplayName = index.ToString(CultureInfo.InvariantCulture), IsRealized = true
            };
            if (range is not null)
            {
                tile.PlaceInView(range, index);
            }

            loader.Request(tile);
        }

        Request(0);
        await entered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        try
        {
            whileHeld(Request);
        }
        finally
        {
            // Release the held decode even when a scenario fails.
            release.Set();
        }

        await finished.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        return served.ToArray();
    }
}
