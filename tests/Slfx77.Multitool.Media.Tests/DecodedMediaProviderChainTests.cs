using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies null-only fallback, cancellation and safe retryable ownership around actual decoder contracts.</summary>
public sealed class DecodedMediaProviderChainTests
{
    /// <summary>Provider order is snapshotted, null falls through and success retains input until decoder disposal.</summary>
    [Fact]
    public async Task SnapshotOrderFallsThroughOnlyNullAndForwardsDecoderBehavior()
    {
        var calls = new List<string>();
        var decoder = new DecodedMediaTestDecoder();
        var input = Input();
        var providers = new List<IMediaDecoderProvider>
        {
            new DecodedMediaProviderTestProvider("ffmpeg", (actual, _) =>
            {
                Assert.Same(input, actual);
                calls.Add("ffmpeg");
                return ValueTask.FromResult<IDecodedMediaDecoder?>(null);
            }),
            new DecodedMediaProviderTestProvider("game", (actual, _) =>
            {
                Assert.Same(input, actual);
                calls.Add("game");
                return ValueTask.FromResult<IDecodedMediaDecoder?>(decoder);
            }),
            new DecodedMediaProviderTestProvider("unused",
                (_, _) => throw new InvalidOperationException("Fallback continued after success."))
        };
        var chain = new DecodedMediaProviderChain(providers);
        providers.Clear();
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(1, decoder.Disposals));
        await using var owned = await chain.OpenAsync(input, lifetime, TestContext.Current.CancellationToken);
        Assert.Collection(calls, value => Assert.Equal("ffmpeg", value), value => Assert.Equal("game", value));
        Assert.Same(decoder.Description, owned.Description);
        Assert.Equal(0, lifetime.Attempts);
        Assert.NotNull(await owned.ReadVideoAsync(TestContext.Current.CancellationToken));
        var samples = new float[8];
        var audio = await owned.ReadAudioAsync(samples, TestContext.Current.CancellationToken);
        Assert.Equal(4, audio.FrameCount);
        Assert.All(samples, value => Assert.Equal(0.1f, value));
        var selection = new DecodedMediaTrackSelection(null, "audio");
        var position = await owned.SeekAsync(new DecodedMediaSeekRequest(TimeSpan.FromSeconds(5), selection),
            TestContext.Current.CancellationToken);
        Assert.Equal(selection, position.Selection);
        Assert.Equal(selection, owned.Selection);
        await Task.WhenAll(owned.DisposeAsync().AsTask(), owned.DisposeAsync().AsTask());
        Assert.Equal(1, decoder.Disposals);
        Assert.Equal(1, lifetime.Attempts);
    }

    /// <summary>Malformed input and I/O errors preserve their exact identity without trying an unrelated codec.</summary>
    /// <param name="malformed">Whether to report recognized malformed media instead of an I/O failure.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProviderErrorsNeverFallThrough(bool malformed)
    {
        Exception expected = malformed ? new InvalidDataException("malformed") : new IOException("read failed");
        var lifetime = new DecodedMediaProviderTestLifetime();
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("first", (_, _) => throw expected),
            new DecodedMediaProviderTestProvider("unused",
                (_, _) => throw new InvalidOperationException("Unexpected fallback."))
        ]);
        var failure = await Record.ExceptionAsync(() =>
            chain.OpenAsync(Input(), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.Same(expected, failure);
        Assert.Equal(1, lifetime.Attempts);
    }

    /// <summary>Universal decline and pre-cancellation both retire the transferred input.</summary>
    [Fact]
    public async Task NoProviderAndPreCancellationStillOwnInputOnEntry()
    {
        var empty = new DecodedMediaProviderChain([]);
        var declined = new DecodedMediaProviderTestLifetime();
        await Assert.ThrowsAsync<MediaDecoderProvidersDeclinedException>(() =>
            empty.OpenAsync(Input(), declined, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(1, declined.Attempts);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var canceled = new DecodedMediaProviderTestLifetime();
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            empty.OpenAsync(null!, canceled, cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(1, canceled.Attempts);
    }

    /// <summary>Only complete null admission produces the structured decline while preserving the legacy message and base contract.</summary>
    /// <param name="providerCount">The number of registered providers explicitly declining in order.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task UniversalDeclineHasSpecificTypeAndLegacyMessage(int providerCount)
    {
        var input = Input();
        var calls = new List<int>();
        var providers = Enumerable.Range(0, providerCount).Select(index =>
            new DecodedMediaProviderTestProvider($"provider{index}", (actual, token) =>
            {
                Assert.Same(input, actual);
                Assert.Equal(TestContext.Current.CancellationToken, token);
                calls.Add(index);
                return ValueTask.FromResult<IDecodedMediaDecoder?>(null);
            }));
        var lifetime = new DecodedMediaProviderTestLifetime();
        var chain = new DecodedMediaProviderChain(providers);
        var failure = await Assert.ThrowsAsync<MediaDecoderProvidersDeclinedException>(() =>
            chain.OpenAsync(input, lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.IsAssignableFrom<NotSupportedException>(failure);
        Assert.True(failure.IsFinalChainDecline);
        Assert.Equal("No registered media decoder is available for 'movie.vid'.", failure.Message);
        Assert.Equal(Enumerable.Range(0, providerCount), calls);
        Assert.Equal(1, lifetime.Attempts);
        Assert.False(failure.Data.Contains(DecodedMediaProviderChain.RetirementDataKey));
    }

    /// <summary>A provider's identical-message unsupported error keeps its identity and blocks fallback even if input retirement fails.</summary>
    /// <param name="cleanupFails">Whether the first input release fails and requires an explicit retry.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProviderUnsupportedErrorNeverBecomesUniversalDecline(bool cleanupFails)
    {
        var original = new NotSupportedException("No registered media decoder is available for 'movie.vid'.");
        var cleanup = new IOException("input remains retained");
        var calls = new List<string>();
        var lifetime = new DecodedMediaProviderTestLifetime(attempt =>
        {
            if (cleanupFails && attempt == 1)
            {
                throw cleanup;
            }
        });
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("recognized", (_, _) =>
            {
                calls.Add("recognized");
                throw original;
            }),
            new DecodedMediaProviderTestProvider("unused", (_, _) =>
            {
                calls.Add("unused");
                throw new InvalidOperationException("Unexpected fallback after a provider exception.");
            })
        ]);
        var failure = await Record.ExceptionAsync(() =>
            chain.OpenAsync(Input(), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.Same(original, failure);
        Assert.IsType<NotSupportedException>(failure);
        Assert.Collection(calls, value => Assert.Equal("recognized", value));
        Assert.Equal(1, lifetime.Attempts);
        if (cleanupFails)
        {
            Assert.Same(cleanup, original.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
            var retirement = Assert.IsAssignableFrom<IAsyncDisposable>(
                original.Data[DecodedMediaProviderChain.RetirementDataKey]);
            Assert.Same(lifetime, retirement);
            await retirement.DisposeAsync();
            Assert.Equal(2, lifetime.Attempts);
            Assert.Collection(calls, value => Assert.Equal("recognized", value));
            Assert.Same(cleanup, original.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        }
        else
        {
            Assert.False(original.Data.Contains(DecodedMediaProviderChain.CleanupFailureDataKey));
            Assert.False(original.Data.Contains(DecodedMediaProviderChain.RetirementDataKey));
        }
    }

    /// <summary>Failed retirement does not replace the structured decline and leaves the exact input owner available for retry.</summary>
    [Fact]
    public async Task UniversalDeclineRetainsFailedInputRetirement()
    {
        var cleanup = new IOException("input remains retained");
        var lifetime = new DecodedMediaProviderTestLifetime(attempt =>
        {
            if (attempt == 1)
            {
                throw cleanup;
            }
        });
        var chain = new DecodedMediaProviderChain([]);
        var failure = await Assert.ThrowsAsync<MediaDecoderProvidersDeclinedException>(() =>
            chain.OpenAsync(Input(), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal("No registered media decoder is available for 'movie.vid'.", failure.Message);
        Assert.True(failure.IsFinalChainDecline);
        Assert.Equal(1, lifetime.Attempts);
        Assert.Same(cleanup, failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        var retirement = Assert.IsAssignableFrom<IAsyncDisposable>(
            failure.Data[DecodedMediaProviderChain.RetirementDataKey]);
        Assert.Same(lifetime, retirement);
        await retirement.DisposeAsync();
        Assert.Equal(2, lifetime.Attempts);
        Assert.Same(cleanup, failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        Assert.Same(retirement, failure.Data[DecodedMediaProviderChain.RetirementDataKey]);
    }

    /// <summary>A nested marker remains the provider's exact failure and cannot admit compatibility fallback.</summary>
    /// <param name="sameChain">Whether a composite provider reenters its own chain rather than invoking a separate one.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedProviderDeclineRevokesFallbackWithoutReplacingFailure(bool sameChain)
    {
        var input = Input();
        var outerOwner = new DecodedMediaProviderTestLifetime();
        var nestedOwner = new DecodedMediaProviderTestLifetime();
        var insideNested = false;
        var terminalAtCreation = false;
        var outerFallthrough = 0;
        MediaDecoderProvidersDeclinedException? nestedFailure = null;
        DecodedMediaProviderChain? outer = null;
        var empty = new DecodedMediaProviderChain([]);
        outer = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("composite", async (actual, token) =>
            {
                Assert.Same(input, actual);
                if (insideNested)
                {
                    return null;
                }
                insideNested = true;
                try
                {
                    return await (sameChain ? outer! : empty).OpenAsync(actual, nestedOwner, token);
                }
                catch (MediaDecoderProvidersDeclinedException failure)
                {
                    nestedFailure = failure;
                    terminalAtCreation = failure.IsFinalChainDecline;
                    throw;
                }
                finally
                {
                    insideNested = false;
                }
            }),
            new DecodedMediaProviderTestProvider("later", (_, _) =>
            {
                if (!insideNested)
                {
                    outerFallthrough++;
                }
                return ValueTask.FromResult<IDecodedMediaDecoder?>(null);
            })
        ]);
        var thrown = await Assert.ThrowsAsync<MediaDecoderProvidersDeclinedException>(() =>
            outer.OpenAsync(input, outerOwner, TestContext.Current.CancellationToken).AsTask());
        Assert.Same(nestedFailure, thrown);
        Assert.True(terminalAtCreation);
        Assert.False(thrown.IsFinalChainDecline);
        Assert.Equal("No registered media decoder is available for 'movie.vid'.", thrown.Message);
        Assert.Equal(0, outerFallthrough);
        Assert.Equal(1, nestedOwner.Attempts);
        Assert.Equal(1, outerOwner.Attempts);
    }

    /// <summary>A provider result arriving with cancellation cannot leak either decoder or prepared input.</summary>
    [Fact]
    public async Task CancellationAfterProviderSuccessDisposesDecoderBeforeInput()
    {
        using var cancellation = new CancellationTokenSource();
        var decoder = new DecodedMediaTestDecoder();
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(1, decoder.Disposals));
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("late", (_, token) =>
            {
                Assert.Equal(cancellation.Token, token);
                cancellation.Cancel();
                return ValueTask.FromResult<IDecodedMediaDecoder?>(decoder);
            })
        ]);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            chain.OpenAsync(Input(), lifetime, cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(1, decoder.Disposals);
        Assert.Equal(1, lifetime.Attempts);
    }

    /// <summary>Failed decoder drain retains input and a retryable owner on the original cancellation error.</summary>
    [Fact]
    public async Task FailedCancellationRetirementPreservesInputUntilRetrySucceeds()
    {
        using var cancellation = new CancellationTokenSource();
        var cleanup = new IOException("decoder still has outstanding work");
        var decoder = new DecodedMediaProviderTestDecoder(attempt =>
        {
            if (attempt == 1) throw cleanup;
        });
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(2, decoder.Attempts));
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("late", (_, _) =>
            {
                cancellation.Cancel();
                return ValueTask.FromResult<IDecodedMediaDecoder?>(decoder);
            })
        ]);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            chain.OpenAsync(Input(), lifetime, cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(0, lifetime.Attempts);
        Assert.Same(cleanup, failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        var retained = Assert.IsType<OwnedMediaDecoder>(failure.Data[DecodedMediaProviderChain.RetirementDataKey]);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            retained.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
        await retained.DisposeAsync();
        Assert.Equal(2, decoder.Attempts);
        Assert.Equal(1, lifetime.Attempts);
        await retained.DisposeAsync();
        Assert.Equal(2, decoder.Attempts);
    }

    /// <summary>Input retirement failure can be retried without repeating a successfully completed decoder drain.</summary>
    [Fact]
    public async Task InputReleaseRetryDoesNotDisposeDecoderTwice()
    {
        var decoder = new DecodedMediaTestDecoder();
        var cleanup = new IOException("input release failed");
        var lifetime = new DecodedMediaProviderTestLifetime(attempt =>
        {
            Assert.Equal(1, decoder.Disposals);
            if (attempt == 1) throw cleanup;
        });
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("one", (_, _) => ValueTask.FromResult<IDecodedMediaDecoder?>(decoder))
        ]);
        var owned = await chain.OpenAsync(Input(), lifetime, TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAsync<IOException>(() => owned.DisposeAsync().AsTask());
        Assert.Same(cleanup, failure);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            owned.ReadAudioAsync(new float[2], TestContext.Current.CancellationToken).AsTask());
        await owned.DisposeAsync();
        Assert.Equal(1, decoder.Disposals);
        Assert.Equal(2, lifetime.Attempts);
    }

    /// <summary>An opening failure keeps its exact type while failed input cleanup remains visible and retryable.</summary>
    [Fact]
    public async Task OpeningFailureRetainsFailedInputRetirementWithoutHidingPrimaryError()
    {
        var original = new InvalidDataException("corrupt header");
        var cleanup = new IOException("input remains retained");
        var lifetime = new DecodedMediaProviderTestLifetime(attempt =>
        {
            if (attempt == 1) throw cleanup;
        });
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("broken", (_, _) => throw original)
        ]);
        var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
            chain.OpenAsync(Input(), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.Same(original, failure);
        Assert.Same(cleanup, failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        var retirement =
            Assert.IsAssignableFrom<IAsyncDisposable>(failure.Data[DecodedMediaProviderChain.RetirementDataKey]);
        Assert.Same(lifetime, retirement);
        await retirement.DisposeAsync();
        Assert.Equal(2, lifetime.Attempts);
    }

    /// <summary>A factory that cannot retire a partially opened decoder must keep the prepared input alive through retry.</summary>
    [Fact]
    public async Task FailedPartialFactoryCleanupTransfersItsRetainedDecoderToTheChain()
    {
        var original = new InvalidDataException("priming failed");
        var cleanup = new IOException("partial decoder still active");
        var partial = new DecodedMediaProviderTestDecoder(attempt =>
        {
            if (attempt == 1) throw cleanup;
        });
        original.Data[IMediaDecoderProvider.PartialDecoderDataKey] = partial;
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(2, partial.Attempts));
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("partial", (_, _) => throw original)
        ]);
        var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
            chain.OpenAsync(Input(), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.Same(original, failure);
        Assert.Equal(0, lifetime.Attempts);
        Assert.Same(cleanup, failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        var retirement = Assert.IsType<OwnedMediaDecoder>(failure.Data[DecodedMediaProviderChain.RetirementDataKey]);
        await retirement.DisposeAsync();
        Assert.Equal(1, lifetime.Attempts);
        Assert.Equal(2, partial.Attempts);
    }

    /// <summary>Duplicate or blank registration IDs cannot silently change fallback precedence.</summary>
    [Fact]
    public void InvalidRegistrationsAreRejected()
    {
        var valid = new DecodedMediaProviderTestProvider("same",
            (_, _) => ValueTask.FromResult<IDecodedMediaDecoder?>(null));
        Assert.Throws<ArgumentException>(() => new DecodedMediaProviderChain([valid, valid]));
        Assert.Throws<ArgumentException>(() => new DecodedMediaProviderChain([null!]));
        Assert.Throws<ArgumentException>(() =>
            new DecodedMediaProviderChain([new DecodedMediaProviderTestProvider(" ", (_, _) => default)]));
    }

    /// <summary>Creates portable prepared-file context without opening a file in these ownership-only tests.</summary>
    /// <returns>An immutable input description.</returns>
    private static MediaDecoderInput Input()
    {
        return new MediaDecoderInput(Path.Combine(Path.GetTempPath(), "prepared-media.bin"), "movie.vid");
    }
}
