// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Diagrams;

/// <summary>Draws links that leave one place in the same direction as one line that forks, instead of as several lines side by side.</summary>
public static class DiagramRoutes
{
    /// <summary>Finds the corners to draw.</summary>
    /// <param name="links">The links as their author drew them.</param>
    /// <returns>One list of corners for every link, in the same order.</returns>
    public static IReadOnlyList<IReadOnlyList<DiagramPoint>> Join(IReadOnlyList<DiagramLink> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        var corners = links.Select(static link => link.Points).ToArray();
        // A line with words on it keeps its own way, so the words stay beside it.
        var starts = Enumerable.Range(0, links.Count)
            .Where(index => links[index].Points.Count > 1 && string.IsNullOrEmpty(links[index].Label) && Direction(links[index]) != 0)
            .GroupBy(index => (links[index].Points[0], Direction(links[index]), links[index].Thickness));
        foreach (var start in starts)
        {
            int[] group = [.. start];
            if (group.Length < 2)
            {
                continue;
            }
            var (from, direction, _) = start.Key;
            double nearest = direction > 0 ? group.Min(End) : group.Max(End), fork = (from.X + nearest) / 2;
            foreach (int index in group)
            {
                var end = links[index].Points[^1];
                corners[index] = [from, new DiagramPoint(fork, from.Y), new DiagramPoint(fork, end.Y), end];
            }
        }
        return corners;

        double End(int index) => links[index].Points[^1].X;
    }

    private static int Direction(DiagramLink link) => Math.Sign(link.Points[^1].X - link.Points[0].X);
}
