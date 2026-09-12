using System.Text;
using Slfx77.Multitool.Core.Caching;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies immutable bounded identities independently of source-session state.</summary>
public sealed class ThumbnailCacheKeyTests
{
    /// <summary>Caller mutation cannot change a digest or its dictionary identity.</summary>
    [Fact]
    public void IdentityDoesNotRetainCallerMemory()
    {
        var input = Encoding.UTF8.GetBytes("source-content-companion-recipe-size");
        var key = new ThumbnailCacheKey(input);
        var dictionary = new Dictionary<ThumbnailCacheKey, string> { [key] = "retained" };
        input[0] ^= 255;
        Assert.Equal("retained", dictionary[new ThumbnailCacheKey("source-content-companion-recipe-size"u8)]);
        Assert.NotEqual(key, new ThumbnailCacheKey(input));
        Assert.Matches("^[0-9a-f]{64}$", key.Digest);
    }

    /// <summary>Rejects missing identities and unbounded companion representations before hashing.</summary>
    [Fact]
    public void IdentityRepresentationIsBounded()
    {
        Assert.Throws<ArgumentException>(() => new ThumbnailCacheKey([]));
        Assert.Throws<ArgumentException>(() => new ThumbnailCacheKey(new byte[ThumbnailCacheKey.MaximumIdentityBytes + 1]));
        Assert.NotNull(new ThumbnailCacheKey(new byte[ThumbnailCacheKey.MaximumIdentityBytes]));
    }

    /// <summary>Complete identity bytes remain independent of current-culture string rules.</summary>
    [Fact]
    public void DigestAndEqualityAreInvariant()
    {
        var key = new ThumbnailCacheKey("SOURCE-I/duplicate-01"u8);
        Assert.Equal("723f4988ebd2366e8cb724724e4271d4a48b39a7fc294b6364d6b42ddd8e2e2d", key.Digest);
        Assert.False(key.Equals((object?)"SOURCE-I/duplicate-01"));
        Assert.False(key.Equals((ThumbnailCacheKey?)null));
    }
}
