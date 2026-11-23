using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks arbitrary-source snapshots through the actual cache producer on every operating system.</summary>
public sealed class CachedVideoPosterSourceTests
{
    /// <summary>Validation, digest and decode retain original bytes after the arbitrary source changes.</summary>
    /// <param name="seekable">Whether the source exposes its length and cursor.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ArbitrarySourceMutationCannotChangeProtectedDecode(bool seekable)
    {
        await using var fixture = new CachedVideoPosterFixture();
        byte[] bytes = [11, 22, 33, 44];
        var expected = bytes.ToArray();
        var input = new VideoPosterHashTestStream(bytes, seekable, 2);
        await using var source = Source(input);
        FileStream? snapshot = null;

        var image = await Read(fixture, source, async (stream, token) =>
        {
            snapshot = Assert.IsType<FileStream>(stream);
            Assert.NotSame(input, snapshot);
            Assert.Equal(0, snapshot.Position);
            var actual = new byte[expected.Length];
            await stream.ReadExactlyAsync(actual, token);
            Assert.Equal(expected, actual);
            if (OperatingSystem.IsWindows())
            {
                Assert.Throws<IOException>(() =>
                {
                    using var unexpected = new FileStream(snapshot.Name, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite);
                });
            }
            else
            {
                Assert.False(File.Exists(snapshot.Name));
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite,
                    File.GetUnixFileMode(snapshot.SafeFileHandle));
            }

            Array.Fill(bytes, (byte)99);
        }, async (stream, _, token) =>
        {
            Assert.Same(snapshot, stream);
            Assert.Equal(0, stream.Position);
            var actual = new byte[expected.Length];
            await stream.ReadExactlyAsync(actual, token);
            Assert.Equal(expected, actual);
            return CachedVideoPosterFixture.Image(actual[0]);
        }, TestContext.Current.CancellationToken);

        Assert.Equal((byte)11, image!.Pixels.Span[0]);
        Assert.True(input.Disposed);
        Assert.False(source.Disposed);
        Assert.False(snapshot!.CanRead);
        Assert.False(File.Exists(snapshot.Name));
        Assert.False(Directory.Exists(Path.GetDirectoryName(snapshot.Name)));
        var key = VideoPosterCacheIdentity.Create(source.Reference, "item.media", SHA256.HashData(expected), 8, 8,
            fixture.Policy, TestContext.Current.CancellationToken);
        Assert.NotNull(
            fixture.Cache.TryOpen(TestContext.Current.CancellationToken)!.TryRead(key,
                TestContext.Current.CancellationToken));
        Assert.All(bytes, static value => Assert.Equal((byte)99, value));
    }

    /// <summary>A disk hit still validates a newly captured occurrence while all opened streams retire independently.</summary>
    [Fact]
    public async Task ArbitrarySourceCacheHitStillValidatesProtectedInput()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var inputs = new List<VideoPosterHashTestStream>();
        await using var source = new CachedVideoPosterTestSource(new AssetReference("archive", "item.media", "entry:1"),
            () =>
            {
                var input = new VideoPosterHashTestStream([7, 8], false);
                inputs.Add(input);
                return input;
            });
        var validations = 0;
        var decodes = 0;
        Func<Stream, CancellationToken, ValueTask> validate = (stream, token) =>
        {
            token.ThrowIfCancellationRequested();
            Assert.Equal(7, stream.ReadByte());
            validations++;
            return ValueTask.CompletedTask;
        };
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode = (stream, size, token) =>
        {
            Assert.Equal(0, stream.Position);
            Assert.Equal(8, size);
            token.ThrowIfCancellationRequested();
            decodes++;
            return ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(7));
        };

        var first = await Read(fixture, source, validate, decode, TestContext.Current.CancellationToken);
        var second = await Read(fixture, source, validate, decode, TestContext.Current.CancellationToken);
        Assert.Equal(2, validations);
        Assert.Equal(1, decodes);
        Assert.Equal(2, source.OpenCalls);
        Assert.All(inputs, static input => Assert.True(input.Disposed));
        Assert.Equal(first!.Pixels.ToArray(), second!.Pixels.ToArray());
        Assert.NotSame(first, second);
    }

    /// <summary>The caller's BrowserLease retains a retired source until a late decoder and stream cleanup finish.</summary>
    [Fact]
    public async Task SourceReplacementCancelsPublicationButRetainsActiveOwners()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var input = new VideoPosterHashTestStream([1, 2], false);
        var source = Source(input);
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var lease = session.AcquireCurrent()!;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = lease.Snapshot.CancellationToken;
        var operation = Read(fixture, source, (_, _) => ValueTask.CompletedTask, async (_, _, _) =>
        {
            started.TrySetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            return CachedVideoPosterFixture.Image(1);
        }, token).AsTask();
        Exception? operationFailure = null;
        try
        {
            var completed = await Task.WhenAny(started.Task, operation).WaitAsync(
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            if (ReferenceEquals(completed, operation))
            {
                await operation;
            }

            Assert.True(started.Task.IsCompletedSuccessfully);
            await session.ReplaceAsync(new FolderAssetSource(Path.GetDirectoryName(fixture.InputPath)!),
                TestContext.Current.CancellationToken);
            Assert.True(token.IsCancellationRequested);
            Assert.False(operation.IsCompleted);
            Assert.False(input.Disposed);
            Assert.False(source.Disposed);
        }
        finally
        {
            release.TrySetResult();
            try
            {
                await operation;
            }
            catch (Exception exception)
            {
                operationFailure = exception;
            }
        }

        var failure = Assert.IsAssignableFrom<OperationCanceledException>(operationFailure);
        Assert.Equal(token, failure.CancellationToken);
        Assert.True(input.Disposed);
        Assert.False(source.Disposed);
        await lease.DisposeAsync();
        Assert.True(source.Disposed);
        Assert.Empty(Directory.EnumerateFiles(fixture.CachePath, "*.thumb", SearchOption.AllDirectories));
    }

    /// <summary>
    ///     Primary cancellation survives a later owned-stream disposal failure instead of becoming an unrelated I/O
    ///     error.
    /// </summary>
    [Fact]
    public async Task CopyCancellationPreservesTokenDespiteCleanupFailure()
    {
        await using var fixture = new CachedVideoPosterFixture();
        using var cancellation = new CancellationTokenSource();
        var cleanup = new IOException("Expected synthetic disposal failure.");
        var input = new VideoPosterHashTestStream([1, 2, 3], false, 1)
        {
            AfterRead = cancellation.Cancel, DisposalFailure = cleanup
        };
        await using var source = Source(input);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(fixture, source,
            (_, _) => throw new InvalidOperationException("Copy cancellation must precede validation."),
            (_, _, _) => throw new InvalidOperationException("Copy cancellation must precede decode."),
            cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Same(cleanup, failure.Data["CachedVideoPoster.CleanupFailure"]);
        Assert.True(input.Disposed);
        Assert.False(source.Disposed);
        Assert.False(Directory.Exists(fixture.CachePath));
    }

    /// <summary>Cleanup and late cancellation cannot replace a decoder failure or erase its original throwing frame.</summary>
    /// <param name="cancelDuringDisposal">Whether disposal also cancels the request after the decoder has failed.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrimaryDecoderFailureSurvivesCleanupFailure(bool cancelDuringDisposal)
    {
        await using var fixture = new CachedVideoPosterFixture();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var expected = new InvalidDataException("Expected decoder failure before cleanup.");
        var cleanup = new IOException("Expected secondary cleanup failure.");
        var input = new VideoPosterHashTestStream([1, 2], false)
        {
            DisposalFailure = cleanup,
            AfterDispose = cancelDuringDisposal ? cancellation.Cancel : null
        };
        await using var source = Source(input);
        FileStream? snapshot = null;

        var failure = await Assert.ThrowsAsync<InvalidDataException>(() => Read(fixture, source,
            (stream, _) =>
            {
                snapshot = Assert.IsType<FileStream>(stream);
                return ValueTask.CompletedTask;
            },
            (_, _, _) => FailDecoder(expected), cancellation.Token).AsTask());

        Assert.Same(expected, failure);
        Assert.Same(cleanup, failure.Data["CachedVideoPoster.CleanupFailure"]);
        Assert.Contains(nameof(FailDecoder), failure.StackTrace!, StringComparison.Ordinal);
        Assert.Equal(cancelDuringDisposal, cancellation.IsCancellationRequested);
        Assert.True(input.Disposed);
        Assert.False(source.Disposed);
        Assert.NotNull(snapshot);
        Assert.False(snapshot.CanRead);
        Assert.False(File.Exists(snapshot.Name));
        Assert.False(Directory.Exists(Path.GetDirectoryName(snapshot.Name)));
    }

    /// <summary>A completed decode still reports the actual cleanup failure instead of returning pixels or wrapping the error.</summary>
    [Fact]
    public async Task SuccessfulDecodePropagatesCleanupFailure()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var expected = new IOException("Expected cleanup-only failure.");
        var input = new VideoPosterHashTestStream([1, 2], false) { DisposalFailure = expected };
        await using var source = Source(input);
        FileStream? snapshot = null;
        var decoded = false;

        var failure = await Assert.ThrowsAsync<IOException>(() => Read(fixture, source,
            (stream, _) =>
            {
                snapshot = Assert.IsType<FileStream>(stream);
                return ValueTask.CompletedTask;
            },
            (_, _, _) =>
            {
                decoded = true;
                return ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(1));
            }, TestContext.Current.CancellationToken).AsTask());

        Assert.True(decoded);
        Assert.Same(expected, failure);
        Assert.True(input.Disposed);
        Assert.False(source.Disposed);
        Assert.NotNull(snapshot);
        Assert.False(snapshot.CanRead);
        Assert.False(File.Exists(snapshot.Name));
        Assert.False(Directory.Exists(Path.GetDirectoryName(snapshot.Name)));
    }

    /// <summary>
    ///     Cancellation first raised by disposal prevents pixel publication and retains any cleanup failure as its inner
    ///     error.
    /// </summary>
    /// <param name="cleanupFails">Whether the same disposal also fails after requesting cancellation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposalCancellationRetainsRequestToken(bool cleanupFails)
    {
        await using var fixture = new CachedVideoPosterFixture();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var cleanup = new IOException("Expected failure after disposal cancellation.");
        var input = new VideoPosterHashTestStream([1, 2], false)
        {
            AfterDispose = cancellation.Cancel,
            DisposalFailure = cleanupFails ? cleanup : null
        };
        await using var source = Source(input);
        FileStream? snapshot = null;
        var decoded = false;

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(fixture, source,
            (stream, _) =>
            {
                snapshot = Assert.IsType<FileStream>(stream);
                return ValueTask.CompletedTask;
            },
            (_, _, token) =>
            {
                Assert.False(token.IsCancellationRequested);
                decoded = true;
                return ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(1));
            }, cancellation.Token).AsTask());

        Assert.True(decoded);
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        if (cleanupFails)
        {
            Assert.Same(cleanup, failure.InnerException);
        }
        else
        {
            Assert.Null(failure.InnerException);
        }

        Assert.True(input.Disposed);
        Assert.False(source.Disposed);
        Assert.NotNull(snapshot);
        Assert.False(snapshot.CanRead);
        Assert.False(File.Exists(snapshot.Name));
        Assert.False(Directory.Exists(Path.GetDirectoryName(snapshot.Name)));
    }

    /// <summary>Cancellation during validation deletes the exact protected file and empty private directory on every host.</summary>
    [Fact]
    public async Task ValidatorCancellationRemovesSnapshot()
    {
        await using var fixture = new CachedVideoPosterFixture();
        using var cancellation = new CancellationTokenSource();
        var input = new VideoPosterHashTestStream([1, 2]);
        await using var source = Source(input);
        string? snapshotPath = null;
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(fixture, source,
            async (stream, _) =>
            {
                snapshotPath = Assert.IsType<FileStream>(stream).Name;
                await cancellation.CancelAsync();
            }, (_, _, _) => throw new InvalidOperationException("Canceled validation must prevent decode."),
            cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.NotNull(snapshotPath);
        Assert.False(File.Exists(snapshotPath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(snapshotPath)));
        Assert.True(input.Disposed);
        Assert.False(Directory.Exists(fixture.CachePath));
    }

    /// <summary>Known oversized arbitrary sources fail before reads, validators, decoders or cache storage.</summary>
    [Fact]
    public async Task KnownOversizeSourceReleasesOpenedStream()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var input = new VideoPosterHashTestStream([1], reportedLength: VideoPosterContentHash.MaximumSnapshotBytes + 1);
        await using var source = Source(input);
        await Assert.ThrowsAsync<NotSupportedException>(() => Read(fixture, source,
            (_, _) => throw new InvalidOperationException("Oversize input must not validate."),
            (_, _, _) => throw new InvalidOperationException("Oversize input must not decode."),
            TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, input.ReadCalls);
        Assert.True(input.Disposed);
        Assert.False(Directory.Exists(fixture.CachePath));
    }

    /// <summary>A decoder failure remains observable after both source stream and private snapshot are released.</summary>
    [Fact]
    public async Task DecoderFailureRetiresProtectedSnapshot()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var input = new VideoPosterHashTestStream([1], false);
        await using var source = Source(input);
        string? snapshotPath = null;
        var expected = new NotSupportedException("Expected synthetic decoder decline.");
        var failure = await Assert.ThrowsAsync<NotSupportedException>(() => Read(fixture, source,
            (stream, _) =>
            {
                snapshotPath = Assert.IsType<FileStream>(stream).Name;
                return ValueTask.CompletedTask;
            },
            (_, _, _) => throw expected, TestContext.Current.CancellationToken).AsTask());
        Assert.Same(expected, failure);
        Assert.NotNull(snapshotPath);
        Assert.False(File.Exists(snapshotPath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(snapshotPath)));
        Assert.True(input.Disposed);
    }

    /// <summary>Throws from a stable frame so cleanup tests independently check preservation of the decoder stack.</summary>
    /// <param name="failure">The original exception whose identity and stack must survive cleanup.</param>
    /// <returns>No result; the supplied failure is always thrown.</returns>
    /// <exception cref="Exception">The supplied decoder failure.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ValueTask<DecodedImage?> FailDecoder(Exception failure)
    {
        throw failure;
    }

    /// <summary>Creates a single exact archive-shaped occurrence over one transferred stream.</summary>
    /// <param name="input">The stream whose disposal the test observes.</param>
    /// <returns>A caller-owned source.</returns>
    private static CachedVideoPosterTestSource Source(Stream input)
    {
        return new CachedVideoPosterTestSource(new AssetReference("archive", "nested/item.media", "entry:00000001"),
            () => input);
    }

    /// <summary>Invokes the arbitrary-source overload with existing isolated cache ownership and versioned fixture policy.</summary>
    /// <param name="fixture">Existing cache fixture.</param>
    /// <param name="source">Caller-owned arbitrary source.</param>
    /// <param name="validate">Borrowing format gate.</param>
    /// <param name="decode">Borrowing decoder.</param>
    /// <param name="token">Complete request lifetime.</param>
    /// <returns>Owned pixels after cleanup.</returns>
    private static ValueTask<DecodedImage?> Read(CachedVideoPosterFixture fixture, CachedVideoPosterTestSource source,
        Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode, CancellationToken token)
    {
        return CachedVideoPoster.ReadAsync(source, source.Reference, "item.media", 8, fixture.Policy,
            fixture.Cache,
            validate, decode, token);
    }
}
