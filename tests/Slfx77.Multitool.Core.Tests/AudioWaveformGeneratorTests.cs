using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies progressive readiness, bounded decoder reads and owned-source cleanup without a player.</summary>
public sealed class AudioWaveformGeneratorTests
{
    /// <summary>The first block is visible before EOF, enumeration applies backpressure, and early exit releases the source.</summary>
    [Fact]
    public async Task UnknownSourcePublishesBeforeCompletionAndDisposesOnEarlyExit()
    {
        var source = new SyntheticWaveformSource(long.MaxValue, (_, channel) => channel == 0 ? 0.8f : -0.8f,
            channels: 2);
        await using (var iterator =
                     Generate(source, new AudioWaveformOptions(64, 128), TestContext.Current.CancellationToken)
                         .GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            Assert.True(await iterator.MoveNextAsync());
            var first = iterator.Current;
            Assert.False(first.IsFinal);
            Assert.Null(first.TotalFrames);
            Assert.Equal(128, first.ProcessedFrames);
            Assert.Equal(1, source.ReadCalls);
            Assert.Equal(0, source.DisposeCalls);
            Assert.Equal(256, source.MaximumBufferSamples);
            Assert.Equal(new AudioWaveformPeak(-0.8f, -0.8f), first.GetPeak(0, 1));
        }

        Assert.Equal(1, source.ReadCalls);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>A million-frame generated signal retains impulses and a bounded envelope without an input-sized PCM array.</summary>
    [Fact]
    public async Task LongUnknownSourceRemainsBoundedAndPreservesImpulses()
    {
        const long frames = 1_000_003;
        var source = new SyntheticWaveformSource(frames, (frame, channel) =>
            channel == 0 && frame == 12345 ? 1f : channel == 1 && frame == 987654 ? -1f : 0f, channels: 2);
        AudioWaveformEnvelope? final = null;
        var publications = 0;
        await foreach (var snapshot in Generate(source, new AudioWaveformOptions(64, 257),
                           TestContext.Current.CancellationToken))
        {
            Assert.InRange(snapshot.BinCount, 1, 64);
            Assert.True(snapshot.ProcessedFrames <= frames);
            publications++;
            final = snapshot;
        }

        Assert.NotNull(final);
        Assert.True(final.IsFinal);
        Assert.Equal(frames, final.TotalFrames);
        Assert.Equal(1f, final.GetPeak((int)(12345 / final.FramesPerBin), 0).Maximum);
        Assert.Equal(-1f, final.GetPeak((int)(987654 / final.FramesPerBin), 1).Minimum);
        Assert.InRange(publications, 5, 128);
        Assert.Equal(514, source.MaximumBufferSamples);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Early EOF retains an explicit declaration mismatch while the final duration follows actual complete frames.</summary>
    [Theory]
    [InlineData(100)]
    [InlineData(1)]
    [InlineData(0)]
    public async Task IncorrectDeclaredDurationDoesNotInventPcm(long declaredFrames)
    {
        var source = new SyntheticWaveformSource(3, (_, _) => -0.25f, declaredFrames: declaredFrames);
        var final = await Drain(source, TestContext.Current.CancellationToken);
        Assert.Equal(3, final.ProcessedFrames);
        Assert.Equal(3, final.TotalFrames);
        Assert.Equal(declaredFrames, final.DeclaredFrameCount);
        Assert.True(final.HasFrameCountMismatch);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Zero decoded samples produce a single final empty envelope without invented silence duration.</summary>
    [Fact]
    public async Task EmptySourceProducesOneFinalEnvelope()
    {
        var source = new SyntheticWaveformSource(0, (_, _) => 0);
        var count = 0;
        await foreach (var snapshot in Generate(source, cancellationToken: TestContext.Current.CancellationToken))
        {
            count++;
            Assert.True(snapshot.IsFinal);
            Assert.Equal(0, snapshot.TotalFrames);
            Assert.Equal(0, snapshot.BinCount);
        }

        Assert.Equal(1, count);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Precancellation prevents opening any independently owned decoder.</summary>
    [Fact]
    public async Task PrecancellationDoesNotOpenTheSource()
    {
        var opened = false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var unused in AudioWaveformGenerator.GenerateAsync(token =>
                           {
                               opened = true;
                               return ValueTask.FromResult<IAudioSource>(new SyntheticWaveformSource(1, (_, _) => 0));
                           }, cancellationToken: new CancellationToken(true)))
            {
            }
        });
        Assert.False(opened);
    }

    /// <summary>Retiring a source while a decoder read is suspended cancels generation and releases that decoder once.</summary>
    [Fact]
    public async Task CancellationDuringReadDisposesTheOwnedSource()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var source = new SyntheticWaveformSource(1000, (_, _) => 0) { BlockOnRead = 2 };
        await using var iterator = Generate(source, new AudioWaveformOptions(64, 16), cancellation.Token)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.True(await iterator.MoveNextAsync());
        var next = iterator.MoveNextAsync().AsTask();
        await source.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>A decoder ignoring cancellation cannot publish a block after source retirement.</summary>
    [Fact]
    public async Task NoncooperativeReadCannotPublishAfterCancellation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var source = new SyntheticWaveformSource(16, (_, _) => 1)
        {
            OnRead = cancellation.Cancel,
            IgnoreReadCancellation = true
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Drain(source, cancellation.Token));
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Malformed decoder counts fail explicitly and dispose the source before any partial frame is published.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public async Task InvalidDecoderSampleCountsAreRejected(int count)
    {
        var source = new SyntheticWaveformSource(10, (_, _) => 0, channels: 2) { MalformedReadResult = count };
        await Assert.ThrowsAsync<InvalidDataException>(() => Drain(source, TestContext.Current.CancellationToken));
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Source ownership is released even when PCM format admission rejects the metadata before reading.</summary>
    [Fact]
    public async Task InvalidMetadataDisposesWithoutReading()
    {
        var source = new SyntheticWaveformSource(1, (_, _) => 0, channels: 33);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            Drain(source, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.ReadCalls);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Different decoder chunk sizes produce identical final coverage and extrema.</summary>
    [Fact]
    public async Task DecoderChunkingDoesNotChangeTheEnvelope()
    {
        var first = new SyntheticWaveformSource(1999, (frame, _) => (frame % 37 - 18) / 18f);
        var second = new SyntheticWaveformSource(1999, (frame, _) => (frame % 37 - 18) / 18f)
            { MaximumFramesPerRead = 3 };
        var a = await Drain(first, TestContext.Current.CancellationToken);
        var b = await Drain(second, TestContext.Current.CancellationToken);
        Assert.Equal(a.FramesPerBin, b.FramesPerBin);
        Assert.Equal(a.BinCount, b.BinCount);
        for (var bin = 0; bin < a.BinCount; bin++)
        {
            Assert.Equal(a.GetPeak(bin, 0), b.GetPeak(bin, 0));
        }
    }

    /// <summary>Provides the fixture as an independently owned normalized source using the test's cancellation by default.</summary>
    private static IAsyncEnumerable<AudioWaveformEnvelope> Generate(SyntheticWaveformSource source,
        AudioWaveformOptions? options = null, CancellationToken cancellationToken = default)
    {
        return AudioWaveformGenerator.GenerateAsync(_ => ValueTask.FromResult<IAudioSource>(source), options,
            cancellationToken == default ? TestContext.Current.CancellationToken : cancellationToken);
    }

    /// <summary>Retains only the final observation while the generator drains a finite fixture.</summary>
    private static async Task<AudioWaveformEnvelope> Drain(SyntheticWaveformSource source,
        CancellationToken cancellationToken = default)
    {
        AudioWaveformEnvelope? final = null;
        await foreach (var snapshot in Generate(source, cancellationToken: cancellationToken))
        {
            final = snapshot;
        }

        return Assert.IsType<AudioWaveformEnvelope>(final);
    }
}
