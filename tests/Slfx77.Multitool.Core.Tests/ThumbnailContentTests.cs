using System.Globalization;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies thumbnail diagnostics remain bounded, immutable, language-independent cached payloads.</summary>
public sealed class ThumbnailContentTests
{
    /// <summary>Legacy image-only results retain the exact pixel-byte budget, including a null negative result.</summary>
    [Fact]
    public void ImageOnlyCacheAccountingRemainsUnchanged()
    {
        var image = new DecodedImage(2, 1, new byte[8]);
        var content = new ThumbnailContent(image);
        Assert.Same(image, content.Image);
        Assert.Empty(content.Diagnostics);
        Assert.Equal(8, content.EstimatedCacheBytes);
        var negative = new ThumbnailContent(null);
        Assert.Null(negative.Image);
        Assert.Empty(negative.Diagnostics);
        Assert.Equal(0, negative.EstimatedCacheBytes);
        var cache = new BoundedLruCache<int, ThumbnailContent?>(10, 9, value => value?.EstimatedCacheBytes ?? 1);
        Assert.True(cache.Set(1, content));
        Assert.True(cache.Set(2, negative));
        Assert.Equal(9, cache.Statistics.Bytes);
    }

    /// <summary>Caller list mutation cannot change the warning sequence, including a diagnostic-only failure result.</summary>
    [Fact]
    public void DiagnosticsAreImmutableAndSurviveCachedNegativeArtwork()
    {
        var first = DocumentText.Raw("Missing companion texture: scene/light.png");
        var messages = new List<DocumentText> { first };
        var content = new ThumbnailContent(null, messages);
        messages.Clear();
        messages.Add(DocumentText.Raw("replacement"));
        Assert.Null(content.Image);
        Assert.Same(first, Assert.Single(content.Diagnostics));
        var exposed = Assert.IsAssignableFrom<IList<DocumentText>>(content.Diagnostics);
        Assert.Throws<NotSupportedException>(() => exposed[0] = messages[0]);

        var cache = new BoundedLruCache<int, ThumbnailContent?>(4, content.EstimatedCacheBytes,
            value => value?.EstimatedCacheBytes ?? 1);
        Assert.True(cache.Set(1, content));
        Assert.True(cache.TryGet(1, out var cached));
        Assert.Same(content, cached);
        Assert.Same(first, Assert.Single(cached!.Diagnostics));
        cache.Set(2, new ThumbnailContent(null));
        Assert.False(cache.Contains(1));
    }

    /// <summary>Cached resource expressions resolve against the current catalog without rerunning image production.</summary>
    [Fact]
    public void CachedMessagesRemainLiveLocalized()
    {
        var content = new ThumbnailContent(null,
            [DocumentText.Resource("warning", DocumentText.Raw("raw{texture}.png")), DocumentText.Raw("source-only")]);
        var catalogs = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string> { ["warning"] = "Missing texture: {0}" },
            ["fr-FR"] = new Dictionary<string, string> { ["warning"] = "Texture manquante : {0}" }
        };
        var english = new StringCatalog(catalogs, CultureInfo.GetCultureInfo("en-US"));
        var french = new StringCatalog(catalogs, CultureInfo.GetCultureInfo("fr-FR"));
        Assert.Equal("Missing texture: raw{texture}.png", content.Diagnostics[0].Resolve(english));
        Assert.Equal("Texture manquante : raw{texture}.png", content.Diagnostics[0].Resolve(french));
        Assert.Equal("source-only", content.Diagnostics[1].Resolve(french));
        Assert.Equal("Missing texture: raw{texture}.png", content.Diagnostics[0].Resolve(english));
    }

    /// <summary>Count admission includes the full scene diagnostic count and rejects additional items without truncation.</summary>
    [Fact]
    public void MessageCountIsInclusiveAndBounded()
    {
        var message = DocumentText.Raw("");
        var admitted = new ThumbnailContent(null, Enumerable.Repeat(message, ThumbnailContent.MaximumDiagnostics));
        Assert.Equal(ThumbnailContent.MaximumDiagnostics, admitted.Diagnostics.Count);
        Assert.Throws<ArgumentException>(() => new ThumbnailContent(null,
            Enumerable.Repeat(message, ThumbnailContent.MaximumDiagnostics + 1)));
        Assert.Throws<ArgumentException>(() => new ThumbnailContent(null, [null!]));
    }

    /// <summary>Aggregate retained text includes raw values, nested keys, string arguments and repeated references.</summary>
    [Fact]
    public void CharacterAdmissionCountsTheWholeExpression()
    {
        var leaf = DocumentText.Raw("raw");
        var nested = DocumentText.Resource("key", "value", leaf, leaf, 1234);
        Assert.Equal(14, nested.RetainedCharacterCount);
        Assert.Equal(3, nested.TextNodeCount);
        var exact = new ThumbnailContent(null,
            [DocumentText.Raw(new string('x', ThumbnailContent.MaximumDiagnosticCharacters - 14)), nested]);
        Assert.Equal(2, exact.Diagnostics.Count);
        Assert.Throws<ArgumentException>(() => new ThumbnailContent(null,
            [DocumentText.Raw(new string('x', ThumbnailContent.MaximumDiagnosticCharacters - 13)), nested]));
    }

    /// <summary>Many individually valid expressions cannot exceed the aggregate node and cache-memory bounds.</summary>
    [Fact]
    public void NodeAdmissionCountsRepeatedNestedExpressions()
    {
        var wide = DocumentText.Resource("x", Enumerable.Repeat<object?>(DocumentText.Raw(""), 64).ToArray());
        Assert.Equal(65, wide.TextNodeCount);
        var admitted = new ThumbnailContent(null, Enumerable.Repeat(wide, 63));
        Assert.Equal(63, admitted.Diagnostics.Count);
        Assert.True(admitted.EstimatedCacheBytes > 2 * admitted.Diagnostics.Count);
        Assert.Throws<ArgumentException>(() => new ThumbnailContent(null, Enumerable.Repeat(wide, 64)));
    }
}
