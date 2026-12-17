// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Diagrams;

/// <summary>Places a record and the records that belong to it under each other, for links a game stores without positions.</summary>
public static class DiagramTree
{
    /// <summary>The most lines a node shows; a longer list ends with the number of those left out.</summary>
    public const int LineLimit = 5;

    private const double Edge = 16, Indent = 42, Width = 480, SourceHeight = 64, HeadHeight = 66, LineHeight = 23, Gap = 14, Elbow = 20, Joint = 32;

    /// <summary>Arranges the nodes; positions and sizes they already have are ignored.</summary>
    /// <param name="source">The record the others belong to.</param>
    /// <param name="children">The records under it, in order.</param>
    public static DiagramDocument Arrange(DiagramNode source, IReadOnlyList<DiagramNode> children)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(children);
        List<DiagramNode> nodes = [source with { Kind = DiagramNodeKind.Source, X = Edge, Y = Edge, Width = Width, Height = SourceHeight }];
        List<DiagramLink> links = [];
        double bottom = Edge + SourceHeight, y = bottom + Edge;
        foreach (var child in children)
        {
            double height = HeadHeight + LineHeight * Math.Min(LineLimit, child.Lines.Count);
            nodes.Add(child with { Kind = DiagramNodeKind.Record, X = Edge + Indent, Y = y, Width = Width - Indent, Height = height });
            links.Add(new DiagramLink(source.Id, child.Id, [new(Edge + Elbow, bottom), new(Edge + Elbow, y + Joint), new(Edge + Indent, y + Joint)]));
            y += height + Gap;
        }
        return new DiagramDocument(nodes, links, Width + 2 * Edge, (children.Count == 0 ? bottom : y - Gap) + Edge);
    }
}
