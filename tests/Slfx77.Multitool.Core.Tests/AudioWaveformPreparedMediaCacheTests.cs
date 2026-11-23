using System.Globalization;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies actual persistent cache behavior for compressed audio occurrence and dependency identities.</summary>
public sealed class AudioWaveformPreparedMediaCacheTests
{
    private static readonly string[] ChangedFields =
    [
        "nativeId", "nativeIndex", "codec", "revision", "platform", "rate",
        "channels", "origin", "duration", "unknownDuration", "recipe", "dependency", "source", "path", "occurrence",
        "bytes"
    ];

    /// <summary>Identical bytes survive temporary-file relocation, UI culture changes and regenerated native catalog IDs.</summary>
    [Fact]
    public async Task TemporaryPathsLabelsAndNativeCatalogIdsDoNotChangeIdentity()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "first.mp3");
        var relocated = Path.Combine(folder.Root, "other.tmp");
        await File.WriteAllBytesAsync(path, [1, 2, 3], TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(relocated, [1, 2, 3], TestContext.Current.CancellationToken);
        var track = Track();
        var original = await OpenAsync(Request(folder.Root, path, track));
        Assert.True(original.TryStore(Envelope(), TestContext.Current.CancellationToken));
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var renamed = track with
            {
                Id = "native-item:another-session:audio:2", Label = "Localized audio caption",
                VerifiedCoverage = ["changed report"],
                Audio = new DecodedAudioFormat(1000, 1, ["Localized channel caption"])
            };
            var cached = await OpenAsync(Request(folder.Root, relocated, renamed));
            Assert.NotNull(cached.TryRead(TestContext.Current.CancellationToken));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>Each actual decoding input independently invalidates an otherwise identical stored waveform.</summary>
    [Fact]
    public async Task ContentOccurrenceTimingRecipeAndExplicitDependenciesInvalidate()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "prepared.mp3");
        await File.WriteAllBytesAsync(path, [1, 2, 3], TestContext.Current.CancellationToken);
        var track = Track();
        var source = new AssetReference("archive-a", "audio/voice.mp3", "entry:3");
        var dependency = new AudioWaveformCacheKey([8]);
        var original = await OpenAsync(Request(folder.Root, path, track, dependency: dependency, source: source));
        Assert.True(original.TryStore(Envelope(), TestContext.Current.CancellationToken));
        foreach (var field in ChangedFields)
        {
            var changed = field switch
            {
                "nativeId" => track with { NativeId = "other-stream" },
                "nativeIndex" => track with { NativeIndex = 4 },
                "codec" => track with { Codec = "PCM" },
                "revision" => track with { Revision = "revision-2" },
                "platform" => track with { Platform = "different-platform" },
                "rate" => track with { Audio = new DecodedAudioFormat(2000, 1) },
                "channels" => track with { Audio = new DecodedAudioFormat(1000, 2) },
                _ => track
            };
            var description = Description(changed) with
            {
                TimelineOrigin = field == "origin" ? TimeSpan.FromSeconds(1) : TimeSpan.Zero,
                Duration = field == "unknownDuration" ? null : TimeSpan.FromSeconds(field == "duration" ? 2 : 1)
            };
            var changedSource = field switch
            {
                "source" => new AssetReference("archive-b", source.Path, source.OccurrenceId),
                "path" => new AssetReference(source.SourceId, "audio/other.mp3", source.OccurrenceId),
                "occurrence" => new AssetReference(source.SourceId, source.Path, "entry:4"),
                _ => source
            };
            if (field == "bytes")
            {
                await File.WriteAllBytesAsync(path, [1, 2, 4], TestContext.Current.CancellationToken);
            }

            var request = Request(folder.Root, path, changed, description,
                field == "recipe" ? "decoder-v2" : "decoder-v1",
                field == "dependency" ? new AudioWaveformCacheKey([9]) : dependency, changedSource);
            var entry = await OpenAsync(request);
            Assert.Null(entry.TryRead(TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Deferred hashing uses the validated metadata snapshot, not subsequently replaced caller catalog elements.</summary>
    [Fact]
    public async Task MetadataIsCopiedBeforeDeferredHashing()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "prepared.mp3");
        await File.WriteAllBytesAsync(path, [1, 2, 3], TestContext.Current.CancellationToken);
        var track = Track();
        var original = await OpenAsync(Request(folder.Root, path, track));
        Assert.True(original.TryStore(Envelope(), TestContext.Current.CancellationToken));
        DecodedMediaTrack[] tracks = [track];
        var request = Request(folder.Root, path, track, Description(track) with { Tracks = tracks });
        tracks[0] = track with { NativeId = "replacement" };
        var entry = await OpenAsync(request);
        Assert.NotNull(entry.TryRead(TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Dependency identity is optional work; unavailable fingerprints disable persistence and cancellation still
    ///     propagates.
    /// </summary>
    [Fact]
    public async Task RuntimeFingerprintRunsOnlyOnWorkerAndCanDeclinePersistence()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = Path.Combine(folder.Root, "waveforms");
        var path = Path.Combine(folder.Root, "does-not-need-to-exist.mp3");
        var track = Track();
        var calls = 0;
        var request = AudioWaveformCacheRequest.FromPreparedMediaFile(cache, path, track, Description(track),
            "decoder-v1", _ =>
            {
                calls++;
                throw new NotSupportedException("Complete decoder identity is unavailable.");
            });
        Assert.Equal(0, calls);
        Assert.False(Directory.Exists(cache));
        Assert.Null(await request.OpenAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
        Assert.Equal("Complete decoder identity is unavailable.", request.LastError);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var canceledRequest = AudioWaveformCacheRequest.FromPreparedMediaFile(cache, path, track, Description(track),
            "decoder-v1", _ =>
            {
                canceled.Cancel();
                return ValueTask.FromResult(new AudioWaveformCacheKey([1]));
            });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            canceledRequest.OpenAsync(canceled.Token).AsTask());
        Assert.Null(canceledRequest.LastError);
    }

    /// <summary>Stable adapter identities remain distinct, and legacy file-only keys cannot alias occurrence-aware identities.</summary>
    [Fact]
    public async Task StableAdapterFallbackAndLegacyKeysRemainDistinct()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "prepared.mp3");
        await File.WriteAllBytesAsync(path, [1, 2, 3], TestContext.Current.CancellationToken);
        var track = Track() with { Id = "audio:a", NativeId = null };
        var original = await OpenAsync(Request(folder.Root, path, track));
        Assert.True(original.TryStore(Envelope(), TestContext.Current.CancellationToken));
        var changed = await OpenAsync(Request(folder.Root, path, track with { Id = "audio:b" }));
        Assert.Null(changed.TryRead(TestContext.Current.CancellationToken));
        var legacy =
            await OpenAsync(AudioWaveformCacheRequest.FromPreparedFile(Path.Combine(folder.Root, "waveforms"), path,
                "decoder-v1"));
        Assert.Null(legacy.TryRead(TestContext.Current.CancellationToken));
    }

    /// <summary>Missing, duplicate, foreign or transient identities are refused before optional storage is opened.</summary>
    [Fact]
    public void InvalidSelectedIdentitiesCannotCreatePersistentRequests()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "prepared.mp3");
        var track = Track();
        Assert.Throws<ArgumentException>(() =>
            Request(folder.Root, path, track, Description(track) with { Tracks = [] }));
        Assert.Throws<ArgumentException>(() =>
            Request(folder.Root, path, track, Description(track) with { Tracks = [track, track] }));
        Assert.Throws<ArgumentException>(() => Request(folder.Root, path, track,
            Description(track) with { Tracks = [track, track with { Id = "another-catalog-id" }] }));
        Assert.Throws<ArgumentException>(() =>
            Request(folder.Root, path, track with { Codec = "PCM" }, Description(track)));
        Assert.Throws<ArgumentException>(() => Request(folder.Root, path, track with { NativeId = null }));
        Assert.Throws<ArgumentException>(() =>
            Request(folder.Root, path, track with { NativeId = @"C:\temporary\audio.mp3" }));
        Assert.Throws<ArgumentException>(() =>
            Request(folder.Root, path, track, Description(track) with { Duration = TimeSpan.FromTicks(-1) }));
    }

    /// <summary>Creates a request using the same optional dependency and source-reference seams exposed to applications.</summary>
    private static AudioWaveformCacheRequest Request(string root, string path, DecodedMediaTrack track,
        DecodedMediaDescription? description = null, string recipe = "decoder-v1",
        AudioWaveformCacheKey? dependency = null,
        AssetReference? source = null)
    {
        return AudioWaveformCacheRequest.FromPreparedMediaFile(Path.Combine(root, "waveforms"),
            path, track, description ?? Description(track), recipe,
            dependency is null ? null : _ => ValueTask.FromResult(dependency!), sourceReference: source);
    }

    /// <summary>Opens the actual persistent cache entry with the test's cancellation lifetime.</summary>
    private static async Task<AudioWaveformCacheEntry> OpenAsync(AudioWaveformCacheRequest request)
    {
        return Assert.IsType<AudioWaveformCacheEntry>(await request.OpenAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Creates complete original occurrence metadata with a deliberately volatile catalog identifier.</summary>
    private static DecodedMediaTrack Track()
    {
        return new DecodedMediaTrack("native-item:old-session:audio:0", DecodedMediaKind.Audio, "AAC", true,
            NativeIndex: 0, NativeId: "stream:1", Language: "en", Revision: "revision-1", Platform: "windows",
            Audio: new DecodedAudioFormat(1000, 1));
    }

    /// <summary>Provides original media timing independently of any player position.</summary>
    private static DecodedMediaDescription Description(DecodedMediaTrack track)
    {
        return new DecodedMediaDescription([track], TimeSpan.Zero, TimeSpan.FromSeconds(1),
            DecodedMediaSeekKind.Indexed);
    }

    /// <summary>Provides one valid final envelope so these tests isolate identity rather than codec implementation.</summary>
    private static AudioWaveformEnvelope Envelope()
    {
        return new AudioWaveformEnvelope(1000, 1, 1, 1, 1, true, 0, 0, [new AudioWaveformPeak(-.25f, .5f)]);
    }
}
