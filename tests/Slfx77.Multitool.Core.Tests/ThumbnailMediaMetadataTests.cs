using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises inspected metadata through the actual shared worker, cache and tile lifecycle.</summary>
public sealed class ThumbnailMediaMetadataTests
{
    /// <summary>Unknown duration is distinct from zero, and contradictory dimensions fail at the contract boundary.</summary>
    [Fact]
    public void MetadataPreservesUnknownValuesAndRejectsContradictions()
    {
        var metadata = new MediaFileMetadata(null, 1, 0);
        Assert.Null(metadata.Duration);
        Assert.Null(metadata.VideoWidth);
        Assert.Equal(TimeSpan.Zero, new MediaFileMetadata(TimeSpan.Zero, 0, 1).Duration);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MediaFileMetadata(TimeSpan.FromTicks(-1), 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MediaFileMetadata(null, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MediaFileMetadata(null, 0, -1));
        Assert.Throws<ArgumentException>(() => new MediaFileMetadata(null, 0, 0, 10, 10));
        Assert.Throws<ArgumentException>(() => new MediaFileMetadata(null, 0, 1, 10));
        Assert.Throws<ArgumentException>(() => new MediaFileMetadata(null, 0, 1, 0, 10));
    }

    /// <summary>Audio metadata without artwork survives recycling and cache pressure without showing a broken image.</summary>
    [Fact]
    public async Task MetadataOnlyResultUsesFallbackAndSurvivesRecycling()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        var metadata = new MediaFileMetadata(TimeSpan.FromSeconds(12), 1, 0);
        var content = new ThumbnailContent(null, mediaMetadata: metadata);
        Assert.Same(metadata, content.MediaMetadata);
        Assert.True(content.EstimatedCacheBytes >= 64);
        loader.BeginContentSession((_, _, _) => content, TestContext.Current.CancellationToken);
        var item = new ThumbnailCacheTestItem { Reference = 1, DisplayName = "audio", IsRealized = true };
        var changed = new List<string?>();
        item.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Same(metadata, item.MediaMetadata);
        Assert.Null(item.Thumbnail);
        Assert.Equal(item.NoArtworkGlyph, item.PlaceholderGlyph);
        Assert.Contains(nameof(item.Caption), changed);
        Assert.Contains(nameof(item.PresentationMetadata), changed);
        item.IsRealized = false;
        item.Reset();
        item.RefreshMetadata();
        loader.TrimCacheToBytes(0);
        Assert.Same(metadata, item.MediaMetadata);
        item.IsRealized = true;
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Same(metadata, item.MediaMetadata);
    }

    /// <summary>Source replacement clears retained labels and rejects metadata queued by an obsolete generation.</summary>
    [Fact]
    public async Task SourceReplacementRejectsQueuedMetadata()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        var old = new MediaFileMetadata(TimeSpan.FromSeconds(12), 1, 0);
        loader.BeginContentSession((_, _, _) => new ThumbnailContent(null, mediaMetadata: old),
            TestContext.Current.CancellationToken);
        var item = new ThumbnailCacheTestItem { Reference = 1, DisplayName = "same", IsRealized = true };
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        loader.Request(item);
        await dispatcher.WaitForPendingAsync(TestContext.Current.CancellationToken);
        var next = new MediaFileMetadata(TimeSpan.FromSeconds(2), 0, 1, 32, 16);
        loader.BeginContentSession((_, _, _) => new ThumbnailContent(null, mediaMetadata: next),
            TestContext.Current.CancellationToken);
        loader.Request(item);
        Assert.Null(item.MediaMetadata);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Null(item.MediaMetadata);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Same(next, item.MediaMetadata);
    }
}
