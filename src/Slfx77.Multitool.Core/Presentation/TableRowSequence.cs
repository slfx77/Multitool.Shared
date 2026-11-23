using System.Collections;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Indexes transient row occurrences with an AVL tree so physical moves and ranks take logarithmic time.</summary>
internal sealed class TableRowSequence : IEnumerable<object?>
{
    private TableRowSequenceNode? _root;
    private int _version;

    /// <summary>Builds a balanced sequence in linear time without replacing or cloning any row reference.</summary>
    /// <param name="items">The row occurrences in their currently displayed order.</param>
    internal TableRowSequence(IReadOnlyList<object?> items)
    {
        _root = BuildTree(items, 0, items.Count, null);
    }

    /// <summary>The number of currently displayed row occurrences.</summary>
    internal int Count => _root?.Count ?? 0;

    /// <summary>Gets the exact row reference at a displayed index.</summary>
    /// <param name="index">The zero-based displayed index.</param>
    internal object? this[int index] => GetNode(index).Item;

    /// <summary>Enumerates current displayed rows and rejects mutation during enumeration.</summary>
    public IEnumerator<object?> GetEnumerator()
    {
        return EnumerateItems(_version).GetEnumerator();
    }

    /// <summary>Provides the non-generic enumeration used by native collection consumers.</summary>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    /// <summary>Finds a row using the same default object equality as the ordinary backing list.</summary>
    /// <param name="value">The value to locate, including null.</param>
    internal int IndexOf(object? value)
    {
        var index = 0;
        foreach (var node in GetNodes())
        {
            if (EqualityComparer<object?>.Default.Equals(node.Item, value))
            {
                return index;
            }

            index++;
        }

        return -1;
    }

    /// <summary>Locates an occurrence by its subtree ranks.</summary>
    /// <param name="index">The zero-based displayed index.</param>
    internal TableRowSequenceNode GetNode(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        var node = _root!;
        while (true)
        {
            var leftCount = node.Left?.Count ?? 0;
            if (index < leftCount)
            {
                node = node.Left!;
            }
            else if (index == leftCount)
            {
                return node;
            }
            else
            {
                index -= leftCount + 1;
                node = node.Right!;
            }
        }
    }

    /// <summary>Computes the current displayed rank of a retained occurrence without searching row values.</summary>
    /// <param name="node">An occurrence currently attached to this sequence.</param>
    internal static int GetIndex(TableRowSequenceNode node)
    {
        var index = node.Left?.Count ?? 0;
        while (node.Parent is { } parent)
        {
            if (ReferenceEquals(parent.Right, node))
            {
                index += (parent.Left?.Count ?? 0) + 1;
            }

            node = parent;
        }

        return index;
    }

    /// <summary>Finds the preceding physical occurrence so a complete reverse traversal takes linear time.</summary>
    /// <param name="node">The attached occurrence whose predecessor is required.</param>
    internal static TableRowSequenceNode? GetPrevious(TableRowSequenceNode node)
    {
        if (node.Left is { } left)
        {
            while (left.Right is { } right)
            {
                left = right;
            }

            return left;
        }

        while (node.Parent is { } parent)
        {
            if (ReferenceEquals(parent.Right, node))
            {
                return parent;
            }

            node = parent;
        }

        return null;
    }

    /// <summary>Inserts a new or detached physical occurrence at its displayed destination.</summary>
    /// <param name="index">The zero-based insertion index, including the end of the sequence.</param>
    /// <param name="node">The detached occurrence to attach without replacing its row reference.</param>
    internal void Insert(int index, TableRowSequenceNode node)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Count);
        _root = InsertNode(_root, index, node);
        _root.Parent = null;
        _version++;
    }

    /// <summary>Detaches the exact occurrence while retaining all other occurrence identities.</summary>
    /// <param name="node">The attached occurrence to remove or subsequently move.</param>
    internal void Remove(TableRowSequenceNode node)
    {
        _root = RemoveNode(_root!, GetIndex(node));
        if (_root != null)
        {
            _root.Parent = null;
        }

        _version++;
    }

    /// <summary>Enumerates physical occurrences in displayed order without exposing structural mutation.</summary>
    internal IEnumerable<TableRowSequenceNode> GetNodes()
    {
        return EnumerateNodes(_version);
    }

    /// <summary>Materializes the current displayed references after publication relinquishes this transient sequence.</summary>
    internal List<object?> ToList()
    {
        var items = new List<object?>(Count);
        foreach (var node in GetNodes())
        {
            items.Add(node.Item);
        }

        return items;
    }

    /// <summary>Visits row references with the version captured when the consumer requested an enumerator.</summary>
    /// <param name="version">The expected sequence mutation version.</param>
    private IEnumerable<object?> EnumerateItems(int version)
    {
        foreach (var node in EnumerateNodes(version))
        {
            yield return node.Item;
        }
    }

    /// <summary>Traverses in order with logarithmic auxiliary storage and detects interrupted enumeration.</summary>
    /// <param name="version">The expected sequence mutation version.</param>
    private IEnumerable<TableRowSequenceNode> EnumerateNodes(int version)
    {
        var stack = new Stack<TableRowSequenceNode>();
        var current = _root;
        while (current != null || stack.Count != 0)
        {
            ThrowIfChanged(version);
            while (current != null)
            {
                stack.Push(current);
                current = current.Left;
            }

            current = stack.Pop();
            yield return current;
            ThrowIfChanged(version);
            current = current.Right;
        }

        ThrowIfChanged(version);
    }

    /// <summary>Matches the ordinary list's rejection of structural mutation during enumeration.</summary>
    /// <param name="version">The version retained by the enumerator.</param>
    private void ThrowIfChanged(int version)
    {
        if (version != _version)
        {
            throw new InvalidOperationException("Collection was modified during enumeration.");
        }
    }

    /// <summary>Recursively partitions an existing ordered list into an initially balanced tree.</summary>
    /// <param name="items">The existing displayed row references.</param>
    /// <param name="start">The first list index in this subtree.</param>
    /// <param name="count">The number of occurrences in this subtree.</param>
    /// <param name="parent">The containing occurrence, if any.</param>
    private static TableRowSequenceNode? BuildTree(IReadOnlyList<object?> items, int start, int count,
        TableRowSequenceNode? parent)
    {
        if (count == 0)
        {
            return null;
        }

        var leftCount = count / 2;
        var node = new TableRowSequenceNode(items[start + leftCount]) { Parent = parent };
        node.Left = BuildTree(items, start, leftCount, node);
        node.Right = BuildTree(items, start + leftCount + 1, count - leftCount - 1, node);
        Update(node);
        return node;
    }

    /// <summary>Attaches an occurrence by rank and restores the AVL balance on the insertion path.</summary>
    /// <param name="root">The current subtree root.</param>
    /// <param name="index">The insertion rank relative to this subtree.</param>
    /// <param name="node">The detached occurrence to attach.</param>
    private static TableRowSequenceNode InsertNode(TableRowSequenceNode? root, int index, TableRowSequenceNode node)
    {
        if (root == null)
        {
            return node;
        }

        var leftCount = root.Left?.Count ?? 0;
        if (index <= leftCount)
        {
            root.Left = InsertNode(root.Left, index, node);
            root.Left.Parent = root;
        }
        else
        {
            root.Right = InsertNode(root.Right, index - leftCount - 1, node);
            root.Right.Parent = root;
        }

        return Balance(root);
    }

    /// <summary>Removes the ranked physical node, transplanting a successor instead of swapping row values.</summary>
    /// <param name="root">The nonempty subtree containing the occurrence.</param>
    /// <param name="index">The removal rank relative to this subtree.</param>
    private static TableRowSequenceNode? RemoveNode(TableRowSequenceNode root, int index)
    {
        var leftCount = root.Left?.Count ?? 0;
        if (index < leftCount)
        {
            root.Left = RemoveNode(root.Left!, index);
            if (root.Left != null)
            {
                root.Left.Parent = root;
            }

            return Balance(root);
        }

        if (index > leftCount)
        {
            root.Right = RemoveNode(root.Right!, index - leftCount - 1);
            if (root.Right != null)
            {
                root.Right.Parent = root;
            }

            return Balance(root);
        }

        var left = root.Left;
        var right = root.Right;
        var parent = root.Parent;
        Detach(root);
        if (left == null)
        {
            if (right != null)
            {
                right.Parent = parent;
            }

            return right;
        }

        if (right == null)
        {
            left.Parent = parent;
            return left;
        }

        right = RemoveFirst(right, out var successor);
        successor.Parent = parent;
        successor.Left = left;
        left.Parent = successor;
        successor.Right = right;
        if (right != null)
        {
            right.Parent = successor;
        }

        return Balance(successor);
    }

    /// <summary>Detaches a subtree's first occurrence for a physical successor transplant.</summary>
    /// <param name="root">The nonempty subtree whose first occurrence is required.</param>
    /// <param name="first">The exact detached occurrence.</param>
    private static TableRowSequenceNode? RemoveFirst(TableRowSequenceNode root, out TableRowSequenceNode first)
    {
        if (root.Left == null)
        {
            first = root;
            var right = root.Right;
            if (right != null)
            {
                right.Parent = root.Parent;
            }

            Detach(root);
            return right;
        }

        root.Left = RemoveFirst(root.Left, out first);
        if (root.Left != null)
        {
            root.Left.Parent = root;
        }

        return Balance(root);
    }

    /// <summary>Resets the links and metadata of an occurrence that has left its former position.</summary>
    /// <param name="node">The physical occurrence being detached.</param>
    private static void Detach(TableRowSequenceNode node)
    {
        node.Left = null;
        node.Right = null;
        node.Parent = null;
        node.Height = 1;
        node.Count = 1;
    }

    /// <summary>Recomputes subtree rank and height metadata after a structural change.</summary>
    /// <param name="node">The node whose children already have current metadata.</param>
    private static void Update(TableRowSequenceNode node)
    {
        node.Count = (node.Left?.Count ?? 0) + (node.Right?.Count ?? 0) + 1;
        node.Height = Math.Max(node.Left?.Height ?? 0, node.Right?.Height ?? 0) + 1;
    }

    /// <summary>Restores the AVL height invariant using at most two rotations.</summary>
    /// <param name="node">The subtree root affected by one insertion or removal.</param>
    private static TableRowSequenceNode Balance(TableRowSequenceNode node)
    {
        Update(node);
        var difference = (node.Left?.Height ?? 0) - (node.Right?.Height ?? 0);
        if (difference > 1)
        {
            var left = node.Left!;
            if ((left.Left?.Height ?? 0) < (left.Right?.Height ?? 0))
            {
                node.Left = RotateLeft(left);
            }

            return RotateRight(node);
        }

        if (difference < -1)
        {
            var right = node.Right!;
            if ((right.Right?.Height ?? 0) < (right.Left?.Height ?? 0))
            {
                node.Right = RotateRight(right);
            }

            return RotateLeft(node);
        }

        return node;
    }

    /// <summary>Promotes the following child while preserving occurrence identity and parent links.</summary>
    /// <param name="node">The subtree root with a non-null right child.</param>
    private static TableRowSequenceNode RotateLeft(TableRowSequenceNode node)
    {
        var pivot = node.Right!;
        pivot.Parent = node.Parent;
        node.Right = pivot.Left;
        if (node.Right != null)
        {
            node.Right.Parent = node;
        }

        pivot.Left = node;
        node.Parent = pivot;
        Update(node);
        Update(pivot);
        return pivot;
    }

    /// <summary>Promotes the preceding child while preserving occurrence identity and parent links.</summary>
    /// <param name="node">The subtree root with a non-null left child.</param>
    private static TableRowSequenceNode RotateRight(TableRowSequenceNode node)
    {
        var pivot = node.Left!;
        pivot.Parent = node.Parent;
        node.Left = pivot.Right;
        if (node.Left != null)
        {
            node.Left.Parent = node;
        }

        pivot.Right = node;
        node.Parent = pivot;
        Update(node);
        Update(pivot);
        return pivot;
    }
}
