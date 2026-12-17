// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Diagrams;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

public sealed class DiagramTests
{
    [Fact]
    public void Join_LinksFromOnePlace_ForkHalfwayToTheNearestEnd()
    {
        var corners = DiagramRoutes.Join([Link(0, 100, 10), Link(0, 60, 50)]);

        Assert.Equal([new(0, 0), new(30, 0), new(30, 10), new(100, 10)], corners[0]);
        Assert.Equal([new(0, 0), new(30, 0), new(30, 50), new(60, 50)], corners[1]);
    }

    [Fact]
    public void Join_SingleLabeledAndOppositeLinks_KeepTheirOwnWay()
    {
        DiagramLink[] links = [Link(0, 100, 10), Link(0, 80, 20) with { Label = "Yes" }, Link(0, -40, 30), Link(0, 0, 90)];

        Assert.Equal(links.Select(static link => link.Points), DiagramRoutes.Join(links));
    }

    [Fact]
    public void Arrange_PlacesChildrenUnderTheirSourceAndLimitsTheirLines()
    {
        var tree = DiagramTree.Arrange(Node("quest", 0), [Node("short", 1), Node("long", 9)]);

        Assert.Equal((16, 16, 480, 64), Place(tree.Nodes[0]));
        Assert.Equal((58, 96, 438, 89), Place(tree.Nodes[1]));
        Assert.Equal((58, 199, 438, 181), Place(tree.Nodes[2]));
        Assert.Equal([new(36, 80), new(36, 231), new(58, 231)], tree.Links[1].Points);
        Assert.Equal((512, 396), (tree.Width, tree.Height));
    }

    [Fact]
    public void Arrange_SourceAlone_EndsBelowIt() => Assert.Equal(96, DiagramTree.Arrange(Node("quest", 0), []).Height);

    private static (double X, double Y, double Width, double Height) Place(DiagramNode node) => (node.X, node.Y, node.Width, node.Height);

    private static DiagramLink Link(double from, double to, double y) => new("a", "b", [new(from, 0), new(to / 3, 0), new(to / 3, y), new(to, y)]);

    private static DiagramNode Node(string id, int lines) => new(id, id, 0, 0, 0, 0) { Lines = [.. Enumerable.Repeat(new DiagramLine("Topic"), lines)] };
}
