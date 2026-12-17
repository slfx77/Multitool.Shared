// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests;

/// <summary>The kinds the browse building-block tests distinguish.</summary>
internal enum BrowseTestKind
{
    /// <summary>A folder: traversed by Include subfolders and enterable.</summary>
    Folder,

    /// <summary>An archive entered in place: enterable, never traversed.</summary>
    Archive,

    /// <summary>A file with no activation.</summary>
    File,

    /// <summary>A playable file.</summary>
    Audio
}

/// <summary>A minimal application node: a name, a kind, a parent and ordered children.</summary>
internal sealed class BrowseTestNode
{
    private readonly List<BrowseTestNode> _children = [];

    /// <summary>Creates a detached node; <see cref="Add" /> attaches children.</summary>
    /// <param name="name">The display name.</param>
    /// <param name="kind">The kind.</param>
    internal BrowseTestNode(string name, BrowseTestKind kind)
    {
        Name = name;
        Kind = kind;
    }

    /// <summary>The display name, one path segment.</summary>
    internal string Name { get; }

    /// <summary>The node's kind.</summary>
    internal BrowseTestKind Kind { get; }

    /// <summary>The parent, or null for a tree's top.</summary>
    internal BrowseTestNode? Parent { get; private set; }

    /// <summary>The children in display order.</summary>
    internal IReadOnlyList<BrowseTestNode> Children => _children;

    /// <summary>Whether the node is a folder.</summary>
    internal bool IsFolder => Kind == BrowseTestKind.Folder;

    /// <summary>Whether the node can be entered.</summary>
    internal bool IsEnterable => Kind is BrowseTestKind.Folder or BrowseTestKind.Archive;

    /// <summary>Whether the node plays on activation.</summary>
    internal bool IsPlayable => Kind == BrowseTestKind.Audio;

    /// <summary>
    ///     The sample tree: TestData { Archives { Wad { CD.WAD { levels { a.bsp }, readme.txt }, CD.HED }, test.pkr },
    ///     Psx { Ps1 { bits.psx, ring.psx } }, empty { }, top.txt, theme.wav }.
    /// </summary>
    /// <returns>The root.</returns>
    internal static BrowseTestNode Sample()
    {
        var root = new BrowseTestNode("TestData", BrowseTestKind.Folder);
        var archives = root.Add("Archives", BrowseTestKind.Folder);
        var wad = archives.Add("Wad", BrowseTestKind.Folder);
        var cd = wad.Add("CD.WAD", BrowseTestKind.Archive);
        cd.Add("levels", BrowseTestKind.Folder).Add("a.bsp", BrowseTestKind.File);
        cd.Add("readme.txt", BrowseTestKind.File);
        wad.Add("CD.HED", BrowseTestKind.File);
        archives.Add("test.pkr", BrowseTestKind.Archive);
        var psx = root.Add("Psx", BrowseTestKind.Folder);
        var ps1 = psx.Add("Ps1", BrowseTestKind.Folder);
        ps1.Add("bits.psx", BrowseTestKind.File);
        ps1.Add("ring.psx", BrowseTestKind.File);
        root.Add("empty", BrowseTestKind.Folder);
        root.Add("top.txt", BrowseTestKind.File);
        root.Add("theme.wav", BrowseTestKind.Audio);
        return root;
    }

    /// <summary>Appends a child.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="kind">Its kind.</param>
    /// <returns>The child.</returns>
    internal BrowseTestNode Add(string name, BrowseTestKind kind)
    {
        var child = new BrowseTestNode(name, kind) { Parent = this };
        _children.Add(child);
        return child;
    }

    /// <summary>Finds a descendant by a "/"-separated path below this node.</summary>
    /// <param name="path">Names below this node, such as "Archives/Wad".</param>
    /// <returns>The node.</returns>
    internal BrowseTestNode Find(string path)
    {
        var node = this;
        foreach (var name in path.Split('/'))
        {
            node = node._children.Single(child => child.Name == name);
        }

        return node;
    }

    /// <summary>This node and every descendant, depth first.</summary>
    /// <returns>All nodes of the subtree.</returns>
    internal IEnumerable<BrowseTestNode> Subtree()
    {
        yield return this;
        foreach (var child in _children)
        {
            foreach (var node in child.Subtree())
            {
                yield return node;
            }
        }
    }

    /// <inheritdoc />
    public override string ToString() => Name;
}
