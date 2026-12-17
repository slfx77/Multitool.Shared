using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks bounded recipe identity prevents silent aliasing across adapters and rectangular poster requests.</summary>
public sealed class VideoPosterCachePolicyTests
{
    /// <summary>Checks each adapter policy field and each requested dimension independently changes the shared identity.</summary>
    [Fact]
    public void RecipeFieldsAndBothDimensionsRemainIndependent()
    {
        var reference = new AssetReference("source", "example.media");
        var hash = new byte[32];
        var policies = new[]
        {
            new VideoPosterCachePolicy("key-v1", "decoder-v1", "options-v1", "poster-v1"),
            new VideoPosterCachePolicy("key-v2", "decoder-v1", "options-v1", "poster-v1"),
            new VideoPosterCachePolicy("key-v1", "decoder-v2", "options-v1", "poster-v1"),
            new VideoPosterCachePolicy("key-v1", "decoder-v1", "options-v2", "poster-v1"),
            new VideoPosterCachePolicy("key-v1", "decoder-v1", "options-v1", "poster-v2")
        };
        var keys = policies
            .Select(policy => VideoPosterCacheIdentity.Create(reference, "example.media", hash, 64, 32, policy))
            .ToList();
        keys.Add(VideoPosterCacheIdentity.Create(reference, "example.media", hash, 32, 32, policies[0]));
        keys.Add(VideoPosterCacheIdentity.Create(reference, "example.media", hash, 64, 64, policies[0]));
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    /// <summary>Checks policy fields cannot become unbounded serialized strings or undergo lossy UTF-8 replacement.</summary>
    /// <param name="field">The policy argument index.</param>
    /// <param name="value">The invalid machine field.</param>
    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "\uD800")]
    [InlineData(2, "settings\nother")]
    [InlineData(3, "\u00E9")]
    public void InvalidMachineFieldsAreRejected(int field, string value)
    {
        string[] fields = ["key-v1", "decoder-v1", "options-v1", "poster-v1"];
        fields[field] = value;
        Assert.Throws<ArgumentException>(() => new VideoPosterCachePolicy(fields[0], fields[1], fields[2], fields[3]));
    }

    /// <summary>Checks all accepted maximum field lengths fit one shared bounded cache identity.</summary>
    [Fact]
    public void MaximumPolicyBoundsFitSharedIdentity()
    {
        var longField = new string('a', 256);
        var options = new string('b', 4096);
        var policy = new VideoPosterCachePolicy(longField, longField, options, longField);
        var key = VideoPosterCacheIdentity.Create(new AssetReference("source", "item"), "item", new byte[32], 1, 1,
            policy);
        Assert.Equal(64, key.Digest.Length);
        Assert.Throws<ArgumentException>(() =>
            new VideoPosterCachePolicy(longField + "x", longField, options, longField));
        Assert.Throws<ArgumentException>(() =>
            new VideoPosterCachePolicy(longField, longField + "x", options, longField));
        Assert.Throws<ArgumentException>(() =>
            new VideoPosterCachePolicy(longField, longField, options + "x", longField));
        Assert.Throws<ArgumentException>(() =>
            new VideoPosterCachePolicy(longField, longField, options, longField + "x"));
    }
}
