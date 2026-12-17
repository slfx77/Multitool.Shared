// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Diagrams;

/// <summary>What a <see cref="DiagramNode" /> stands for.</summary>
public enum DiagramNodeKind
{
    /// <summary>A heading with a few words below it.</summary>
    Text,

    /// <summary>A frame around other nodes.</summary>
    Area,

    /// <summary>A record with its name, what it is and the things it holds.</summary>
    Record,

    /// <summary>The record the others belong to.</summary>
    Source
}

/// <summary>A place on a diagram.</summary>
/// <param name="X">The distance from the left edge.</param>
/// <param name="Y">The distance from the top edge.</param>
public readonly record struct DiagramPoint(double X, double Y);

/// <summary>One of the things a record node holds.</summary>
/// <param name="Text">Its name.</param>
/// <param name="Detail">A fact at the end of the line, such as a count, or null.</param>
public sealed record DiagramLine(string Text, string? Detail = null);

/// <summary>The colors a diagram's author chose, each as 0xRRGGBBAA. A color that is left out keeps the page's own.</summary>
public sealed record DiagramColors
{
    /// <summary>The node's fill.</summary>
    public uint? Fill { get; init; }

    /// <summary>The node's words.</summary>
    public uint? Ink { get; init; }

    /// <summary>The node's edge, or a link's line.</summary>
    public uint? Line { get; init; }

    /// <summary>The fill behind the heading.</summary>
    public uint? HeadFill { get; init; }

    /// <summary>The heading's words.</summary>
    public uint? HeadInk { get; init; }
}

/// <summary>One box of a diagram.</summary>
/// <param name="Id">The node's stable identity.</param>
/// <param name="Title">The heading.</param>
/// <param name="X">The distance from the diagram's left edge.</param>
/// <param name="Y">The distance from the diagram's top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public sealed record DiagramNode(string Id, string Title, double X, double Y, double Width, double Height)
{
    /// <summary>How the node is drawn.</summary>
    public DiagramNodeKind Kind { get; init; }

    /// <summary>The words under the heading, or what a record is, such as its type and form ID.</summary>
    public string? Text { get; init; }

    /// <summary>What a record holds, in order.</summary>
    public IReadOnlyList<DiagramLine> Lines { get; init; } = [];

    /// <summary>Whether the record holds nothing that can be shown, such as a branch without lines.</summary>
    public bool IsEmpty { get; init; }

    /// <summary>The author's place in the stack; a higher one lies in front.</summary>
    public int Order { get; init; }

    /// <summary>The author's colors, or null.</summary>
    public DiagramColors? Colors { get; init; }
}

/// <summary>A line between two nodes.</summary>
/// <param name="From">The identity of the node it leaves.</param>
/// <param name="To">The identity of the node it leads to.</param>
/// <param name="Points">The line's corners in order.</param>
public sealed record DiagramLink(string From, string To, IReadOnlyList<DiagramPoint> Points)
{
    /// <summary>The line's thickness.</summary>
    public double Thickness { get; init; } = 1;

    /// <summary>Words on the line, or null.</summary>
    public string? Label { get; init; }

    /// <summary>The author's colors, or null.</summary>
    public DiagramColors? Colors { get; init; }
}

/// <summary>Boxes and the lines between them, such as a conversation's branches.</summary>
/// <param name="Nodes">The boxes.</param>
/// <param name="Links">The lines.</param>
/// <param name="Width">The width of the whole diagram.</param>
/// <param name="Height">The height of the whole diagram.</param>
public sealed record DiagramDocument(IReadOnlyList<DiagramNode> Nodes, IReadOnlyList<DiagramLink> Links, double Width, double Height);
