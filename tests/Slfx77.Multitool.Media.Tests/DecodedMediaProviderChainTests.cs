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

    /// <summary>A partial decoder retires before fallback while the original prepared input remains retained.</summary>
    /// <param name="rejection">The missing or incorrect required soundtrack declaration.</param>
    [Theory]
    [InlineData("missing-audio")]
    [InlineData("unsupported-audio")]
    [InlineData("unselected-audio")]
    [InlineData("wrong-native-id")]
    [InlineData("wrong-codec")]
    [InlineData("native-id-case")]
    [InlineData("codec-case")]
    [InlineData("wrong-selection")]
    public async Task UnqualifiedDecoderRetiresBeforeNextProviderWithoutReleasingInput(string rejection)
    {
        var rejected = ProgramStreamDecoder();
        var tracks = rejected.Description.Tracks.ToList();
        var audio = tracks[1];
        switch (rejection)
        {
            case "missing-audio": tracks.RemoveAt(1); break;
            case "unsupported-audio":
                tracks[1] = audio with { IsSupported = false, UnsupportedReason = "unsupported" }; break;
            case "unselected-audio": rejected.Selection = rejected.Selection with { AudioTrackId = null }; break;
            case "wrong-native-id": tracks[1] = audio with { NativeId = "bd:81" }; break;
            case "wrong-codec": tracks[1] = audio with { Codec = "pcm" }; break;
            case "native-id-case": tracks[1] = audio with { NativeId = "BD:80" }; break;
            case "codec-case": tracks[1] = audio with { Codec = "PS2-ADPCM" }; break;
            case "wrong-selection": rejected.Selection = rejected.Selection with { AudioTrackId = "video" }; break;
            default: throw new ArgumentOutOfRangeException(nameof(rejection));
        }

        rejected.Description = rejected.Description with { Tracks = tracks };
        var accepted = ProgramStreamDecoder();
        var input = Input(PrivateProgramStream());
        var calls = new List<string>();
        var lifetime = new DecodedMediaProviderTestLifetime(_ =>
        {
            Assert.Equal(1, rejected.Disposals);
            Assert.Equal(1, accepted.Disposals);
        });
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("platform-fallback", (actual, _) =>
            {
                Assert.Same(input, actual);
                calls.Add("partial");
                return ValueTask.FromResult<IDecodedMediaDecoder?>(rejected);
            }),
            new DecodedMediaProviderTestProvider("private-audio", (actual, _) =>
            {
                Assert.Same(input, actual);
                Assert.Equal(1, rejected.Disposals);
                Assert.Equal(0, lifetime.Attempts);
                calls.Add("complete");
                return ValueTask.FromResult<IDecodedMediaDecoder?>(accepted);
            })
        ]);
        var owned = await chain.OpenAsync(input, lifetime, TestContext.Current.CancellationToken);
        Assert.Equal(["partial", "complete"], calls);
        Assert.Same(accepted.Description, owned.Description);
        Assert.Equal(0, lifetime.Attempts);
        await owned.DisposeAsync();
        await owned.DisposeAsync();
        Assert.Equal(1, rejected.Disposals);
        Assert.Equal(1, accepted.Disposals);
        Assert.Equal(1, lifetime.Attempts);
    }

    /// <summary>Rejecting every partial decoder produces ordinary final decline only after all decoder lifetimes finish.</summary>
    [Fact]
    public async Task UnqualifiedDecoderWithNoLaterProviderDeclinesAndRetiresInputOnce()
    {
        var decoder = new DecodedMediaTestDecoder();
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(1, decoder.Disposals));
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("partial", (_, _) =>
                ValueTask.FromResult<IDecodedMediaDecoder?>(decoder))
        ]);
        var failure = await Assert.ThrowsAsync<MediaDecoderProvidersDeclinedException>(() =>
            chain.OpenAsync(Input(PrivateProgramStream()), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.True(failure.IsFinalChainDecline);
        Assert.Equal(1, decoder.Disposals);
        Assert.Equal(1, lifetime.Attempts);
        Assert.False(failure.Data.Contains(DecodedMediaProviderChain.RetirementDataKey));
    }

    /// <summary>Failure draining a rejected decoder blocks fallback and retains input until a later explicit retry.</summary>
    [Fact]
    public async Task FailedUnqualifiedDecoderRetirementDoesNotRetryOrFallThrough()
    {
        var cleanup = new IOException("rejected decoder still owns its samples");
        var decoder = new DecodedMediaProviderTestDecoder(attempt =>
        {
            if (attempt == 1)
            {
                throw cleanup;
            }
        });
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(2, decoder.Attempts));
        var laterCalls = 0;
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("partial", (_, _) =>
                ValueTask.FromResult<IDecodedMediaDecoder?>(decoder)),
            new DecodedMediaProviderTestProvider("unused", (_, _) =>
            {
                laterCalls++;
                return ValueTask.FromResult<IDecodedMediaDecoder?>(ProgramStreamDecoder());
            })
        ]);
        var failure = await Assert.ThrowsAsync<IOException>(() =>
            chain.OpenAsync(Input(PrivateProgramStream()), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.Same(cleanup, failure);
        Assert.Equal(1, decoder.Attempts);
        Assert.Equal(0, lifetime.Attempts);
        Assert.Equal(0, laterCalls);
        var retained = Assert.IsType<OwnedMediaDecoder>(failure.Data[DecodedMediaProviderChain.RetirementDataKey]);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            retained.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
        await retained.DisposeAsync();
        await retained.DisposeAsync();
        Assert.Equal(2, decoder.Attempts);
        Assert.Equal(1, lifetime.Attempts);
        Assert.Equal(0, laterCalls);
    }

    /// <summary>Cancellation raised while a rejected decoder drains stops admission without disposing it twice.</summary>
    /// <param name="hasLaterProvider">Whether another provider remains after the rejected decoder.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationDuringUnqualifiedDecoderRetirementStopsFallback(bool hasLaterProvider)
    {
        using var cancellation = new CancellationTokenSource();
        var decoder = new DecodedMediaProviderTestDecoder(_ => cancellation.Cancel());
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(1, decoder.Attempts));
        var providers = new List<IMediaDecoderProvider>
        {
            new DecodedMediaProviderTestProvider("partial", (_, _) =>
                ValueTask.FromResult<IDecodedMediaDecoder?>(decoder))
        };
        if (hasLaterProvider)
        {
            providers.Add(new DecodedMediaProviderTestProvider("unused", (_, _) =>
                throw new InvalidOperationException("Canceled admission continued.")));
        }

        var chain = new DecodedMediaProviderChain(providers);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            chain.OpenAsync(Input(PrivateProgramStream()), lifetime, cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(1, decoder.Attempts);
        Assert.Equal(1, lifetime.Attempts);
        Assert.False(failure.Data.Contains(DecodedMediaProviderChain.RetirementDataKey));
    }

    /// <summary>Final input-release retry never repeats a partial decoder drain that already completed.</summary>
    [Fact]
    public async Task FinalDeclineAfterRejectionRetainsOnlyFailedInputCleanup()
    {
        var decoder = new DecodedMediaTestDecoder();
        var cleanup = new IOException("prepared input remains retained");
        var lifetime = new DecodedMediaProviderTestLifetime(attempt =>
        {
            Assert.Equal(1, decoder.Disposals);
            if (attempt == 1)
            {
                throw cleanup;
            }
        });
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("partial", (_, _) =>
                ValueTask.FromResult<IDecodedMediaDecoder?>(decoder))
        ]);
        var failure = await Assert.ThrowsAsync<MediaDecoderProvidersDeclinedException>(() =>
            chain.OpenAsync(Input(PrivateProgramStream()), lifetime, TestContext.Current.CancellationToken).AsTask());
        Assert.True(failure.IsFinalChainDecline);
        Assert.Equal(1, decoder.Disposals);
        Assert.Equal(1, lifetime.Attempts);
        Assert.Same(cleanup, failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        var retirement = Assert.IsAssignableFrom<IAsyncDisposable>(
            failure.Data[DecodedMediaProviderChain.RetirementDataKey]);
        Assert.Same(lifetime, retirement);
        await retirement.DisposeAsync();
        Assert.Equal(1, decoder.Disposals);
        Assert.Equal(2, lifetime.Attempts);
    }

    /// <summary>Legacy admission without requirements does not start validating metadata that providers previously owned.</summary>
    [Fact]
    public async Task NoRequirementsPreserveExistingNonNullDecoderAdmission()
    {
        var decoder = new DecodedMediaTestDecoder { Description = null!, Selection = null! };
        var lifetime = new DecodedMediaProviderTestLifetime(_ => Assert.Equal(1, decoder.Disposals));
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("legacy", (_, _) =>
                ValueTask.FromResult<IDecodedMediaDecoder?>(decoder))
        ]);
        var owned = await chain.OpenAsync(Input(), lifetime, TestContext.Current.CancellationToken);
        await owned.DisposeAsync();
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

    /// <summary>
    ///     Only complete null admission produces the structured decline while preserving the legacy message and base
    ///     contract.
    /// </summary>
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

    /// <summary>
    ///     A provider's identical-message unsupported error keeps its identity and blocks fallback even if input
    ///     retirement fails.
    /// </summary>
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

    /// <summary>
    ///     Failed retirement does not replace the structured decline and leaves the exact input owner available for
    ///     retry.
    /// </summary>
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
            if (attempt == 1)
            {
                throw cleanup;
            }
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
            if (attempt == 1)
            {
                throw cleanup;
            }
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
            if (attempt == 1)
            {
                throw cleanup;
            }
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
            if (attempt == 1)
            {
                throw cleanup;
            }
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

    /// <summary>
    ///     Partial file/cursor failures retain input and retry only the unfinished resource, preserving the opening
    ///     error.
    /// </summary>
    /// <param name="failureKind">Malformed input, I/O failure, or cancellation with a foreign provider token.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task PartialOwnerFailureRetainsInputAndResumesOrderedRetirement(int failureKind)
    {
        using var cancellation = new CancellationTokenSource();
        Exception original = failureKind switch
        {
            0 => new InvalidDataException("partial cursor priming failed"),
            1 => new IOException("partial file opening failed"),
            2 => new OperationCanceledException(new CancellationToken(true)),
            _ => throw new ArgumentOutOfRangeException(nameof(failureKind))
        };
        var events = new List<string>();
        var cleanup = new IOException("partial cursor remains active");
        var inputCleanup = new IOException("prepared input remains active");
        var partial = new DecodedMediaProviderTestLifetime(attempt =>
        {
            events.Add("partial");
            if (attempt == 1)
            {
                throw cleanup;
            }
        });
        var input = new DecodedMediaProviderTestLifetime(attempt =>
        {
            events.Add("input");
            Assert.Equal(2, partial.Attempts);
            if (attempt == 1)
            {
                throw inputCleanup;
            }
        });
        var provenance = new object();
        original.Data[IMediaDecoderProvider.PartialDecoderDataKey] = partial;
        original.Data["partial-provenance"] = provenance;
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("partial", (_, token) =>
            {
                Assert.Equal(cancellation.Token, token);
                if (failureKind == 2)
                {
                    cancellation.Cancel();
                }

                throw original;
            }),
            new DecodedMediaProviderTestProvider("unused",
                (_, _) => throw new InvalidOperationException("Fallback concealed a partial opening failure."))
        ]);

        var failure =
            await Assert.ThrowsAnyAsync<Exception>(() => chain.OpenAsync(Input(), input, cancellation.Token).AsTask());
        Assert.IsType(original.GetType(), failure);
        if (failure is OperationCanceledException canceled)
        {
            Assert.Equal(cancellation.Token, canceled.CancellationToken);
        }
        else
        {
            Assert.Same(original, failure);
        }

        Assert.Same(provenance, failure.Data["partial-provenance"]);
        Assert.Same(partial, failure.Data[IMediaDecoderProvider.PartialDecoderDataKey]);
        Assert.Same(cleanup, failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey]);
        Assert.Equal("partial", Assert.Single(events));
        Assert.Equal(0, input.Attempts);
        var retirement = Assert.IsType<MediaInputOwner>(failure.Data[DecodedMediaProviderChain.RetirementDataKey]);

        Assert.Same(inputCleanup, await Assert.ThrowsAsync<IOException>(() => retirement.DisposeAsync().AsTask()));
        var expectedAfterInputFailure = new[] { "partial", "partial", "input" };
        Assert.Equal(expectedAfterInputFailure, events);
        await retirement.DisposeAsync();
        await retirement.DisposeAsync();
        var expectedAfterRetry = new[] { "partial", "partial", "input", "input" };
        Assert.Equal(expectedAfterRetry, events);
        Assert.Equal(2, partial.Attempts);
        Assert.Equal(2, input.Attempts);
    }

    /// <summary>Successful partial-resource retirement always precedes input release without concealing opening failure.</summary>
    /// <param name="failureKind">Malformed input, I/O failure, or cancellation with a foreign provider token.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task PartialOwnerRetiresBeforeInputWhenOpeningFails(int failureKind)
    {
        using var cancellation = new CancellationTokenSource();
        Exception original = failureKind switch
        {
            0 => new InvalidDataException("partial cursor priming failed"),
            1 => new IOException("partial file opening failed"),
            2 => new OperationCanceledException(new CancellationToken(true)),
            _ => throw new ArgumentOutOfRangeException(nameof(failureKind))
        };
        var events = new List<string>();
        var partial = new DecodedMediaProviderTestLifetime(_ => events.Add("partial"));
        var input = new DecodedMediaProviderTestLifetime(_ =>
        {
            Assert.Equal(1, partial.Attempts);
            events.Add("input");
        });
        original.Data[IMediaDecoderProvider.PartialDecoderDataKey] = partial;
        var chain = new DecodedMediaProviderChain([
            new DecodedMediaProviderTestProvider("partial", (_, _) =>
            {
                if (failureKind == 2)
                {
                    cancellation.Cancel();
                }

                throw original;
            }),
            new DecodedMediaProviderTestProvider("unused",
                (_, _) => throw new InvalidOperationException("Fallback concealed a partial opening failure."))
        ]);

        var failure =
            await Assert.ThrowsAnyAsync<Exception>(() => chain.OpenAsync(Input(), input, cancellation.Token).AsTask());
        Assert.IsType(original.GetType(), failure);
        if (failure is OperationCanceledException canceled)
        {
            Assert.Equal(cancellation.Token, canceled.CancellationToken);
        }
        else
        {
            Assert.Same(original, failure);
        }

        var expectedRetirement = new[] { "partial", "input" };
        Assert.Equal(expectedRetirement, events);
        Assert.Equal(1, partial.Attempts);
        Assert.Equal(1, input.Attempts);
        Assert.False(failure.Data.Contains(DecodedMediaProviderChain.CleanupFailureDataKey));
        Assert.False(failure.Data.Contains(DecodedMediaProviderChain.RetirementDataKey));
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
    /// <param name="requirements">Optional adapter-established selected-track requirements.</param>
    /// <returns>An immutable input description.</returns>
    private static MediaDecoderInput Input(MediaDecoderRequirements? requirements = null)
    {
        return new MediaDecoderInput(Path.Combine(Path.GetTempPath(), "prepared-media.bin"), "movie.vid",
            requirements: requirements);
    }

    /// <summary>Requires a supported selected picture and exact private soundtrack in the same decoded session.</summary>
    /// <returns>The audiovisual admission requirements.</returns>
    private static MediaDecoderRequirements PrivateProgramStream()
    {
        return new MediaDecoderRequirements([
            new MediaTrackRequirement(DecodedMediaKind.Video, "e0", "mpeg2video"),
            new MediaTrackRequirement(DecodedMediaKind.Audio, "bd:80", "ps2-adpcm")
        ]);
    }

    /// <summary>
    ///     Adapts the existing decoder fixture to a complete private-audio program stream without new test ownership
    ///     types.
    /// </summary>
    /// <returns>A decoder whose selected native identities satisfy the required audio and video pair.</returns>
    private static DecodedMediaTestDecoder ProgramStreamDecoder()
    {
        var decoder = new DecodedMediaTestDecoder();
        decoder.Description = decoder.Description with
        {
            Tracks =
            [
                decoder.Description.Tracks[0] with { NativeId = "e0", Codec = "mpeg2video" },
                decoder.Description.Tracks[1] with { NativeId = "bd:80", Codec = "ps2-adpcm" }
            ]
        };
        return decoder;
    }
}
