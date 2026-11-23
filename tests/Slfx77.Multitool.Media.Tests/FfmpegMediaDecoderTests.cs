using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises real streamed decoding with tiny independently authored inputs and explicit installed tools.</summary>
public sealed class FfmpegMediaDecoderTests
{
    private const string UnequalFrames =
        "R0lGODlhBAAEAIEAAP8AAAAAAAAAAAAAACH/C05FVFNDQVBFMi4wAwEBAAAh+QQACgAAACwAAAAABAAEAAAICQABCBxIsCCAgAAh+QQBRgABACwAAAAABAAEAIEAAP8AAAAAAAAAAAAICQABCBxIsCCAgAA7";

    /// <summary>Actual static FFmpeg identity leaves the independent audio cursor at its original first sample.</summary>
    /// <remarks>This explicit check requires the configured FFmpeg executable to be a static native build.</remarks>
    [Fact(Explicit = true)]
    public async Task StaticBuildIdentityDoesNotReadOrSeekAudio()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = Path.Combine(Path.GetTempPath(),
            "multitool-ffmpeg-identity-" + Guid.NewGuid().ToString("N") + ".wav");
        await File.WriteAllBytesAsync(path, Wave(), deadline.Token);
        try
        {
            await using var decoder = await OpenAsync(path, deadline.Token);
            var identity = Assert.IsAssignableFrom<IAudioAnalysisIdentityProvider>(decoder);
            Assert.NotNull(await identity.GetAnalysisIdentityAsync(deadline.Token));
            var buffer = new float[16];
            var first = await decoder.ReadAudioAsync(buffer, deadline.Token);
            Assert.Equal(0, first.StartFrame);
            Assert.Equal(TimeSpan.Zero, first.Timestamp);
            Assert.Equal(8, first.FrameCount);
            Assert.Equal(0.25f, buffer[0]);
            Assert.Equal(-0.5f, buffer[1]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Preserves a short first frame and long final frame, replay position, exact colors and drained end-of-stream.</summary>
    [Fact(Explicit = true)]
    public async Task VariableFrameDurationsAndReplayRetainFinalFrame()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var path = Path.Combine(Path.GetTempPath(), "multitool-ffmpeg-" + Guid.NewGuid().ToString("N") + ".gif");
        await File.WriteAllBytesAsync(path, Convert.FromBase64String(UnequalFrames), deadline.Token);
        try
        {
            var decoder = await OpenAsync(path, deadline.Token);
            await using (decoder)
            {
                Assert.Equal(DecodedMediaSeekKind.Replay, decoder.Description.SeekKind);
                Assert.Equal(TimeSpan.Zero, decoder.Description.TimelineOrigin);
                var first = Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token));
                Assert.Equal(TimeSpan.Zero, first.Timestamp);
                Assert.Equal(TimeSpan.FromMilliseconds(100), first.Duration);
                Assert.Equal(new byte[] { 255, 0, 0, 255 }, first.Image.Pixels.Span[..4].ToArray());
                var last = Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token));
                Assert.Equal(TimeSpan.FromMilliseconds(100), last.Timestamp);
                Assert.Equal(TimeSpan.FromMilliseconds(700), last.Duration);
                Assert.Equal(new byte[] { 0, 0, 255, 255 }, last.Image.Pixels.Span[..4].ToArray());
                Assert.Null(await decoder.ReadVideoAsync(deadline.Token));
                var actual = await decoder.SeekAsync(
                    new DecodedMediaSeekRequest(TimeSpan.FromMilliseconds(400), decoder.Selection), deadline.Token);
                Assert.Equal(TimeSpan.FromMilliseconds(400), actual.Position);
                var replayed = Assert.IsType<VideoFrame>(await decoder.ReadVideoAsync(deadline.Token));
                Assert.Equal(last.Timestamp, replayed.Timestamp);
                Assert.Equal(last.Duration, replayed.Duration);
                Assert.Null(await decoder.ReadVideoAsync(deadline.Token));
                await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.Zero, decoder.Selection), deadline.Token);
                Assert.Equal(first.Timestamp, (await decoder.ReadVideoAsync(deadline.Token))!.Timestamp);
            }

            using var exclusive = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Reads stereo PCM in small requests, verifies channel values and sample-clock positions, then repeats a seek.</summary>
    [Fact(Explicit = true)]
    public async Task PcmPartialReadsAndSeekPreserveSampleTiming()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var path = Path.Combine(Path.GetTempPath(), "multitool-ffmpeg-" + Guid.NewGuid().ToString("N") + ".wav");
        await File.WriteAllBytesAsync(path, Wave(), deadline.Token);
        try
        {
            await using var decoder = await OpenAsync(path, deadline.Token);
            Assert.Null(decoder.Selection.VideoTrackId);
            Assert.Equal(2, Assert.Single(decoder.Description.Tracks).Audio!.Channels);
            var buffer = new float[254];
            long total = 0;
            while (true)
            {
                var read = await decoder.ReadAudioAsync(buffer, deadline.Token);
                if (read.FrameCount == 0)
                {
                    break;
                }

                Assert.Equal(total, read.StartFrame);
                Assert.Equal(TimeSpan.FromTicks(total * TimeSpan.TicksPerSecond / 44100), read.Timestamp);
                for (var frame = 0; frame < read.FrameCount; frame++)
                {
                    Assert.Equal(0.25f, buffer[frame * 2]);
                    Assert.Equal(-0.5f, buffer[frame * 2 + 1]);
                }

                total += read.FrameCount;
            }

            Assert.Equal(4410, total);
            var selection = decoder.Selection;
            await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromMilliseconds(50), selection),
                deadline.Token);
            var seek = await decoder.ReadAudioAsync(buffer, deadline.Token);
            Assert.Equal(2205, seek.StartFrame);
            Assert.Equal(TimeSpan.FromMilliseconds(50), seek.Timestamp);
            await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.Zero, selection), deadline.Token);
            Assert.Equal(0, (await decoder.ReadAudioAsync(buffer, deadline.Token)).StartFrame);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     A non-sample-aligned seek reports the first retained PCM boundary and can replay that reported position
    ///     without advancing again.
    /// </summary>
    [Fact(Explicit = true)]
    public async Task NonAlignedAudioSeekReportsItsActualBoundaryAndIsIdempotent()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var path = Path.Combine(Path.GetTempPath(), "multitool-ffmpeg-seek-" + Guid.NewGuid().ToString("N") + ".wav");
        await File.WriteAllBytesAsync(path, Wave(), deadline.Token);
        try
        {
            await using var decoder = await OpenAsync(path, deadline.Token);
            var selected = decoder.Selection;
            var position = await decoder.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromTicks(1), selected),
                deadline.Token);
            Assert.Equal(TimeSpan.FromTicks(226), position.Position);
            Assert.Equal(selected, position.Selection);
            var samples = new float[2];
            var first = await decoder.ReadAudioAsync(samples, deadline.Token);
            Assert.Equal(new DecodedAudioReadResult(1, 1, position.Position), first);
            Assert.Equal(new[] { 0.25f, -0.5f }, samples);

            var repeated = await decoder.SeekAsync(new DecodedMediaSeekRequest(position.Position, selected),
                deadline.Token);
            Assert.Equal(position, repeated);
            var replayed = await decoder.ReadAudioAsync(samples, deadline.Token);
            Assert.Equal(first, replayed);
            Assert.Equal(new[] { 0.25f, -0.5f }, samples);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Requires explicit tools so absent dependencies are reported rather than counted as passing decoding checks.</summary>
    private static async Task<IDecodedMediaDecoder> OpenAsync(string path, CancellationToken cancellationToken)
    {
        var ffmpeg = Environment.GetEnvironmentVariable("MULTITOOL_FFMPEG") ??
                     throw new InvalidOperationException("Set MULTITOOL_FFMPEG for explicit decoder checks.");
        var ffprobe = Environment.GetEnvironmentVariable("MULTITOOL_FFPROBE") ??
                      throw new InvalidOperationException("Set MULTITOOL_FFPROBE for explicit decoder checks.");
        var provider = new FfmpegDecoderProvider(ffmpeg, ffprobe);
        return await provider.TryOpenAsync(new MediaDecoderInput(path, Path.GetFileName(path)), cancellationToken)
               ?? throw new InvalidOperationException(
                   "The explicit decoder did not admit the independently authored fixture.");
    }

    /// <summary>Authors a 0.1-second stereo PCM16 WAVE with distinct constant left and right amplitudes.</summary>
    private static byte[] Wave()
    {
        var bytes = new byte[44 + 4410 * 4];
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), bytes.Length - 8);
        "WAVEfmt "u8.CopyTo(bytes.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(22), 2);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), 44100);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), 44100 * 4);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(32), 4);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(34), 16);
        "data"u8.CopyTo(bytes.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40), bytes.Length - 44);
        for (var index = 44; index < bytes.Length; index += 4)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(index), 8192);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(index + 2), -16384);
        }

        return bytes;
    }
}
