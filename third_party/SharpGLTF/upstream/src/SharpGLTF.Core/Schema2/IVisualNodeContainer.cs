using System.Collections.Generic;

namespace SharpGLTF.Schema2;

/// <summary>
///     Represents an abstract interface for a visual hierarchy.
///     Implemented by <see cref="Node" /> and <see cref="Scene" />.
/// </summary>
public interface IVisualNodeContainer
{
    IEnumerable<Node> VisualChildren { get; }

    Node CreateNode(string name = null);
}
