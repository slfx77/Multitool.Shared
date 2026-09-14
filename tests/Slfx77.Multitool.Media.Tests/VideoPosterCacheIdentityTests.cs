using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Protects the legacy cache domain while distinguishing exact opaque source occurrences.</summary>
public sealed class VideoPosterCacheIdentityTests
{
    /// <summary>The independently serialized 192-byte legacy fixture retains its exact pre-occurrence digest.</summary>
    [Fact]
    public void NullOccurrencePreservesLegacyGoldenKey()
    {
        var content = Enumerable.Range(0, 32).Select(static value => (byte)value).ToArray();
        var policy = new VideoPosterCachePolicy("golden-key-v1", "golden-decoder-v1", "flag=1", "golden-poster-v1");
        var legacy = VideoPosterCacheIdentity.Create(new AssetReference("source", "dir/example.media"),
            "example.media", content, 64, 32, policy, TestContext.Current.CancellationToken);
        var explicitNull = VideoPosterCacheIdentity.Create(new AssetReference("source", "dir/example.media", null),
            "example.media", content, 64, 32, policy, TestContext.Current.CancellationToken);
        Assert.Equal("4047eb49f58610c029061526fe275f1056466e25e465a2b03d11a74a2627fca7", legacy.Digest);
        Assert.Equal(legacy, explicitNull);
    }

    /// <summary>Identical names and payloads at different source occurrences never reuse the same persisted poster.</summary>
    [Fact]
    public void OccurrencesAreFramedSeparatelyFromOtherIdentityFields()
    {
        var policy = new VideoPosterCachePolicy("key-v1", "decoder-v1", "options-v1");
        AssetReference[] references =
        [
            new("source", "item.media"),
            new("source", "item.media", "entry:1"),
            new("source", "item.media", "entry:2"),
            new("sourceentry:1", "item.media"),
            new("source", "item.mediaentry:1")
        ];
        var keys = references.Select(reference => VideoPosterCacheIdentity.Create(reference, "item.media",
            new byte[32], 8, 8, policy, TestContext.Current.CancellationToken)).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.Equal(keys[1], VideoPosterCacheIdentity.Create(new AssetReference("source", "item.media", "entry:1"),
            "item.media", new byte[32], 8, 8, policy, TestContext.Current.CancellationToken));
    }

    /// <summary>Occurrence tokens remain exact UTF-16 identities rather than normalized text or UTF-8 replacement values.</summary>
    [Fact]
    public void OpaqueTokenCaseNormalizationAndSurrogatesRemainDistinct()
    {
        string[] tokens = ["Entry", "entry", "\u00E9", "e\u0301", "\uD800", "\uD801", "\uFFFD", "entry/1", "entry\\1"];
        var policy = new VideoPosterCachePolicy("key-v1", "decoder-v1", "options-v1");
        var keys = tokens.Select(token => VideoPosterCacheIdentity.Create(new AssetReference("source", "item", token),
            "item", new byte[32], 8, 8, policy, TestContext.Current.CancellationToken)).ToArray();
        Assert.Equal(tokens.Length, keys.Distinct().Count());
    }

    /// <summary>A long opaque token is hashed in bounded blocks without overflowing the serialized cache-key budget.</summary>
    [Fact]
    public void LongOccurrenceRemainsBoundedAndCancelable()
    {
        var reference = new AssetReference("source", "item", new string('x', 80_000));
        var policy = new VideoPosterCachePolicy("key-v1", "decoder-v1", "options-v1");
        Assert.Equal(64, VideoPosterCacheIdentity.Create(reference, "item", new byte[32], 8, 8, policy,
            TestContext.Current.CancellationToken).Digest.Length);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.ThrowsAny<OperationCanceledException>(() => VideoPosterCacheIdentity.Create(
            reference, "item", new byte[32], 8, 8, policy, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }
}
