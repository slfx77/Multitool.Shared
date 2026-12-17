// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Picture reuse as the NMT Files browser relies on it (review item C5): Files keeps one loader per tree and one
///     tile per node, keyed by the node object itself. A tile scrolled away and back, and a new tile of the same node,
///     are served from memory without a second decode; another node that only looks the same is its own picture.
/// </summary>
/// <remarks>Needs the loader's in-memory artwork cache (step 4); before it, every revisit decodes again.</remarks>
public sealed class ThumbnailRevisitTests
{
    /// <summary>The same node object is decoded once, however often its tile is recycled and requested again.</summary>
    [Fact]
    public async Task RevisitedNodeIsServedFromMemory()
    {
        var token = TestContext.Current.CancellationToken;
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<Node>(dispatcher, 64, 1, 16, 1024 * 1024);
        loader.BeginContentSession(static (node, _, _) =>
        {
            node.CountDecode();
            return new ThumbnailContent(new DecodedImage(8, 8, new byte[8 * 8 * 4]));
        }, token);
        var shirt = new Node("shirt.psx");
        var lookalike = new Node("shirt.psx");

        var tile = Tile(shirt);
        loader.Request(tile);
        await dispatcher.DispatchNextAsync(token);
        Assert.NotNull(tile.Thumbnail);

        // Scrolled away: the gallery releases the bitmap; scrolled back: the same tile asks again.
        tile.IsRealized = false;
        Assert.Null(tile.Thumbnail);
        tile.IsRealized = true;
        loader.Request(tile);
        await dispatcher.DispatchNextAsync(token);
        Assert.NotNull(tile.Thumbnail);

        // A new tile of the same node, as after the tree is listed again, is served from memory too.
        var again = Tile(shirt);
        loader.Request(again);
        await dispatcher.DispatchNextAsync(token);
        Assert.NotNull(again.Thumbnail);
        Assert.Equal(1, shirt.Decodes);

        // A node of another occurrence with the same name is not mistaken for the first.
        var other = Tile(lookalike);
        loader.Request(other);
        await dispatcher.DispatchNextAsync(token);
        Assert.NotNull(other.Thumbnail);
        Assert.Equal(1, lookalike.Decodes);
        Assert.Equal(2, loader.CacheStatistics.Hits);
    }

    /// <summary>A realized tile for a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>A visible tile with no request yet.</returns>
    private static NodeTile Tile(Node node) => new() { Reference = node, DisplayName = node.Name, IsRealized = true };

    /// <summary>A browse node: a reference type without value equality, as the Files nodes are.</summary>
    /// <param name="name">The node's name.</param>
    private sealed class Node(string name)
    {
        private int _decodes;

        /// <summary>The node's name, the same for two occurrences of one file name.</summary>
        public string Name { get; } = name;

        /// <summary>How often the producer drew this node.</summary>
        public int Decodes => Volatile.Read(ref _decodes);

        /// <summary>Counts one drawing, on the loader's worker.</summary>
        public void CountDecode() => Interlocked.Increment(ref _decodes);
    }

    /// <summary>A tile of a node, with the labels the gallery needs.</summary>
    private sealed class NodeTile : ThumbnailItem<Node>
    {
        /// <inheritdoc />
        public override string Caption => "texture";

        /// <inheritdoc />
        public override string Badge => string.Empty;
    }
}
