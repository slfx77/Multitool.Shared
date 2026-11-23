using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks caller ownership of the decoder and independent ownership of returned poster bytes.</summary>
public sealed class VideoPosterOwnershipTests
{
    /// <summary>Checks that an already-fitting frame is copied without enlargement and survives decoder reuse and release.</summary>
    [Fact]
    public async Task FittingFrameRemainsOwnedAfterNextReadAndSourceRelease()
    {
        byte[] borrowed = [1, 2, 3, 4, 5, 6, 7, 8];
        byte[] expected = [1, 2, 3, 4, 5, 6, 7, 8];
        var image = new DecodedImage(2, 1, borrowed);
        var readOrdinal = 0;
        var source = new VideoPosterTestSource(_ =>
        {
            if (readOrdinal++ > 0)
            {
                Array.Fill(borrowed, (byte)99);
            }

            return VideoPosterTestSource.Frame(image);
        }, () => Array.Clear(borrowed));

        var poster = Assert.IsType<DecodedImage>(await VideoPoster.ReadFirstAsync(source, 8, 8));

        Assert.Equal(2, poster.Width);
        Assert.Equal(1, poster.Height);
        Assert.NotSame(image, poster);
        Assert.Equal(expected, poster.Pixels.ToArray());
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);

        await source.ReadAsync();
        Assert.All(borrowed, value => Assert.Equal((byte)99, value));
        Assert.Equal(expected, poster.Pixels.ToArray());

        await source.DisposeAsync();
        Assert.All(borrowed, value => Assert.Equal((byte)0, value));
        Assert.Equal(expected, poster.Pixels.ToArray());
        Assert.Equal(2, source.ReadCount);
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>Checks that end of stream performs one read while retaining caller positioning and lifetime ownership.</summary>
    [Fact]
    public async Task EndOfStreamReturnsNullWithoutSeekingOrDisposing()
    {
        var source = new VideoPosterTestSource(static _ => null);

        Assert.Null(await VideoPoster.ReadFirstAsync(source, 32, 32));

        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }
}
