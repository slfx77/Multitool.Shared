using Slfx77.Multitool.Core.Caching;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks immutable, bounded waveform cache identity independently of application paths and sessions.</summary>
public sealed class AudioWaveformCacheKeyTests
{
    /// <summary>Caller mutation cannot change a key; identical bytes compare by value and remain filename-safe.</summary>
    [Fact]
    public void KeyOwnsDigestAndComparesCanonicalBytes()
    {
        var bytes = "source/track/decoder/recipe"u8.ToArray();
        var key = new AudioWaveformCacheKey(bytes);
        var equal = new AudioWaveformCacheKey(bytes);
        bytes[0] ^= 255;

        Assert.Equal(equal, key);
        Assert.Equal(equal.GetHashCode(), key.GetHashCode());
        Assert.NotEqual(new AudioWaveformCacheKey(bytes), key);
        Assert.Matches("^[0-9a-f]{64}$", key.Digest);
        Assert.False(key.Equals(null));
        Assert.False(key.Equals(key.Digest));
    }

    /// <summary>Only nonempty canonical identities within the documented 64 KiB bound are accepted.</summary>
    [Fact]
    public void IdentityLengthIsBounded()
    {
        Assert.Throws<ArgumentException>(() => new AudioWaveformCacheKey([]));
        Assert.Throws<ArgumentException>(() => new AudioWaveformCacheKey(new byte[65537]));
        Assert.Equal(65536, AudioWaveformCacheKey.MaximumIdentityBytes);
        Assert.Equal(64, new AudioWaveformCacheKey(new byte[65536]).Digest.Length);
    }
}
