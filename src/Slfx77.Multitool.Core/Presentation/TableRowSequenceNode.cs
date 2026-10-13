namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Retains one row occurrence and its position metadata in a transient balanced sequence.</summary>
/// <param name="item">The exact source reference represented by this occurrence, including null.</param>
internal sealed class TableRowSequenceNode(object? item)
{
    /// <summary>The source reference; rotations and moves never replace this occurrence's item.</summary>
    internal object? Item { get; } = item;

    /// <summary>The preceding subtree in sequence order.</summary>
    internal TableRowSequenceNode? Left { get; set; }

    /// <summary>The following subtree in sequence order.</summary>
    internal TableRowSequenceNode? Right { get; set; }

    /// <summary>The containing node, or null for the root or a detached occurrence.</summary>
    internal TableRowSequenceNode? Parent { get; set; }

    /// <summary>The next unconsumed occurrence of this exact reference during reconciliation.</summary>
    internal TableRowSequenceNode? NextOccurrence { get; set; }

    /// <summary>The AVL subtree height, counting this node.</summary>
    internal int Height { get; set; } = 1;

    /// <summary>The number of row occurrences in this subtree.</summary>
    internal int Count { get; set; } = 1;
}
