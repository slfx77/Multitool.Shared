using System.Buffers.Binary;
using System.Text;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks PCM frame conversion, RIFF finalization, and export cancellation.</summary>
public sealed class WaveExporterTests
{
    /// <summary>
    ///     Verifies stereo sample clamping and NaN conversion, final RIFF/data sizes, and the destination's final
    ///     position.
    /// </summary>
    [Fact]
    public async Task StreamsCompleteFramesAndPatchesRiffLengths()
    {
        await using var source = new TestAudioSource([-2f, 2f, float.NaN, 0.5f]);
        using var output = new MemoryStream();
        Assert.Equal(2, await WaveExporter.ExportAsync(source, output, TestContext.Current.CancellationToken));
        var bytes = output.ToArray();
        Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal(44u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)));
        Assert.Equal(8u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(40)));
        Assert.Equal(short.MinValue, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44)));
        Assert.Equal(short.MaxValue, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(46)));
        Assert.Equal(0, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(48)));
        Assert.Equal(16384, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(50)));
        Assert.Equal(bytes.Length, output.Position);
    }

    /// <summary>Verifies that an odd sample count from a stereo decoder fails export as an incomplete frame.</summary>
    [Fact]
    public async Task RejectsDecoderReturningAnIncompleteFrame()
    {
        await using var source = new TestAudioSource([1f]);
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            WaveExporter.ExportAsync(source, output, TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies that a token canceled before export prevents the decoder from being read.</summary>
    [Fact]
    public async Task CancellationStopsBeforeReadingTheDecoder()
    {
        await using var source = new TestAudioSource([0f, 0f]);
        using var output = new MemoryStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            WaveExporter.ExportAsync(source, output, new CancellationToken(true)));
    }

    /// <summary>
    ///     Creates a one-read stereo decoder fixture whose sample count can deliberately violate complete-frame
    ///     requirements.
    /// </summary>
    /// <param name="samples">The interleaved sample payload returned on the first read.</param>
    private sealed class TestAudioSource(float[] samples) : IAudioSource
    {
        private bool _read;

        /// <summary>Reports the fixed 22,050 Hz rate encoded into the expected wave header.</summary>
        public int SampleRate => 22050;

        /// <summary>Reports stereo frames so odd sample payloads exercise incomplete-frame rejection.</summary>
        public int Channels => 2;

        /// <summary>Leaves the frame count unknown to require export-time RIFF length finalization.</summary>
        public long? FrameCount => null;

        /// <summary>Copies the entire fixture payload on the first read and returns end-of-stream on later reads.</summary>
        /// <param name="buffer">The destination, which the test exporter must size to hold the complete fixture payload.</param>
        /// <param name="cancellationToken">Ignored so the test can verify cancellation at the exporter boundary.</param>
        public ValueTask<int> ReadAsync(Memory<float> buffer, CancellationToken cancellationToken = default)
        {
            if (_read)
            {
                return ValueTask.FromResult(0);
            }

            _read = true;
            samples.CopyTo(buffer);
            return ValueTask.FromResult(samples.Length);
        }

        /// <summary>Completes immediately because the fixture retains only managed sample memory.</summary>
        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
