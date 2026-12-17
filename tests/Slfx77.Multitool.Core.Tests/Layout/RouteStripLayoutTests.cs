// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Layout;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Layout;

/// <summary>Verifies that the names on a strip of stops stay apart and leave room for the choices at a fork.</summary>
public sealed class RouteStripLayoutTests
{
    // Eighteen stops with detours at the ninth and the sixteenth.
    private static readonly bool[] Trail = [.. Enumerable.Range(0, 18).Select(stop => stop is 8 or 15)];

    [Fact]
    public void TheStopsBesideAForkStandAbove()
    {
        var places = RouteStripLayout.Create(Trail, 1064);

        Assert.True(places[7].Above);
        Assert.True(places[9].Above);
        Assert.True(places[14].Above);
        Assert.True(places[16].Above);
    }

    [Fact]
    public void NamesTakeTurnsExceptForOnePairBetweenForks()
    {
        var places = RouteStripLayout.Create(Trail, 1064);

        int[] repeats = [.. Enumerable.Range(1, 17).Where(stop => !Trail[stop] && !Trail[stop - 1] && places[stop].Above == places[stop - 1].Above)];
        Assert.Equal([12], repeats);
        Assert.True(places[12].Above);
    }

    [Fact]
    public void TheStripFillsItsWidth()
    {
        var places = RouteStripLayout.Create(Trail, 1300);

        Assert.Equal(RouteStripLayout.Margin, places[0].X);
        Assert.Equal(1300 - RouteStripLayout.Margin, places[^1].X, 6);
        Assert.All(Enumerable.Range(1, 17), stop => Assert.True(places[stop].X > places[stop - 1].X));
    }

    [Fact]
    public void NamesOnOneSideStayApartAtTheLeastWidth()
    {
        var places = RouteStripLayout.Create(Trail, RouteStripLayout.LeastWidth(Trail));

        foreach (bool above in new[] { true, false })
        {
            double[] row = [.. Enumerable.Range(0, 18).Where(stop => !Trail[stop] && places[stop].Above == above).Select(stop => places[stop].X)];
            Assert.All(row.Zip(row.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 74));
        }
    }

    [Fact]
    public void ARouteWithoutForksTakesTurnsFromBelow()
    {
        var places = RouteStripLayout.Create(new bool[5], 600);

        Assert.Equal([false, true, false, true, false], places.Select(place => place.Above));
        Assert.Equal(places[1].X - places[0].X, places[4].X - places[3].X, 6);
    }

    [Fact]
    public void AForkNeedsAStopOnEachSide()
    {
        Assert.Throws<ArgumentException>(() => RouteStripLayout.Create([true, false], 600));
        Assert.Throws<ArgumentException>(() => RouteStripLayout.Create([false, true], 600));
        Assert.Throws<ArgumentException>(() => RouteStripLayout.Create([false], 600));
    }
}
