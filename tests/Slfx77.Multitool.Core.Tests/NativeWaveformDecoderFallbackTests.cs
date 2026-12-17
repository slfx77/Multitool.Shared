// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Exercises actual independent-waveform routing, catalog alignment and existing source-last owners without
///     native activation.
/// </summary>
public sealed class NativeWaveformDecoderFallbackTests
{
    private static readonly float[] FrenchSamples = [.25f, .5f];
    private static readonly float[] EnglishSamples = [-.25f, -.5f];
    private static readonly float[] ExpectedTimeline = [0, 0, .25f, .5f];
    private static readonly string[] ExpectedOpenHistory = ["native", "ffmpeg", "application"];

    private static readonly string[] ExpectedRetirementHistory =
        ["native", "ffmpeg", "application", "decoder", "source"];

    private static readonly string[] ExpectedNativeRetryHistory = ["native", "native", "source"];
    private static readonly string[] ExpectedDecoderRetirementHistory = ["decoder", "source"];

    /// <summary>A successful native PCM source returns unchanged without consulting any decoded provider.</summary>
    [Fact]
    public async Task NativeSuccessNeverInvokesOptionalProvider()
    {
        List<string> history = [];
        var source = new MediaInputLeaseTestResource("source", history);
        await using var owner = new MediaInputOwner(source);
        var provider = new TestProvider("must-not-open",
            (_, _) => throw new InvalidOperationException("Unexpected fallback."));
        var pcm = new SyntheticWaveformSource(4, (_, _) => .5f, declaredFrames: 4);
        IAudioSource? native = null;
        var track = Audio("native");

        var actual = await NativeWaveformDecoderFallback.OpenAsync(Input(), owner,
            new DecodedMediaProviderChain([provider]), track, [track],
            (lease, _) =>
            {
                native = OwnNativePcm(pcm, lease);
                return ValueTask.FromResult(native);
            }, TestContext.Current.CancellationToken);

        Assert.Same(native, actual);
        Assert.Equal(0, provider.OpenCalls);
        await owner.DisposeAsync();
        Assert.Equal(0, source.Calls);
        await actual.DisposeAsync();
        Assert.Equal(1, pcm.DisposeCalls);
        Assert.Equal(1, source.Calls);
    }

    /// <summary>
    ///     Fallback waits for clean native retirement and maps reordered alternate audio at actual source origin without
    ///     touching playback.
    /// </summary>
    /// <param name="nativeCodec">The codec identity reported by the native catalog.</param>
    /// <param name="decodedCodec">The corresponding codec identity reported by the fallback catalog.</param>
    [Theory]
    [InlineData("AAC", "aac")]
    [InlineData("Vorbis", "vorbis")]
    [InlineData("8D2FD10B-5841-4A6B-8905-588FEC1ADED9", "vorbis")]
    public async Task CleanNativeRefusalUsesOrderedProvidersAndExactOriginalAudioTimeline(
        string nativeCodec, string decodedCodec)
    {
        var token = TestContext.Current.CancellationToken;
        List<string> history = [];
        var source = new MediaInputLeaseTestResource("source", history);
        await using var owner = new MediaInputOwner(source);
        var origin = TimeSpan.FromSeconds(7);
        var decoder = Decoder([Audio("decoded-fr", "fra", decodedCodec), Audio("decoded-en", "eng", decodedCodec)],
            "decoded-en", origin, () => history.Add("decoder"));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var nativeStage = new MediaInputLeaseTestResource("native", history, async _ =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
        });
        var ffmpeg = new TestProvider("ffmpeg", (_, _) =>
        {
            history.Add("ffmpeg");
            return ValueTask.FromResult<IDecodedMediaDecoder?>(null);
        });
        var app = new TestProvider("application", (input, _) =>
        {
            Assert.Equal(Input().PreparedPath, input.PreparedPath);
            Assert.Equal("original.mp3", input.OriginalFileName);
            history.Add("application");
            return ValueTask.FromResult<IDecodedMediaDecoder?>(decoder);
        });
        List<DecodedMediaTrack> nativeTracks =
            [Audio("native-en", "en", nativeCodec), Audio("native-fr", "fr", nativeCodec)];
        var pending = NativeWaveformDecoderFallback.OpenAsync(Input(), owner,
            new DecodedMediaProviderChain([ffmpeg, app]), nativeTracks[1],
            nativeTracks, async (lease, _) =>
            {
                var nativeOwner = new MediaInputOwner(nativeStage, lease);
                await nativeOwner.DisposeAsync();
                throw MissingCodec();
            }, token).AsTask();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            Assert.Equal(0, ffmpeg.OpenCalls);
            Assert.Equal(0, app.OpenCalls);
            nativeTracks.Clear();
            nativeTracks.Add(Audio("replacement", codec: nativeCodec));
        }
        finally
        {
            release.TrySetResult();
        }

        var waveform = await pending.WaitAsync(TimeSpan.FromSeconds(10), token);
        try
        {
            Assert.Equal("decoded-fr", decoder.LastSeek?.Selection.AudioTrackId);
            Assert.Equal(origin, decoder.LastSeek?.Position);
            var samples = new float[4];
            Assert.Equal(4, await waveform.ReadAsync(samples, token));
            Assert.Equal(ExpectedTimeline, samples);
            Assert.Equal(0, await waveform.ReadAsync(samples, token));
            await owner.DisposeAsync();
            Assert.Equal(0, source.Calls);
            Assert.Equal(ExpectedOpenHistory, history);
        }
        finally
        {
            await waveform.DisposeAsync();
        }

        Assert.Equal(ExpectedRetirementHistory, history);
        Assert.Equal(1, decoder.DisposeCalls);
    }

    /// <summary>
    ///     The single source occurrence survives native output-format reporting without changing bytes, origin or
    ///     ownership.
    /// </summary>
    /// <param name="nativeLanguage">The original language reported by Windows.</param>
    /// <param name="decodedLanguage">The equivalent source language reported by the fallback.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData("en-US", "eng-US")]
    public async Task SoleVorbisWaveformPreservesInputOriginAndSourceLastRetirement(
        string? nativeLanguage, string? decodedLanguage)
    {
        var token = TestContext.Current.CancellationToken;
        List<string> history = [];
        var resource = new MediaInputLeaseTestResource("source", history);
        await using var owner = new MediaInputOwner(resource);
        var input = Input();
        var origin = TimeSpan.FromSeconds(7);
        var native = Audio("native", nativeLanguage, "pCm");
        List<DecodedMediaTrack> catalog = [native];
        var decoder = Decoder([Audio("decoded-fr", decodedLanguage, "vOrBiS")], "decoded-fr", origin,
            () => history.Add("decoder"));
        var nativeRetired = false;
        var provider = new TestProvider("application", (observedInput, _) =>
        {
            Assert.Same(input, observedInput);
            Assert.True(nativeRetired);
            return ValueTask.FromResult<IDecodedMediaDecoder?>(decoder);
        });

        var waveform = await NativeWaveformDecoderFallback.OpenAsync(input, owner,
            new DecodedMediaProviderChain([provider]), native, catalog,
            async (lease, _) =>
            {
                await lease.DisposeAsync();
                nativeRetired = true;
                catalog.Clear();
                catalog.Add(Audio("replacement", "fr", "MP3"));
                throw MissingCodec();
            }, token);
        try
        {
            Assert.Equal(1, provider.OpenCalls);
            Assert.Equal("decoded-fr", decoder.LastSeek?.Selection.AudioTrackId);
            Assert.Equal(origin, decoder.LastSeek?.Position);
            var samples = new float[4];
            Assert.Equal(4, await waveform.ReadAsync(samples, token));
            Assert.Equal(ExpectedTimeline, samples);
            Assert.Equal(0, await waveform.ReadAsync(samples, token));
            await owner.DisposeAsync();
            Assert.Equal(0, resource.Calls);
            Assert.Equal(0, decoder.DisposeCalls);
        }
        finally
        {
            await waveform.DisposeAsync();
        }

        Assert.Equal(1, decoder.DisposeCalls);
        Assert.Equal(ExpectedDecoderRetirementHistory, history);
    }

    /// <summary>Incomplete, contradictory or multiple occurrences cannot use the waveform-only output-format exception.</summary>
    /// <param name="difference">The independently invalid source fact or catalog shape.</param>
    [Theory]
    [InlineData("native-extra-audio")]
    [InlineData("native-extra-video")]
    [InlineData("decoded-extra-audio")]
    [InlineData("decoded-extra-video")]
    [InlineData("stale-selection")]
    [InlineData("unsupported")]
    [InlineData("native-no-geometry")]
    [InlineData("decoded-no-geometry")]
    [InlineData("zero-rate")]
    [InlineData("zero-channels")]
    [InlineData("excess-channels")]
    [InlineData("different-rate")]
    [InlineData("different-channels")]
    [InlineData("known-language")]
    [InlineData("different-region")]
    [InlineData("compressed-native")]
    [InlineData("unknown-native")]
    [InlineData("unknown-decoded")]
    [InlineData("other-decoded-codec")]
    public async Task SoleVorbisWaveformRefusesContradictoryOrIncompleteEvidence(string difference)
    {
        List<string> history = [];
        var resource = new MediaInputLeaseTestResource("source", history);
        await using var owner = new MediaInputOwner(resource);
        var native = Audio("native", codec: "PCM");
        var decoded = Audio("decoded", codec: "Vorbis");
        switch (difference)
        {
            case "unsupported":
                decoded = decoded with { IsSupported = false, UnsupportedReason = "Unimplemented source codec." };
                break;
            case "native-no-geometry": native = native with { Audio = null }; break;
            case "decoded-no-geometry": decoded = decoded with { Audio = null }; break;
            case "zero-rate": native = native with { Audio = new DecodedAudioFormat(0, 1) }; break;
            case "zero-channels": native = native with { Audio = new DecodedAudioFormat(1000, 0) }; break;
            case "excess-channels":
                native = native with
                {
                    Audio = new DecodedAudioFormat(1000, AudioWaveformEnvelope.MaximumChannels + 1)
                };
                decoded = decoded with { Audio = native.Audio };
                break;
            case "different-rate": decoded = decoded with { Audio = new DecodedAudioFormat(2000, 1) }; break;
            case "different-channels": decoded = decoded with { Audio = new DecodedAudioFormat(1000, 2) }; break;
            case "known-language": decoded = decoded with { Language = "en" }; break;
            case "different-region":
                native = native with { Language = "en-US" };
                decoded = decoded with { Language = "en-GB" };
                break;
            case "compressed-native": native = native with { Codec = "AAC" }; break;
            case "unknown-native": native = native with { Codec = "unknown" }; break;
            case "unknown-decoded": decoded = decoded with { Codec = "unknown" }; break;
            case "other-decoded-codec": decoded = decoded with { Codec = "Opus" }; break;
        }

        List<DecodedMediaTrack> nativeCatalog = [native];
        List<DecodedMediaTrack> decodedCatalog = [decoded];
        if (difference is "native-extra-audio" or "decoded-extra-audio")
        {
            var target = difference == "native-extra-audio" ? nativeCatalog : decodedCatalog;
            target.Add(Audio("extra", "fr", target[0].Codec));
        }

        if (difference is "native-extra-video" or "decoded-extra-video")
        {
            var target = difference == "native-extra-video" ? nativeCatalog : decodedCatalog;
            target.Add(new DecodedMediaTrack("extra", DecodedMediaKind.Video, "H264", false,
                UnsupportedReason: "Video is not decoded by this waveform fixture."));
        }

        var decoder = Decoder(decodedCatalog, decoded.Id, TimeSpan.Zero, () => history.Add("decoder"));
        var provider = new TestProvider("application", (_, _) => ValueTask.FromResult<IDecodedMediaDecoder?>(decoder));
        var selected = difference == "stale-selection" ? native with { Id = "stale" } : native;
        var failure = await Record.ExceptionAsync(() => NativeWaveformDecoderFallback.OpenAsync(Input(), owner,
            new DecodedMediaProviderChain([provider]), selected, nativeCatalog,
            (lease, _) => FailNativeAsync(lease, MissingCodec()), TestContext.Current.CancellationToken).AsTask());

        if (difference is "unsupported" or "decoded-no-geometry")
        {
            Assert.IsType<ArgumentException>(failure);
        }
        else
        {
            Assert.IsType<NotSupportedException>(failure);
        }

        Assert.Null(decoder.LastSeek);
        Assert.Equal(difference == "stale-selection" ? 0 : 1, provider.OpenCalls);
        Assert.Equal(difference == "stale-selection" ? 0 : 1, decoder.DisposeCalls);
        Assert.Equal(0, resource.Calls);
        await owner.DisposeAsync();
        if (difference == "stale-selection")
        {
            Assert.Equal("source", Assert.Single(history));
        }
        else
        {
            Assert.Equal(ExpectedDecoderRetirementHistory, history);
        }
    }

    /// <summary>
    ///     Ordinary native I/O, corrupt input, ambiguous identity and cancellation preserve the original failure and
    ///     never open providers.
    /// </summary>
    /// <param name="kind">The actual failure category, separate from structured unsupported capability.</param>
    [Theory]
    [InlineData("io")]
    [InlineData("malformed")]
    [InlineData("ambiguous")]
    [InlineData("canceled")]
    public async Task OrdinaryNativeFailureNeverFallsThrough(string kind)
    {
        var token = TestContext.Current.CancellationToken;
        Exception original = kind switch
        {
            "io" => new IOException("Original file read failed."),
            "malformed" => new InvalidDataException("Original media is corrupt."),
            "ambiguous" => new NotSupportedException("Original native catalog is ambiguous."),
            _ => new OperationCanceledException(token)
        };
        await using var owner = new MediaInputOwner(new NativeMediaRetirementTestResource());
        var provider = new TestProvider("must-not-open",
            (_, _) => throw new InvalidOperationException("Unexpected fallback."));
        var track = Audio("native");
        var pending = NativeWaveformDecoderFallback.OpenAsync(Input(), owner, new DecodedMediaProviderChain([provider]),
            track, [track],
            (lease, _) => FailNativeAsync(lease, original), token).AsTask();

        var failure = await Record.ExceptionAsync(() => pending);

        Assert.Same(original, failure);
        Assert.Equal(0, provider.OpenCalls);
        if (failure is OperationCanceledException canceled)
        {
            Assert.Equal(token, canceled.CancellationToken);
        }
    }

    /// <summary>
    ///     A marked native close failure prevents fallback and retains the exact unfinished native stage ahead of source
    ///     release.
    /// </summary>
    [Fact]
    public async Task FailedNativeRetirementBlocksFallbackAndAllowsExplicitSourceLastRetry()
    {
        List<string> history = [];
        var cleanup = new IOException("Original native close refused.");
        var stage = new MediaInputLeaseTestResource("native", history,
            call => call == 1 ? ValueTask.FromException(cleanup) : ValueTask.CompletedTask);
        var source = new MediaInputLeaseTestResource("source", history);
        await using var owner = new MediaInputOwner(source);
        var original = MissingCodec();
        MediaInputOwner? nativeOwner = null;
        var provider = new TestProvider("must-not-open",
            (_, _) => throw new InvalidOperationException("Unsafe fallback."));
        var track = Audio("native");
        var pending = NativeWaveformDecoderFallback.OpenAsync(Input(), owner, new DecodedMediaProviderChain([provider]),
            track, [track],
            async (lease, _) =>
            {
                nativeOwner = new MediaInputOwner(stage, lease);
                try
                {
                    await nativeOwner.DisposeAsync();
                }
                catch (Exception failure)
                {
                    original.Data["NativeFilePcmSource.Retirement"] = nativeOwner;
                    original.Data["NativeFilePcmSource.CleanupFailure"] = failure;
                }

                throw original;
            }, TestContext.Current.CancellationToken).AsTask();
        var observed = await Assert.ThrowsAsync<NativeMediaUnsupportedException>(() => pending);
        Assert.Same(original, observed);
        Assert.Same(cleanup, observed.Data["NativeFilePcmSource.CleanupFailure"]);
        Assert.Same(nativeOwner, observed.Data["NativeFilePcmSource.Retirement"]);
        Assert.Equal(1, stage.Calls);
        Assert.Equal(0, provider.OpenCalls);
        await owner.DisposeAsync();
        Assert.Equal(0, source.Calls);
        await Assert.IsType<MediaInputOwner>(nativeOwner).DisposeAsync();
        Assert.Equal(ExpectedNativeRetryHistory, history);
    }

    /// <summary>An ambiguous complete decoded catalog is rejected and its actual decoder drains before input is released.</summary>
    [Fact]
    public async Task AmbiguousFallbackAudioNeverUsesTheDefaultTrack()
    {
        List<string> history = [];
        var resource = new MediaInputLeaseTestResource("source", history);
        await using var owner = new MediaInputOwner(resource);
        var decoder = Decoder([Audio("decoded-a"), Audio("decoded-b")], "decoded-a", TimeSpan.Zero,
            () => history.Add("decoder"));
        var provider = new TestProvider("application", (_, _) => ValueTask.FromResult<IDecodedMediaDecoder?>(decoder));
        var native = Audio("native-a");
        var pending = NativeWaveformDecoderFallback.OpenAsync(Input(), owner, new DecodedMediaProviderChain([provider]),
            native,
            [native, Audio("native-b")], (lease, _) => FailNativeAsync(lease, MissingCodec()),
            TestContext.Current.CancellationToken).AsTask();

        await Assert.ThrowsAsync<NotSupportedException>(() => pending);

        Assert.Null(decoder.LastSeek);
        Assert.Equal(1, decoder.DisposeCalls);
        await owner.DisposeAsync();
        Assert.Equal(ExpectedDecoderRetirementHistory, history);
    }

    /// <summary>Cancellation following clean native refusal prevents provider admission and preserves the caller token.</summary>
    [Fact]
    public async Task CancellationAfterNativeRefusalDoesNotOpenProviders()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var owner = new MediaInputOwner(new NativeMediaRetirementTestResource());
        var provider = new TestProvider("must-not-open",
            (_, _) => throw new InvalidOperationException("Canceled fallback."));
        var native = Audio("native");
        var pending = NativeWaveformDecoderFallback.OpenAsync(Input(), owner, new DecodedMediaProviderChain([provider]),
            native, [native],
            async (lease, _) =>
            {
                await lease.DisposeAsync();
                await cancellation.CancelAsync();
                throw MissingCodec();
            }, cancellation.Token).AsTask();

        var failure = await Assert.ThrowsAsync<OperationCanceledException>(() => pending);

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(0, provider.OpenCalls);
    }

    /// <summary>Late alignment cannot publish a waveform missing its beginning, and the rejected decoder is retired.</summary>
    [Fact]
    public async Task FallbackMustReachItsActualSourceOrigin()
    {
        await using var owner = new MediaInputOwner(new NativeMediaRetirementTestResource());
        var decoder = Decoder([Audio("decoded")], "decoded", TimeSpan.FromSeconds(7),
            seekOffset: TimeSpan.FromMilliseconds(1));
        var provider = new TestProvider("application", (_, _) => ValueTask.FromResult<IDecodedMediaDecoder?>(decoder));
        var native = Audio("native");
        var pending = NativeWaveformDecoderFallback.OpenAsync(Input(), owner, new DecodedMediaProviderChain([provider]),
            native, [native],
            (lease, _) => FailNativeAsync(lease, MissingCodec()), TestContext.Current.CancellationToken).AsTask();

        await Assert.ThrowsAsync<NotSupportedException>(() => pending);

        Assert.Equal(TimeSpan.FromSeconds(7), decoder.LastSeek?.Position);
        Assert.Equal(1, decoder.DisposeCalls);
    }

    /// <summary>
    ///     An admitted provider's malformed-input error is terminal rather than silently trying another application
    ///     codec.
    /// </summary>
    [Fact]
    public async Task ProviderCorruptionRetainsOriginalFailureAndStopsChain()
    {
        var original = new InvalidDataException("Recognized fallback media is corrupt.");
        await using var owner = new MediaInputOwner(new NativeMediaRetirementTestResource());
        var first = new TestProvider("ffmpeg", (_, _) => throw original);
        var next = new TestProvider("application",
            (_, _) => throw new InvalidOperationException("Unexpected next provider."));
        var native = Audio("native");
        var pending = NativeWaveformDecoderFallback.OpenAsync(Input(), owner,
            new DecodedMediaProviderChain([first, next]), native, [native],
            (lease, _) => FailNativeAsync(lease, MissingCodec()), TestContext.Current.CancellationToken).AsTask();

        Assert.Same(original, await Assert.ThrowsAsync<InvalidDataException>(() => pending));
        Assert.Equal(1, first.OpenCalls);
        Assert.Equal(0, next.OpenCalls);
    }

    /// <summary>Returns stable prepared-file identity without opening an external process or requiring a fixture file.</summary>
    private static MediaDecoderInput Input()
    {
        return new MediaDecoderInput(Path.Combine(Path.GetTempPath(), "waveform-source.bin"), "original.mp3");
    }

    /// <summary>Creates an independently specified positive mono source occurrence whose names differ between backends.</summary>
    private static DecodedMediaTrack Audio(string id, string? language = null, string codec = "AAC")
    {
        return new DecodedMediaTrack(id, DecodedMediaKind.Audio,
            codec, true, Language: language, NativeId: id, Audio: new DecodedAudioFormat(1000, 1));
    }

    /// <summary>Creates one real shared decoder fixture at a nonzero origin with literal alternate-track samples.</summary>
    private static NativeWaveformDecoderFallbackTestDecoder Decoder(IReadOnlyList<DecodedMediaTrack> tracks,
        string initial, TimeSpan origin, Action? dispose = null, TimeSpan seekOffset = default)
    {
        var samples = tracks.ToDictionary(track => track.Id,
            track => track.Id.Contains("fr", StringComparison.Ordinal) ? FrenchSamples : EnglishSamples);
        return new NativeWaveformDecoderFallbackTestDecoder(new DecodedMediaDescription(tracks, origin,
            TimeSpan.FromMilliseconds(4), DecodedMediaSeekKind.Indexed), initial, samples, dispose)
        {
            SeekOffset = seekOffset
        };
    }

    /// <summary>
    ///     Uses actual shared PCM/session/ordered decoder ownership to represent native success without a fake owner
    ///     implementation.
    /// </summary>
    private static DecodedMediaAudioSource OwnNativePcm(IAudioSource pcm, IAsyncDisposable lease)
    {
        return new DecodedMediaAudioSource(new DecodedMediaSession(new OwnedMediaDecoder(
            new PcmDecodedMediaDecoder(pcm, "native", "AAC"), lease)));
    }

#pragma warning disable CA2201 // The classifier must observe an actual COMException carrying the native missing-codec HRESULT.
    /// <summary>Uses the actual structured codec classifier with an original Media Foundation missing-codec error.</summary>
    private static NativeMediaUnsupportedException MissingCodec()
    {
        return Assert.IsType<NativeMediaUnsupportedException>(
            NativeMediaUnsupportedException.TryCreate(4,
                new COMException("Original codec is unavailable.", unchecked((int)0xC00D5212)), "Native refused."));
    }

#pragma warning restore CA2201

    /// <summary>
    ///     Models the native opener's existing ownership contract by retiring its transferred lease before failure
    ///     returns.
    /// </summary>
    private static async ValueTask<IAudioSource> FailNativeAsync(IAsyncDisposable lease, Exception failure)
    {
        await lease.DisposeAsync();
        throw failure;
    }

    /// <summary>Exposes a reusable provider result while all input ownership remains in the actual shared provider chain.</summary>
    /// <param name="id">Stable existing fallback-order identity.</param>
    /// <param name="open">The controlled actual decoder result or original failure.</param>
    private sealed class TestProvider(
        string id,
        Func<MediaDecoderInput, CancellationToken, ValueTask<IDecodedMediaDecoder?>> open) : IMediaDecoderProvider
    {
        /// <summary>Gets the number of real chain admission requests.</summary>
        internal int OpenCalls { get; private set; }

        /// <summary>Gets the invariant registration identity.</summary>
        public string Id => id;

        /// <summary>Records one actual chain invocation before applying the controlled result.</summary>
        public ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
            CancellationToken cancellationToken = default)
        {
            OpenCalls++;
            return open(input, cancellationToken);
        }
    }

#pragma warning disable CA2201 // Exact native HRESULT and operational exception fixtures exercise classifier identity.
    /// <summary>
    ///     Established PCM profile refusal preserves its contextual inner/HRESULT without fabricating a native status or
    ///     missing codec.
    /// </summary>
    [Fact]
    public void ProfileRefusalRetainsOriginalContextAndLegacyFactory()
    {
        var original = new COMException("Original PCM negotiation refused.", unchecked((int)0xC00D36B4));

        var profile =
            NativeMediaUnsupportedException.FromProfileConstraint("float-original", "Profile refused.", original);

        Assert.NotNull(profile);
        Assert.Same(original, profile.InnerException);
        Assert.Equal(original.HResult, profile.ExtendedErrorCode);
        Assert.Equal(0, profile.NativeErrorCode);
        Assert.Equal("float-original", profile.ProfileConstraint);
        Assert.False(profile.IsMissingCodec);
        var metadataOnly = NativeMediaUnsupportedException.FromProfileConstraint("float-original", "Observed refusal.");
        Assert.Equal(0, metadataOnly.NativeErrorCode);
        Assert.Null(metadataOnly.ExtendedErrorCode);
        Assert.False(metadataOnly.IsMissingCodec);
    }

    /// <summary>Operational or unrelated failures cannot be relabeled as output-profile capability refusals.</summary>
    [Fact]
    public void ProfileFactoryDoesNotPromoteOperationalFailures()
    {
        Exception[] original =
        [
            new IOException("I/O"), new InvalidDataException("Corrupt"), new OperationCanceledException(),
            new UnauthorizedAccessException(), new OutOfMemoryException(),
            new COMException("Missing path", unchecked((int)0x80070002)),
            new COMException("Missing directory", unchecked((int)0x80070003)),
            new COMException("Denied", unchecked((int)0x80070005)),
            new COMException("Canceled", unchecked((int)0x80004004)),
            new COMException("Out of memory", unchecked((int)0x8007000E)),
            new COMException("Unrelated native error", unchecked((int)0x80004005))
        ];
        foreach (var failure in original)
        {
            Assert.Null(NativeMediaUnsupportedException.FromProfileConstraint("float-original", "Refused", failure));
        }
    }

#pragma warning restore CA2201
}
