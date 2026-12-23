// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.WinUI.HostTests.Browsing;

/// <summary>An invented tree of one open root and forty tables, each with one scene, that a search filters.</summary>
internal sealed class FilteredTree : IBrowserTreeSource<FilteredTree.Node>
{
    internal FilteredTree()
    {
        for (var index = 0; index < 40; index++)
        {
            var table = new Node(index < 3 ? $"red {index}" : $"blue {index}", Root);
            table.Children.Add(new Node("scene", table));
            Root.Children.Add(table);
        }
    }

    /// <summary>The search text; empty lists everything. A table matches by its name.</summary>
    internal string Search { get; set; } = "";

    /// <inheritdoc />
    public Node Root { get; } = new("root", null);

    /// <inheritdoc />
    public bool StartsExpanded => true;

    /// <inheritdoc />
    public string SourceLabel => "";

    /// <inheritdoc />
    public int FileCount => 0;

    /// <inheritdoc />
    public int ShownFileCount => 0;

    /// <inheritdoc />
    public AssetCheckSelection<Node>? Checks => null;

    /// <inheritdoc />
    public Node? ListedLevel => null;

    /// <inheritdoc />
    public bool Contains(Node node) => true;

    /// <inheritdoc />
    public IReadOnlyList<Node> Children(Node node) =>
        node == Root ? node.Children.Where(table => table.Name.Contains(Search, StringComparison.Ordinal)).ToArray() : node.Children;

    /// <inheritdoc />
    public bool HasChildren(Node node) => Children(node).Count > 0;

    /// <inheritdoc />
    public Node? Parent(Node node) => node.Parent;

    /// <inheritdoc />
    public string Name(Node node) => node.Name;

    /// <inheritdoc />
    public bool IsLevel(Node node) => true;

    /// <inheritdoc />
    public bool CanCheck(Node node) => false;

    /// <inheritdoc />
    public bool CanOpen(Node node) => false;

    /// <summary>One node of the tree.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="parent">Its parent, or null for the root.</param>
    internal sealed class Node(string name, Node? parent)
    {
        internal string Name { get; } = name;

        internal Node? Parent { get; } = parent;

        internal List<Node> Children { get; } = [];
    }
}
