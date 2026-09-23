using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Runs the native waveform owner against actual persistence while preserving independent decoder ownership.</summary>
public sealed class NativeWaveformCacheTests
{
    /// <summary>Fresh requests for identical prepared bytes reuse a completed envelope without opening another decoder.</summary>
    [Fact]
    public async Task EqualBytesAtDifferentPreparedPathsReuseEnvelopeWithoutDecoder()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var firstPath = Path.Combine(folder.Root, "prepared-first.wav");
        var secondPath = Path.Combine(folder.Root, "prepared-second.wav");
        await File.WriteAllBytesAsync(firstPath, [2, 4, 6, 8], TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(secondPath, [2, 4, 6, 8], TestContext.Current.CancellationToken);
        var directory = Path.Combine(folder.Root, "waveforms");
        var options = new AudioWaveformOptions(16, 8);
        var source = new SyntheticWaveformSource(25, (frame, channel) => channel == 0 ? frame / 25f : -.5f,
            channels: 2, declaredFrames: 25);
        AudioWaveformEnvelope? generated = null;
        await using (var first = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (envelope, _) =>
            {
                if (envelope.IsFinal) generated = envelope;
                return ValueTask.CompletedTask;
            }, TestContext.Current.CancellationToken,
            AudioWaveformCacheRequest.FromPreparedFile(directory, firstPath, "test-pcm-v1", options)))
        {
            await first.Completion.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Null(first.Failure);
        }
        var expected = Assert.IsType<AudioWaveformEnvelope>(generated);
        Assert.Equal(1, source.DisposeCalls);
        var reopenedDecoders = 0;
        var publications = new List<AudioWaveformEnvelope>();
        await using var reopened = new NativeWaveformPreparation(_ =>
        {
            reopenedDecoders++;
            return ValueTask.FromResult<IAudioSource>(new SyntheticWaveformSource(25, (_, _) => 0));
        }, (envelope, _) =>
        {
            publications.Add(envelope);
            return ValueTask.CompletedTask;
        }, TestContext.Current.CancellationToken,
            AudioWaveformCacheRequest.FromPreparedFile(directory, secondPath, "test-pcm-v1", options));

        await reopened.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Null(reopened.Failure);
        Assert.Equal(0, reopenedDecoders);
        var cached = Assert.Single(publications);
        Assert.True(cached.IsFinal);
        Assert.Equal(expected.Channels, cached.Channels);
        Assert.Equal(expected.ProcessedFrames, cached.ProcessedFrames);
        Assert.Equal(expected.FramesPerBin, cached.FramesPerBin);
        Assert.Equal(expected.BinCount, cached.BinCount);
        for (var bin = 0; bin < expected.BinCount; bin++)
            for (var channel = 0; channel < expected.Channels; channel++)
                Assert.Equal(expected.GetPeak(bin, channel), cached.GetPeak(bin, channel));
    }

    /// <summary>Final display may complete before disposal, but storage remains empty until the decoder really retires.</summary>
    [Fact]
    public async Task PersistenceWaitsForSuccessfulDecoderDisposal()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var request = CreateRequest(folder);
        var entry = Assert.IsType<AudioWaveformCacheEntry>(await request.OpenAsync(TestContext.Current.CancellationToken));
        var source = new HeldWaveformDisposalSource();
        var finalPublished = false;
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (envelope, _) =>
            {
                finalPublished |= envelope.IsFinal;
                return ValueTask.CompletedTask;
            }, TestContext.Current.CancellationToken, request);
        try
        {
            await source.DisposalStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(finalPublished);
            Assert.Equal(0, source.DisposeCalls);
            Assert.False(work.Completion.IsCompleted);
            Assert.Null(entry.TryRead(TestContext.Current.CancellationToken));
        }
        finally
        {
            source.ReleaseDisposal();
        }

        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Null(work.Failure);
        Assert.Equal(1, source.DisposeCalls);
        Assert.NotNull(entry.TryRead(TestContext.Current.CancellationToken));
    }

    /// <summary>Retiring during fingerprinting cancels that stage without opening a decoder or publishing a result.</summary>
    [Fact]
    public async Task CancellationDuringIdentityResolutionNeverDecodesOrPublishes()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new AudioWaveformCacheRequest(Path.Combine(folder.Root, "waveforms"), "test-pcm-v1", async token =>
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            return new AudioWaveformCacheKey([1, 2, 3]);
        });
        var decoders = 0;
        var publications = 0;
        await using var work = new NativeWaveformPreparation(_ =>
        {
            decoders++;
            return ValueTask.FromResult<IAudioSource>(new SyntheticWaveformSource(20, (_, _) => .25f));
        }, (_, _) =>
        {
            publications++;
            return ValueTask.CompletedTask;
        }, lifetime.Token, request);

        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        lifetime.Cancel();
        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, decoders);
        Assert.Equal(0, publications);
        Assert.Null(work.Failure);
    }

    /// <summary>A retired source does not touch its prepared path, create storage or open a fallback decoder.</summary>
    [Fact]
    public async Task PreCanceledPreparedRequestDoesNotAccessStorageOrDecode()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        lifetime.Cancel();
        var directory = Path.Combine(folder.Root, "waveforms");
        var request = AudioWaveformCacheRequest.FromPreparedFile(directory,
            Path.Combine(folder.Root, "not-created.wav"), "test-pcm-v1");
        var decoders = 0;
        var publications = 0;
        await using var work = new NativeWaveformPreparation(_ =>
        {
            decoders++;
            return ValueTask.FromResult<IAudioSource>(new SyntheticWaveformSource(20, (_, _) => .25f));
        }, (_, _) =>
        {
            publications++;
            return ValueTask.CompletedTask;
        }, lifetime.Token, request);

        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, decoders);
        Assert.Equal(0, publications);
        Assert.False(Directory.Exists(directory));
        Assert.Null(request.LastError);
        Assert.Null(work.Failure);
    }

    /// <summary>Progressive display survives until source retirement, but a canceled scan never becomes a persistent hit.</summary>
    [Fact]
    public async Task CanceledScanDisposesDecoderWithoutPersistingProgress()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var request = CreateRequest(folder, new AudioWaveformOptions(16, 8));
        var entry = Assert.IsType<AudioWaveformCacheEntry>(await request.OpenAsync(TestContext.Current.CancellationToken));
        var source = new SyntheticWaveformSource(25, (_, _) => .25f) { BlockOnRead = 2 };
        var publications = new List<AudioWaveformEnvelope>();
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (envelope, _) =>
            {
                publications.Add(envelope);
                return ValueTask.CompletedTask;
            }, lifetime.Token, request);

        await source.ReadBlocked.Task.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(Assert.Single(publications).IsFinal);
        lifetime.Cancel();
        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Null(work.Failure);
        Assert.Equal(1, source.DisposeCalls);
        Assert.Null(entry.TryRead(TestContext.Current.CancellationToken));
    }

    /// <summary>A fully decoded source whose cleanup fails retains the failure and cannot populate persistent storage.</summary>
    [Fact]
    public async Task DecoderDisposalFailureNeverPersistsTheFinalEnvelope()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var request = CreateRequest(folder);
        var entry = Assert.IsType<AudioWaveformCacheEntry>(await request.OpenAsync(TestContext.Current.CancellationToken));
        var failure = new IOException("Synthetic persistent-waveform decoder disposal failure.");
        var source = new FailingWaveformDisposalSource(failure);
        var finalPublished = false;
        var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (envelope, _) =>
            {
                finalPublished |= envelope.IsFinal;
                return ValueTask.CompletedTask;
            }, TestContext.Current.CancellationToken, request);
        try
        {
            await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(finalPublished);
            Assert.Same(failure, work.Failure);
            Assert.Equal(1, source.DisposeCalls);
            Assert.Null(entry.TryRead(TestContext.Current.CancellationToken));
        }
        finally
        {
            Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => work.DisposeAsync().AsTask()));
        }
    }

    /// <summary>A rejected final publication drains the decoder and leaves storage empty despite complete sample generation.</summary>
    [Fact]
    public async Task FinalPublicationFailureNeverPersistsTheEnvelope()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var request = CreateRequest(folder);
        var entry = Assert.IsType<AudioWaveformCacheEntry>(await request.OpenAsync(TestContext.Current.CancellationToken));
        var failure = new InvalidOperationException("Synthetic persistent-waveform presentation failure.");
        var source = new SyntheticWaveformSource(20, (_, _) => .25f);
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (envelope, _) => envelope.IsFinal ? ValueTask.FromException(failure) : ValueTask.CompletedTask,
            TestContext.Current.CancellationToken, request);

        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(failure, work.Failure);
        Assert.Equal(20, source.FramesProduced);
        Assert.Equal(1, source.DisposeCalls);
        Assert.Null(entry.TryRead(TestContext.Current.CancellationToken));
    }

    /// <summary>Unavailable optional storage does not prevent independent PCM generation and final waveform display.</summary>
    [Fact]
    public async Task UnavailableCacheStillGeneratesAndPublishesWaveform()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var blocker = Path.Combine(folder.Root, "not-a-directory");
        await File.WriteAllBytesAsync(blocker, [1], TestContext.Current.CancellationToken);
        var request = new AudioWaveformCacheRequest(Path.Combine(blocker, "waveforms"), "test-pcm-v1",
            _ => ValueTask.FromResult(new AudioWaveformCacheKey([1, 2, 3])));
        var source = new SyntheticWaveformSource(20, (_, _) => .25f);
        AudioWaveformEnvelope? final = null;
        await using var work = new NativeWaveformPreparation(_ => ValueTask.FromResult<IAudioSource>(source),
            (envelope, _) =>
            {
                if (envelope.IsFinal) final = envelope;
                return ValueTask.CompletedTask;
            }, TestContext.Current.CancellationToken, request);

        await work.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Null(work.Failure);
        Assert.Equal(20, Assert.IsType<AudioWaveformEnvelope>(final).ProcessedFrames);
        Assert.Equal(1, source.DisposeCalls);
    }

    /// <summary>Creates a deferred stable input identity while keeping each test's cache inside its owned directory.</summary>
    /// <param name="folder">The fixture owning all persistent files.</param>
    /// <param name="options">Optional bounded generation settings included in identity.</param>
    /// <returns>A request with no source or decoder ownership.</returns>
    private static AudioWaveformCacheRequest CreateRequest(ThumbnailCacheTestDirectory folder, AudioWaveformOptions? options = null) =>
        new(Path.Combine(folder.Root, "waveforms"), "test-pcm-v1",
            _ => ValueTask.FromResult(new AudioWaveformCacheKey([1, 2, 3])), options);
}
