using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks cancellation before reads, immediately after reads and during pixel access without timing races.</summary>
public sealed class VideoPosterCancellationTests
{
    /// <summary>Checks that an already-canceled operation never touches the caller's decoder.</summary>
    [Fact]
    public async Task PreCanceledTokenPreventsSourceRead()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var source = new VideoPosterTestSource(static _ => null);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            VideoPoster.ReadFirstAsync(source, 4, 4, cancellation.Token).AsTask());

        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks that cancellation raised by a completing decoder is observed before returning a frame or EOF.</summary>
    /// <param name="endOfStream">Whether the canceled read returns end of stream instead of a borrowed frame.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationAfterReadPreventsPublicationIncludingEndOfStream(bool endOfStream)
    {
        using var cancellation = new CancellationTokenSource();
        var image = new DecodedImage(1, 1, new byte[] { 1, 2, 3, 4 });
        var source = new VideoPosterTestSource(_ =>
        {
            cancellation.Cancel();
            return endOfStream ? null : VideoPosterTestSource.Frame(image);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            VideoPoster.ReadFirstAsync(source, 4, 4, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, source.LastReadToken);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks cancellation triggered by borrowed pixel access after frame validation but before publication.</summary>
    [Fact]
    public async Task CancellationDuringPixelAccessPreventsReturningPoster()
    {
        using var cancellation = new CancellationTokenSource();
        using var memory = new VideoPosterTestMemory(8, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, cancellation.Cancel);
        var image = new DecodedImage(1, 2, memory.Pixels);
        var source = new VideoPosterTestSource(_ => VideoPosterTestSource.Frame(image));
        Assert.Equal(0, memory.AccessCount);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            VideoPoster.ReadFirstAsync(source, 4, 4, cancellation.Token).AsTask());

        Assert.Equal(1, memory.AccessCount);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }
}
