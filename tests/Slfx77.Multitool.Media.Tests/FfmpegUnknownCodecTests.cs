using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks actual unknown-codec fallback using a complete independently authored 236-byte AVI and explicitly
///     installed tools.
/// </summary>
public sealed class FfmpegUnknownCodecTests
{
    // One 4x4 video stream, one one-second packet, ZZZZ FOURCC in strh and BITMAPINFOHEADER,
    // and four deliberately opaque payload bytes. No frame is claimed to decode without an application codec.
    private const string UnknownAvi =
        "UklGRuQAAABBVkkgTElTVMAAAABoZHJsYXZpaDgAAABAQg8ABAAAAAAAAAAAAAAAAQAAAAAAAAABAAAABAAAAAQAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAExJU1R0AAAAc3RybHN0cmg4AAAAdmlkc1paWloAAAAAAAAAAAAAAAABAAAAAQAAAAAAAAABAAAABAAAAP////8AAAAAAAAAAAQABABzdHJmKAAAACgAAAAEAAAABAAAAAEAGABaWlpaMAAAAAAAAAAAAAAAAAAAAAAAAABMSVNUEAAAAG1vdmkwMGRjBAAAAFRFU1Q=";

    /// <summary>Probing admits an unknown codec; its explicit selected-decoder absence reaches the registered game provider.</summary>
    [Fact(Explicit = true)]
    public async Task UnknownFourCcFallsThroughWithoutTreatingTheContainerAsMalformed()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var ffmpeg = Environment.GetEnvironmentVariable("MULTITOOL_FFMPEG") ??
                     throw new InvalidOperationException("Set MULTITOOL_FFMPEG for explicit decoder checks.");
        var ffprobe = Environment.GetEnvironmentVariable("MULTITOOL_FFPROBE") ??
                      throw new InvalidOperationException("Set MULTITOOL_FFPROBE for explicit decoder checks.");
        var path = Path.Combine(Path.GetTempPath(), "multitool-unknown-codec-" + Guid.NewGuid().ToString("N") + ".avi");
        await File.WriteAllBytesAsync(path, Convert.FromBase64String(UnknownAvi), deadline.Token);
        try
        {
            var probe = await FfmpegMediaProbe.TryReadAsync(ffprobe, path, deadline.Token);
            var track = Assert.Single(Assert.IsType<FfmpegMediaProbeResult>(probe).Tracks);
            Assert.Equal("video", track.CodecType);
            Assert.Null(track.CodecName);
            var failure = await Assert.ThrowsAsync<FfmpegDecoderUnavailableException>(() =>
                FfmpegDecodedTrack.OpenAsync(ffmpeg, path, track, 64, deadline.Token));
            Assert.Null(failure.TransportCapability);
            Assert.Contains("Decoding requested, but no decoder found for: none", failure.StandardError,
                StringComparison.Ordinal);

            var decoder = new DecodedMediaTestDecoder();
            var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(1, decoder.Disposals));
            var gameCalls = 0;
            var input = new MediaDecoderInput(path, "unknown.avi");
            var chain = new DecodedMediaProviderChain([
                new FfmpegDecoderProvider(ffmpeg, ffprobe),
                new DecodedMediaProviderTestProvider("game-zzzz", (actual, token) =>
                {
                    Assert.Same(input, actual);
                    token.ThrowIfCancellationRequested();
                    gameCalls++;
                    return ValueTask.FromResult<IDecodedMediaDecoder?>(decoder);
                })
            ]);
            await using (var owned = await chain.OpenAsync(input, lifetime, deadline.Token))
            {
                Assert.Equal(1, gameCalls);
                Assert.Same(decoder.Description, owned.Description);
                Assert.Equal(0, lifetime.Attempts);
            }

            Assert.Equal(1, lifetime.Attempts);
            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
