using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks request validation and decoded-frame admission before any disallowed pixel access.</summary>
public sealed class VideoPosterValidationTests
{
    /// <summary>Checks that a missing caller-owned decoder is rejected explicitly.</summary>
    [Fact]
    public async Task NullSourceIsRejected()
    {
        var error = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            VideoPoster.ReadFirstAsync(null!, 1, 1).AsTask());

        Assert.Equal("source", error.ParamName);
    }

    /// <summary>Checks both requested dimensions are bounded before the helper advances a decoder.</summary>
    /// <param name="width">The requested poster width.</param>
    /// <param name="height">The requested poster height.</param>
    /// <param name="parameter">The independently expected invalid parameter name.</param>
    [Theory]
    [InlineData(0, 1, "maximumWidth")]
    [InlineData(-1, 1, "maximumWidth")]
    [InlineData(2049, 1, "maximumWidth")]
    [InlineData(1, 0, "maximumHeight")]
    [InlineData(1, -1, "maximumHeight")]
    [InlineData(1, 2049, "maximumHeight")]
    public async Task InvalidRequestedBoundsDoNotReadSource(int width, int height, string parameter)
    {
        var source = new VideoPosterTestSource(static _ => null);

        var error = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            VideoPoster.ReadFirstAsync(source, width, height).AsTask());

        Assert.Equal(parameter, error.ParamName);
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks that a decoder returning a frame without its required image fails while retaining source ownership.</summary>
    [Fact]
    public async Task FrameWithoutImageIsRejectedAfterOneRead()
    {
        var source = new VideoPosterTestSource(static _ => VideoPosterTestSource.Frame(null!));

        await Assert.ThrowsAsync<InvalidDataException>(() => VideoPoster.ReadFirstAsync(source, 1, 1).AsTask());

        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks rejection above the source pixel cap without allocating or accessing the advertised 64 MiB buffer.</summary>
    [Fact]
    public async Task OversizedSourceIsRejectedBeforeBorrowedPixelAccess()
    {
        var height = VideoPoster.MaximumSourcePixels + 1;
        using var memory = new VideoPosterTestMemory(checked(height * 4));
        var image = new DecodedImage(1, height, memory.Pixels);
        var source = new VideoPosterTestSource(_ => VideoPosterTestSource.Frame(image));

        await Assert.ThrowsAsync<InvalidDataException>(() => VideoPoster.ReadFirstAsync(source, 1, 1).AsTask());

        Assert.Equal(0, memory.AccessCount);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }
}
