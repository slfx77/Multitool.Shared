// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Collections.Specialized;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the lazy items source lifted from BMT's asset gallery: tiles are made only when a row is read.</summary>
public sealed class LazyTileCollectionTests
{
    /// <summary>Publishing a large order makes no tile; reading a row makes exactly that row's tile, once.</summary>
    [Fact]
    public void PublishMakesNoTileAndTheIndexerMakesOne()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        var order = Nodes(50_000);
        Assert.True(items.Publish(order));
        Assert.Equal(50_000, items.Count);
        Assert.Equal(0, cache.Made);
        var tile = items[49_999];
        Assert.Same(order[49_999], tile.Node);
        Assert.Same(tile, items[49_999]);
        Assert.Equal(1, cache.Made);
    }

    /// <summary>One publication raises Count, the indexer and one Reset; the same references raise nothing.</summary>
    [Fact]
    public void PublishRaisesOneResetAndNothingForTheSameOrder()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        List<string> raised = [];
        items.PropertyChanged += (_, args) => raised.Add(args.PropertyName ?? string.Empty);
        items.CollectionChanged += (_, args) => raised.Add(args.Action.ToString());
        var order = Nodes(3);
        string[] first = ["Count", "Item[]", nameof(NotifyCollectionChangedAction.Reset)];
        string[] reordered = ["Item[]", nameof(NotifyCollectionChangedAction.Reset)];
        Assert.True(items.Publish(order));
        Assert.Equal(first, raised.ToArray());
        raised.Clear();
        Assert.False(items.Publish([.. order]));
        Assert.Empty(raised);
        Assert.True(items.Publish([order[2], order[1], order[0]]));
        Assert.Equal(reordered, raised.ToArray());
    }

    /// <summary>Membership makes nothing: a made tile is found at its row, a node without a tile is not a member.</summary>
    [Fact]
    public void IndexOfMakesNothing()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        var order = Nodes(100);
        items.Publish(order);
        var tile = items[40];
        Assert.Equal(40, items.IndexOf(tile));
        Assert.Equal(0, items.OrderScans);
        Assert.True(((IList)items).Contains(tile));
        Assert.Equal(-1, items.IndexOf(new Tile(order[41])));
        Assert.Equal(-1, ((IList)items).IndexOf("not a tile"));
        Assert.Equal(1, cache.Made);
    }

    /// <summary>A tile of an earlier order is found at its node's new row, and not at all when the node left.</summary>
    [Fact]
    public void IndexOfFollowsANodeIntoTheNextOrder()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        var order = Nodes(10);
        items.Publish(order);
        var tile = items[7];
        items.Publish([order[9], order[7]]);
        Assert.Equal(1, items.IndexOf(tile));
        Assert.Equal(1, items.OrderScans);
        Assert.Equal(1, items.IndexOf(tile));
        Assert.Equal(1, items.OrderScans);
        items.Publish([order[9]]);
        Assert.Equal(-1, items.IndexOf(tile));
    }

    /// <summary>Rows are found by node reference without making a tile, also for nodes that compare equal.</summary>
    [Fact]
    public void RowOfAndNodeAtReadTheOrderOnly()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        Node[] order = [new("same"), new("same"), new("other")];
        items.Publish(order);
        Assert.Equal(1, items.RowOf(order[1]));
        Assert.Equal(-1, items.RowOf(new Node("same")));
        Assert.Same(order[2], items.NodeAt(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => items.NodeAt(3));
        Assert.Equal(0, cache.Made);
    }

    /// <summary>Enumerating is complete, makes every tile once and is counted.</summary>
    [Fact]
    public void EnumerationMakesEveryTileOnce()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        var order = Nodes(5);
        items.Publish(order);
        var first = items[0];
        List<Tile> seen = [];
        foreach (var tile in items)
        {
            seen.Add(tile);
        }

        Assert.Equal(order, seen.Select(static tile => tile.Node).ToArray());
        Assert.Same(first, seen[0]);
        Assert.Equal(5, cache.Made);
        Assert.Equal(1, items.Enumerations);
    }

    /// <summary>A publication during an enumeration stops it, so an old order's node is not made afterwards.</summary>
    [Fact]
    public void PublicationDuringEnumerationThrows()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        items.Publish(Nodes(3));
        using var enumerator = items.GetEnumerator();
        Assert.True(enumerator.MoveNext());
        items.Publish(Nodes(2));
        Assert.Throws<InvalidOperationException>(() => enumerator.MoveNext());
        Assert.Equal(1, cache.Made);
    }

    /// <summary>The order is published, never edited: every mutator and CopyTo refuse.</summary>
    [Fact]
    public void MutatorsRefuse()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        var order = Nodes(2);
        items.Publish(order);
        IList<Tile> typed = items;
        IList untyped = items;
        var tile = new Tile(order[0]);
        Assert.True(items.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => typed.Add(tile));
        Assert.Throws<NotSupportedException>(() => typed.Insert(0, tile));
        Assert.Throws<NotSupportedException>(() => typed.RemoveAt(0));
        Assert.Throws<NotSupportedException>(() => typed.Clear());
        Assert.Throws<NotSupportedException>(() => typed[0] = tile);
        Assert.Throws<NotSupportedException>(() => typed.CopyTo(new Tile[2], 0));
        Assert.Throws<NotSupportedException>(() => untyped.Remove(tile));
        Assert.Throws<NotSupportedException>(() => untyped.CopyTo(new object[2], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => items[2]);
        Assert.Equal(0, cache.Made);
    }

    /// <summary>The collection belongs to the thread that created it.</summary>
    [Fact]
    public void AnotherThreadIsRefused()
    {
        var cache = new TileCache();
        var items = cache.CreateCollection();
        var order = Nodes(1);
        items.Publish(order);
        var refused = 0;
        // A thread of its own always differs from the creating thread; a pool thread might be the same one.
        var other = new Thread(() =>
        {
            refused += Refuses(() => _ = items[0]);
            refused += Refuses(() => items.Publish([]));
            refused += Refuses(() => items.RowOf(order[0]));
            refused += Refuses(() => items.IndexOf(new Tile(order[0])));
        });
        other.Start();
        other.Join();
        Assert.Equal(4, refused);
        Assert.Equal(0, cache.Made);
        Assert.Equal(1, items.Count);
    }

    /// <summary>Runs a call that must be refused for its thread.</summary>
    /// <param name="call">The call.</param>
    /// <returns>1 when the call threw <see cref="InvalidOperationException" />, else 0.</returns>
    private static int Refuses(Action call)
    {
        try
        {
            call();
            return 0;
        }
        catch (InvalidOperationException)
        {
            return 1;
        }
    }

    /// <summary>Distinct nodes named by their row.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The nodes.</returns>
    private static Node[] Nodes(int count)
    {
        var nodes = new Node[count];
        for (var index = 0; index < count; index++)
        {
            nodes[index] = new Node(index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return nodes;
    }

    /// <summary>A node with value equality, so a lookup that compared by Equals would be caught.</summary>
    /// <param name="Name">The display name.</param>
    private sealed record Node(string Name);

    /// <summary>A tile of one node.</summary>
    /// <param name="node">The node shown.</param>
    private sealed class Tile(Node node)
    {
        /// <summary>The node shown.</summary>
        internal Node Node { get; } = node;
    }

    /// <summary>The caller's cache: one tile per node reference, counted when made.</summary>
    private sealed class TileCache
    {
        private readonly Dictionary<Node, Tile> _tiles = new(ReferenceEqualityComparer.Instance);

        /// <summary>How many tiles were made.</summary>
        internal int Made { get; private set; }

        /// <summary>A collection over this cache.</summary>
        /// <returns>An empty collection owned by the calling thread.</returns>
        internal LazyTileCollection<Node, Tile> CreateCollection() =>
            new(GetOrMake, node => _tiles.GetValueOrDefault(node), static tile => tile.Node);

        /// <summary>The node's tile, made on first use.</summary>
        /// <param name="node">A listed node.</param>
        /// <returns>The node's one tile.</returns>
        private Tile GetOrMake(Node node)
        {
            if (!_tiles.TryGetValue(node, out var tile))
            {
                tile = new Tile(node);
                _tiles.Add(node, tile);
                Made++;
            }

            return tile;
        }
    }
}
