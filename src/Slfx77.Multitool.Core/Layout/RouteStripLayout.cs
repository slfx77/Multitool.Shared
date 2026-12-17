// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Layout;

/// <summary>Where one stop stands on a strip of stops.</summary>
/// <param name="X">The distance of its middle from the strip's left edge.</param>
/// <param name="Above">Whether its name stands above the line. A fork's choice stands below it.</param>
public readonly record struct RouteStripPlace(double X, bool Above);

/// <summary>Places the stops of a route side by side, with names by turns above and below the line and room for its forks.</summary>
/// <remarks>The strip is a diagram: every stop gets the same room, whatever the distance to the next one is.</remarks>
public static class RouteStripLayout
{
    /// <summary>The distance of the first and the last stop from the strip's edges, half the width of a name.</summary>
    public const double Margin = 56;

    private const double LeastStep = 50.5;
    private const double ForkRoom = 10;
    private const double RepeatRoom = 26;

    /// <summary>The least width at which the names don't touch.</summary>
    /// <param name="forks">For each stop, whether it lies on a detour that a traveller may leave out.</param>
    public static double LeastWidth(IReadOnlyList<bool> forks)
    {
        var room = Room(forks, Sides(forks));
        return (2 * Margin) + ((forks.Count - 1) * LeastStep) + room[^1];
    }

    /// <summary>Places every stop in a width.</summary>
    /// <param name="forks">For each stop, whether it lies on a detour that a traveller may leave out; never the first or the last one.</param>
    /// <param name="width">The strip's width.</param>
    public static IReadOnlyList<RouteStripPlace> Create(IReadOnlyList<bool> forks, double width)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        bool[] above = Sides(forks);
        double[] room = Room(forks, above);
        double step = Math.Max(0, width - (2 * Margin) - room[^1]) / (forks.Count - 1);
        return [.. forks.Select((_, stop) => new RouteStripPlace(Margin + (stop * step) + room[stop], above[stop]))];
    }

    // The stops on both sides of a fork stand above, because the fork's choice takes the room below. Between two forks
    // with an even number of stops, two neighbors therefore stand above; they are in the middle and get more room.
    private static bool[] Sides(IReadOnlyList<bool> forks)
    {
        ArgumentNullException.ThrowIfNull(forks);
        if (forks.Count < 2)
        {
            throw new ArgumentException("A route has at least two stops.", nameof(forks));
        }
        if (forks[0] || forks[^1])
        {
            throw new ArgumentException("A route does not start or end with a fork.", nameof(forks));
        }
        var above = new bool[forks.Count];
        for (int start = 0; start < forks.Count;)
        {
            if (forks[start])
            {
                start++;
                continue;
            }
            int end = start;
            while (end + 1 < forks.Count && !forks[end + 1])
            {
                end++;
            }
            int count = end - start + 1, half = (count / 2) - 1;
            bool afterFork = start > 0, beforeFork = end < forks.Count - 1;
            int repeat = afterFork && beforeFork && count % 2 == 0 ? half + (half % 2) : count;
            for (int stop = start; stop <= end; stop++)
            {
                int turn = afterFork ? stop - start - (stop - start > repeat ? 1 : 0) : beforeFork ? end - stop : stop - start + 1;
                above[stop] = turn % 2 == 0;
            }
            start = end + 1;
        }
        return above;
    }

    private static double[] Room(IReadOnlyList<bool> forks, bool[] above)
    {
        var room = new double[forks.Count];
        for (int stop = 1; stop < forks.Count; stop++)
        {
            bool fork = forks[stop] || forks[stop - 1];
            room[stop] = room[stop - 1] + (fork ? ForkRoom : above[stop] == above[stop - 1] ? RepeatRoom : 0);
        }
        return room;
    }
}
