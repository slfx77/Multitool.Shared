// SPDX-License-Identifier: 0BSD

using ImageMagick;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the streaming GIF encoder's timing, frame layout and staged destinations.</summary>
public sealed class StreamingGifWriterTests
{
    /// <summary>Two synthetic RGBA frames retain their full canvas, timing and transparent pixels.</summary>
    [Fact]
    public async Task CapturesOneLoopUsingTheRequestedTimingsAndCanvas()
    {
        var folder = Directory.CreateTempSubdirectory("multitool-stream-gif-");
        try
        {
            var path = Path.Combine(folder.FullName, "animation.gif");
            var timing = new GifClipTiming(1.01, 2);
            List<double> samples = [];
            var receipt = await StreamingGifWriter.WriteAsync(path, timing, (seconds, _) =>
            {
                samples.Add(seconds);
                var first = samples.Count == 1;
                return Task.FromResult(new DecodedImage(2, 1, first
                    ? new byte[] { 255, 0, 0, 255, 255, 0, 0, 255 }
                    : new byte[] { 0, 0, 255, 255, 0, 0, 0, 0 }));
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal([0.0, 0.505], samples);
            Assert.Equal(new FileInfo(path).Length, receipt.BytesWritten);

            using var frames = new MagickImageCollection(path);
            Assert.Equal(2, frames.Count);
            Assert.Equal(0U, frames[0].AnimationIterations);
            Assert.Equal([51U, 50U], frames.Select(frame => frame.AnimationDelay));
            Assert.All(frames, frame =>
            {
                Assert.Equal(2U, frame.Width);
                Assert.Equal(1U, frame.Height);
                Assert.Equal(GifDisposeMethod.Background, frame.GifDisposeMethod);
            });
            Assert.True(frames[1].HasAlpha);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>A later frame with the wrong size leaves the old destination intact.</summary>
    [Fact]
    public async Task MismatchedFrameDoesNotPublishOverAnExistingFile()
    {
        var folder = Directory.CreateTempSubdirectory("multitool-stream-gif-");
        try
        {
            var path = Path.Combine(folder.FullName, "animation.gif");
            var token = TestContext.Current.CancellationToken;
            await File.WriteAllTextAsync(path, "existing", token);
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                StreamingGifWriter.WriteAsync(path, new GifClipTiming(1, 2), (seconds, _) =>
                    Task.FromResult(seconds == 0
                        ? new DecodedImage(1, 1, new byte[] { 255, 0, 0, 255 })
                        : new DecodedImage(2, 1, new byte[] { 0, 0, 0, 0, 0, 0, 255, 255 })),
                    overwrite: true, cancellationToken: token));

            Assert.Equal("existing", await File.ReadAllTextAsync(path, token));
            Assert.Single(folder.EnumerateFiles());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
