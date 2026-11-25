using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises a producer's deliberate decline through the actual worker, cache and tile, distinct from a failure.</summary>
public sealed class ThumbnailDeclinedTests
{
    /// <summary>The existing AWT marker a failed request shows.</summary>
    private const string FailureMarker = "";

    /// <summary>A movie producer's raw reason for declining a poster.</summary>
    private const string CeilingReason =
        "No poster frame: thumbnails decode movies of up to 64 MiB, and this one is larger.";

    /// <summary>A declined result shows the adapter's declined glyph and exposes its reason, never the failure marker.</summary>
    [Fact]
    public async Task DeclinedResultShowsTheAdapterGlyphAndReasonInsteadOfTheFailureMarker()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        var metadata = new MediaFileMetadata(TimeSpan.FromSeconds(90), 1, 1, 640, 480);
        loader.BeginContentSession((_, _, _) => ThumbnailContent.Declined(DocumentText.Raw(CeilingReason),
            mediaMetadata: metadata), TestContext.Current.CancellationToken);
        var item = new ThumbnailDeclinedTestItem { Reference = 1, DisplayName = "INTRO.BIK", IsRealized = true };
        var changed = new List<string?>();
        item.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.Null(item.Thumbnail);
        Assert.Equal(Visibility.Visible, item.PlaceholderVisibility);
        Assert.True(item.IsDeclined);
        Assert.Equal(ThumbnailDeclinedTestItem.FilmGlyph, item.PlaceholderGlyph);
        Assert.NotEqual(item.NoArtworkGlyph, item.PlaceholderGlyph);
        Assert.Equal(CeilingReason, item.DeclineReason);
        Assert.Equal(string.Join(Environment.NewLine, "INTRO.BIK", "movie", CeilingReason), item.PresentationMetadata);
        Assert.Same(metadata, item.MediaMetadata);
        Assert.Contains(nameof(ThumbnailTile.PlaceholderGlyph), changed);
        Assert.Contains(nameof(ThumbnailTile.IsDeclined), changed);
        Assert.Contains(nameof(ThumbnailTile.DeclineReason), changed);
        Assert.Contains(nameof(ThumbnailTile.PresentationMetadata), changed);
    }

    /// <summary>An adapter that chooses no declined glyph shows its own no-artwork marker, not the failure marker.</summary>
    [Fact]
    public async Task DefaultDeclinedGlyphIsTheNoArtworkMarker()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, _) => ThumbnailContent.Declined(DocumentText.Raw(CeilingReason)),
            TestContext.Current.CancellationToken);
        var item = Item(1);

        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.True(item.IsDeclined);
        Assert.Equal("", item.DeclinedGlyph);
        Assert.Equal(item.NoArtworkGlyph, item.PlaceholderGlyph);
        Assert.NotEqual(FailureMarker, item.PlaceholderGlyph);
    }

    /// <summary>
    ///     A decline is retained for its source as a failure is: recycling keeps it, realizing the tile again is served
    ///     from the cache without a second decode, and only a source refresh clears it and decodes again.
    /// </summary>
    [Fact]
    public async Task DeclinedResultIsKeptLikeAFailureUntilTheSourceRefreshes()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        var declined = ThumbnailContent.Declined(DocumentText.Raw(CeilingReason));
        var decodes = 0;
        loader.BeginContentSession((_, _, _) =>
        {
            Interlocked.Increment(ref decodes);
            return declined;
        }, TestContext.Current.CancellationToken);
        var item = new ThumbnailDeclinedTestItem { Reference = 1, DisplayName = "INTRO.BIK", IsRealized = true };
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        item.IsRealized = false;
        Assert.True(item.IsDeclined);
        Assert.Equal(ThumbnailDeclinedTestItem.FilmGlyph, item.PlaceholderGlyph);
        item.IsRealized = true;
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.True(item.IsDeclined);
        Assert.Equal(CeilingReason, item.DeclineReason);
        Assert.Equal(1, Volatile.Read(ref decodes));
        Assert.Equal(new CacheStatistics(1, declined.EstimatedCacheBytes, 1, 1, 0), loader.CacheStatistics);

        loader.BeginContentSession((_, _, _) =>
        {
            Interlocked.Increment(ref decodes);
            return new ThumbnailContent(new DecodedImage(1, 1, new byte[4]));
        }, TestContext.Current.CancellationToken);
        loader.Request(item);
        Assert.False(item.IsDeclined);
        Assert.Equal(string.Empty, item.DeclineReason);
        Assert.True(item.IsWaiting);
        Assert.Equal(item.WaitingGlyph, item.PlaceholderGlyph);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(item.Thumbnail);
        Assert.False(item.IsDeclined);
        Assert.Equal(2, Volatile.Read(ref decodes));
    }

    /// <summary>A negative result and a diagnostic-only result keep the existing failure marker and expose no decline.</summary>
    [Fact]
    public async Task FailedResultsStillShowTheFailureMarker()
    {
        const string noPreview = "No preview is available for this asset.";
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((reference, _, _) => reference == 1
                ? null
                : new ThumbnailContent(null, [DocumentText.Raw(noPreview)]),
            TestContext.Current.CancellationToken);
        var negative = Item(1);
        var diagnosed = Item(2);

        loader.Request(negative);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        loader.Request(diagnosed);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        foreach (var item in new[] { negative, diagnosed })
        {
            Assert.Null(item.Thumbnail);
            Assert.False(item.IsDeclined);
            Assert.Equal(string.Empty, item.DeclineReason);
            Assert.Equal(FailureMarker, item.PlaceholderGlyph);
        }

        Assert.Equal(negative.Metadata, negative.PresentationMetadata);
        Assert.Equal(string.Join(Environment.NewLine, diagnosed.Metadata, noPreview), diagnosed.PresentationMetadata);
    }

    /// <summary>The cached reason resolves in the tile's current language, and a language refresh notifies its bindings.</summary>
    [Fact]
    public async Task DeclineReasonFollowsTheDisplayLanguage()
    {
        var catalogs = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string> { ["declined"] = "Not drawn above {0} MiB" },
            ["fr-FR"] = new Dictionary<string, string> { ["declined"] = "Pas d'image au-dela de {0} Mio" }
        };
        var english = new StringCatalog(catalogs, CultureInfo.GetCultureInfo("en-US"));
        var french = new StringCatalog(catalogs, CultureInfo.GetCultureInfo("fr-FR"));
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, _) => ThumbnailContent.Declined(DocumentText.Resource("declined", 64)),
            TestContext.Current.CancellationToken);
        var item = Item(1);
        item.RefreshMetadata(english);
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Not drawn above 64 MiB", item.DeclineReason);

        var changed = new List<string?>();
        item.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        item.RefreshMetadata(french);

        Assert.Equal("Pas d'image au-dela de 64 Mio", item.DeclineReason);
        Assert.EndsWith(Environment.NewLine + "Pas d'image au-dela de 64 Mio", item.PresentationMetadata,
            StringComparison.Ordinal);
        Assert.Contains(nameof(ThumbnailTile.DeclineReason), changed);
        Assert.Contains(nameof(ThumbnailTile.PresentationMetadata), changed);
    }

    /// <summary>A decline is admitted and charged exactly as the same message carried as a diagnostic, within the same bounds.</summary>
    [Fact]
    public void DeclinedContentIsBoundedAndChargedLikeADiagnostic()
    {
        var reason = DocumentText.Resource("declined", DocumentText.Raw("INTRO.BIK"), 64);
        var metadata = new MediaFileMetadata(TimeSpan.FromSeconds(2), 0, 1, 2, 1);

        var declined = ThumbnailContent.Declined(reason, mediaMetadata: metadata);

        Assert.Null(declined.Image);
        Assert.Same(reason, declined.DeclineReason);
        Assert.Empty(declined.Diagnostics);
        Assert.Same(metadata, declined.MediaMetadata);
        var diagnosed = new ThumbnailContent(null, [reason], metadata);
        Assert.Null(diagnosed.DeclineReason);
        Assert.Equal(diagnosed.EstimatedCacheBytes, declined.EstimatedCacheBytes);
        Assert.Throws<ArgumentNullException>(() => ThumbnailContent.Declined(null!));

        var full = DocumentText.Raw(new string('x', ThumbnailContent.MaximumDiagnosticCharacters));
        Assert.Same(full, ThumbnailContent.Declined(full).DeclineReason);
        Assert.Throws<ArgumentException>(() => ThumbnailContent.Declined(full, [DocumentText.Raw("y")]));
        Assert.Throws<ArgumentException>(() => ThumbnailContent.Declined(
            DocumentText.Raw(new string('x', ThumbnailContent.MaximumDiagnosticCharacters + 1))));
    }

    /// <summary>Creates a fresh realized tile whose adapter chooses no declined glyph.</summary>
    /// <param name="reference">The test decoder's source identity.</param>
    /// <returns>A visible tile with no pending request or existing bitmap.</returns>
    private static ThumbnailCacheTestItem Item(int reference)
    {
        return new ThumbnailCacheTestItem
        {
            Reference = reference, DisplayName = reference.ToString(CultureInfo.InvariantCulture), IsRealized = true
        };
    }
}
