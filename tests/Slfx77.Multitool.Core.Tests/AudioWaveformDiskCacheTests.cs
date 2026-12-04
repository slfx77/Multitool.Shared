using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks completed waveform persistence, untrusted file validation, bounded storage and cancellation.</summary>
public sealed class AudioWaveformDiskCacheTests
{
    /// <summary>Restarting preserves individual channels, actual coverage, sanitation counts and inaccurate declarations.</summary>
    /// <param name="declaredFrames">The original decoder declaration, including unknown and mismatched lengths.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(5L)]
    [InlineData(999L)]
    public void ReopenedCachePreservesCompleteEnvelope(long? declaredFrames)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = Key("stereo-with-partial-final-bin");
        var expected = Envelope(declaredFrames);
        Assert.True(
            new AudioWaveformDiskCache(folder.Root).TryStore(key, expected, TestContext.Current.CancellationToken));

        var reopened = new AudioWaveformDiskCache(folder.Root);
        var actual = Assert.IsType<AudioWaveformEnvelope>(reopened.TryRead(key, TestContext.Current.CancellationToken));

        AssertEnvelope(expected, actual);
        Assert.NotSame(expected, actual);
        Assert.NotSame(actual, reopened.TryRead(key, TestContext.Current.CancellationToken));
        Assert.Null(reopened.LastError);
    }

    /// <summary>A reader that denies marker replacement can cancel its wait and recover the original envelope.</summary>
    [Fact]
    public void HeldShardMarkerObservesCancellationAndPreservesWaveform()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The test exercises Windows delete sharing during rename.");
        using var folder = new ThumbnailCacheTestDirectory();
        var token = TestContext.Current.CancellationToken;
        var key = Key("reader-without-delete-sharing");
        var expected = Envelope(null);
        Assert.True(new AudioWaveformDiskCache(folder.Root).TryStore(key, expected, token));
        var reopened = new AudioWaveformDiskCache(folder.Root);
        var marker = Path.Combine(Path.GetDirectoryName(Entry(folder.Root, key))!, ".state");

        using (File.OpenRead(marker))
        using (var canceled = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            canceled.CancelAfter(TimeSpan.FromMilliseconds(100));
            Assert.ThrowsAny<OperationCanceledException>(() => reopened.TryRead(key, canceled.Token));
        }

        AssertEnvelope(expected, Assert.IsType<AudioWaveformEnvelope>(reopened.TryRead(key, token)));
    }

    /// <summary>An empty successful decode is a cacheable result, including an initially unknown or wrong duration.</summary>
    /// <param name="declaredFrames">The decoder's initial length before an empty successful decode.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(9L)]
    public void EmptyFinalEnvelopeRoundTrips(long? declaredFrames)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = Key("empty");
        var expected = new AudioWaveformEnvelope(48000, 2, declaredFrames, 0, 512, true, 0, 0, []);
        Assert.True(
            new AudioWaveformDiskCache(folder.Root).TryStore(key, expected, TestContext.Current.CancellationToken));

        AssertEnvelope(expected, Assert.IsType<AudioWaveformEnvelope>(
            new AudioWaveformDiskCache(folder.Root).TryRead(key, TestContext.Current.CancellationToken)));
    }

    /// <summary>Progress snapshots never create an entry or replace an existing complete result.</summary>
    [Fact]
    public void NonFinalEnvelopeIsRefusedWithoutChangingCompleteResult()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new AudioWaveformDiskCache(folder.Root);
        var key = Key("progress-is-not-final");
        var progress = Envelope(null, false);
        Assert.False(cache.TryStore(key, progress, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.wave", SearchOption.AllDirectories));
        Assert.True(cache.TryStore(key, Envelope(null), TestContext.Current.CancellationToken));
        var bytes = File.ReadAllBytes(Entry(folder.Root, key));

        Assert.False(cache.TryStore(key, progress, TestContext.Current.CancellationToken));

        Assert.Equal(bytes, File.ReadAllBytes(Entry(folder.Root, key)));
        Assert.True(cache.TryRead(key, TestContext.Current.CancellationToken)!.IsFinal);
    }

    /// <summary>Corrupt files are discarded before allocating from untrusted dimensions, even with a recomputed checksum.</summary>
    /// <param name="damage">The file invariant to violate without changing the valid original source envelope.</param>
    [Theory]
    [InlineData("truncated")]
    [InlineData("trailing")]
    [InlineData("checksum")]
    [InlineData("identity")]
    [InlineData("sample-rate")]
    [InlineData("channels")]
    [InlineData("coverage")]
    [InlineData("bins")]
    [InlineData("declaration")]
    [InlineData("bin-width")]
    [InlineData("sanitation")]
    [InlineData("nonfinal")]
    [InlineData("reserved")]
    [InlineData("peak")]
    public void CorruptEntryIsMissAndCanBeRegenerated(string damage)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new AudioWaveformDiskCache(folder.Root);
        var key = Key("corruption");
        var expected = Envelope(5);
        Assert.True(cache.TryStore(key, expected, TestContext.Current.CancellationToken));
        var path = Entry(folder.Root, key);
        var bytes = File.ReadAllBytes(path);
        Damage(bytes, damage);
        if (damage == "truncated")
        {
            bytes = bytes[..20];
        }
        else if (damage == "trailing")
        {
            bytes = [.. bytes, 0];
        }

        File.WriteAllBytes(path, bytes);

        Assert.Null(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(path));
        Assert.True(cache.TryStore(key, expected, TestContext.Current.CancellationToken));
        AssertEnvelope(expected,
            Assert.IsType<AudioWaveformEnvelope>(cache.TryRead(key, TestContext.Current.CancellationToken)));
    }

    /// <summary>Changing a source, decoder, track, loop, sound bank or envelope recipe cannot reuse an older envelope.</summary>
    /// <param name="changedField">The independent decoding or aggregation input changed by this case.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void CompleteIdentityInvalidatesDifferentInputs(int changedField)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var fields = new[]
            { "source-content", "decoder-revision", "track", "loop-count", "sound-bank-content", "bin-recipe" };
        var original = CompleteKey(fields);
        var cache = new AudioWaveformDiskCache(folder.Root);
        Assert.True(cache.TryStore(original, Envelope(null), TestContext.Current.CancellationToken));
        fields[changedField] += "-changed";

        Assert.Null(cache.TryRead(CompleteKey(fields), TestContext.Current.CancellationToken));
        Assert.NotNull(cache.TryRead(original, TestContext.Current.CancellationToken));
    }

    /// <summary>Separate catalogs honor a persisted read's recency and one combined byte limit.</summary>
    [Fact]
    public void TwoInstancesApplyByteQuotaAndPersistedRecency()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        const long budget = 1024 + 16 * 400;
        var first = new AudioWaveformDiskCache(folder.Root, budget);
        var second = new AudioWaveformDiskCache(folder.Root, budget);
        var keys = SameShardKeys(3);
        Assert.True(first.TryStore(keys[0], Envelope(null), TestContext.Current.CancellationToken));
        Assert.True(first.TryStore(keys[1], Envelope(null), TestContext.Current.CancellationToken));
        Assert.NotNull(second.TryRead(keys[0], TestContext.Current.CancellationToken));

        Assert.True(first.TryStore(keys[2], Envelope(null), TestContext.Current.CancellationToken));

        Assert.NotNull(second.TryRead(keys[0], TestContext.Current.CancellationToken));
        Assert.Null(second.TryRead(keys[1], TestContext.Current.CancellationToken));
        Assert.NotNull(second.TryRead(keys[2], TestContext.Current.CancellationToken));
        Assert.InRange(folder.TotalBytes(), 1, budget);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>Another cache instance cannot bypass the entry bound when byte capacity remains.</summary>
    [Fact]
    public void TwoInstancesApplyEntryQuota()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var first = new AudioWaveformDiskCache(folder.Root, maximumEntries: 16);
        var second = new AudioWaveformDiskCache(folder.Root, maximumEntries: 16);
        var keys = SameShardKeys(2);
        Assert.True(first.TryStore(keys[0], Envelope(null), TestContext.Current.CancellationToken));

        Assert.True(second.TryStore(keys[1], Envelope(null), TestContext.Current.CancellationToken));

        Assert.Null(first.TryRead(keys[0], TestContext.Current.CancellationToken));
        Assert.NotNull(first.TryRead(keys[1], TestContext.Current.CancellationToken));
        Assert.Single(Directory.EnumerateFiles(folder.Root, "*.wave", SearchOption.AllDirectories));
    }

    /// <summary>Entries larger than one shard are refused without evicting an existing complete envelope.</summary>
    [Fact]
    public void OversizedEnvelopeDoesNotEvictExistingEntry()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        const long budget = 1024 + 16 * 200;
        var cache = new AudioWaveformDiskCache(folder.Root, budget);
        var keys = SameShardKeys(2);
        var existing = Envelope(null);
        Assert.True(cache.TryStore(keys[0], existing, TestContext.Current.CancellationToken));
        var large = new AudioWaveformEnvelope(48000, 2, null, 100, 1, true, 0, 0, new AudioWaveformPeak[200]);

        Assert.False(cache.TryStore(keys[1], large, TestContext.Current.CancellationToken));

        AssertEnvelope(existing,
            Assert.IsType<AudioWaveformEnvelope>(cache.TryRead(keys[0], TestContext.Current.CancellationToken)));
        Assert.Throws<InvalidDataException>(() => new AudioWaveformDiskCache(folder.Root, budget + 1));
    }

    /// <summary>Repeated identical keys retain the first complete result rather than replacing its metadata or channels.</summary>
    [Fact]
    public void SameKeyStoreRetainsOriginalCompleteResult()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = Key("idempotent");
        var cache = new AudioWaveformDiskCache(folder.Root);
        var original = Envelope(null);
        Assert.True(cache.TryStore(key, original, TestContext.Current.CancellationToken));

        Assert.True(cache.TryStore(key, new AudioWaveformEnvelope(8000, 1, 0, 0, 1, true, 0, 0, []),
            TestContext.Current.CancellationToken));

        AssertEnvelope(original,
            Assert.IsType<AudioWaveformEnvelope>(cache.TryRead(key, TestContext.Current.CancellationToken)));
    }

    /// <summary>Pre-canceled calls preserve existing bytes and do not create a new cache directory.</summary>
    [Fact]
    public void PreCanceledOperationsPreserveStorage()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new AudioWaveformDiskCache(folder.Root);
        var key = Key("cancel-existing");
        Assert.True(cache.TryStore(key, Envelope(null), TestContext.Current.CancellationToken));
        var path = Entry(folder.Root, key);
        var original = File.ReadAllBytes(path);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var newDirectory = Path.Combine(folder.Root, "not-created");

        Assert.ThrowsAny<OperationCanceledException>(() =>
            new AudioWaveformDiskCache(newDirectory, cancellationToken: canceled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => cache.TryRead(key, canceled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => cache.TryStore(key, Envelope(null), canceled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => cache.Clear(canceled.Token));

        Assert.False(Directory.Exists(newDirectory));
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    /// <summary>Canceling a writer blocked behind the shard lease leaves prior bytes and metadata usable.</summary>
    [Fact]
    public void CancellationWhileWaitingPreservesPriorEntry()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new AudioWaveformDiskCache(folder.Root);
        var key = Key("blocked-writer");
        Assert.True(cache.TryStore(key, Envelope(null), TestContext.Current.CancellationToken));
        var path = Entry(folder.Root, key);
        var original = File.ReadAllBytes(path);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using (var held = new FileStream(Path.Combine(Path.GetDirectoryName(path)!, ".lease"),
                   FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(50));
            Assert.ThrowsAny<OperationCanceledException>(() => cache.TryStore(key, Envelope(null), cancellation.Token));
        }

        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.NotNull(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>Clearing affects owned waveform entries while preserving caller snapshots and unrelated files.</summary>
    [Fact]
    public void ClearPreservesUnrelatedFilesAndPublishedEnvelope()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new AudioWaveformDiskCache(folder.Root);
        var key = Key("clear");
        var expected = Envelope(null);
        Assert.True(cache.TryStore(key, expected, TestContext.Current.CancellationToken));
        var retained = cache.TryRead(key, TestContext.Current.CancellationToken)!;
        var unrelated = Path.Combine(Path.GetDirectoryName(Entry(folder.Root, key))!, "source.wav");
        File.WriteAllText(unrelated, "retained-source");

        cache.Clear(TestContext.Current.CancellationToken);

        Assert.Null(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.Equal("retained-source", File.ReadAllText(unrelated));
        AssertEnvelope(expected, retained);
    }

    /// <summary>Creates a small stereo envelope with unequal channel peaks and a partial final bin.</summary>
    private static AudioWaveformEnvelope Envelope(long? declaredFrames, bool isFinal = true)
    {
        return new AudioWaveformEnvelope(48000, 2, declaredFrames, 5, 3, isFinal, 1, 2,
        [
            new AudioWaveformPeak(-1, 0.5f), new AudioWaveformPeak(-0.25f, 0.75f), new AudioWaveformPeak(0.125f, 0.25f),
            new AudioWaveformPeak(-0.5f, -0.125f)
        ]);
    }

    /// <summary>Compares all persisted metadata, channel peaks and per-bin frame coverage.</summary>
    private static void AssertEnvelope(AudioWaveformEnvelope expected, AudioWaveformEnvelope actual)
    {
        Assert.Equal(expected.SampleRate, actual.SampleRate);
        Assert.Equal(expected.Channels, actual.Channels);
        Assert.Equal(expected.DeclaredFrameCount, actual.DeclaredFrameCount);
        Assert.Equal(expected.ProcessedFrames, actual.ProcessedFrames);
        Assert.Equal(expected.FramesPerBin, actual.FramesPerBin);
        Assert.Equal(expected.IsFinal, actual.IsFinal);
        Assert.Equal(expected.NonFiniteSamples, actual.NonFiniteSamples);
        Assert.Equal(expected.ClippedSamples, actual.ClippedSamples);
        Assert.Equal(expected.TotalFrames, actual.TotalFrames);
        Assert.Equal(expected.HasFrameCountMismatch, actual.HasFrameCountMismatch);
        Assert.Equal(expected.BinCount, actual.BinCount);
        for (var bin = 0; bin < expected.BinCount; bin++)
        {
            Assert.Equal(expected.GetBinFrameCount(bin), actual.GetBinFrameCount(bin));
            for (var channel = 0; channel < expected.Channels; channel++)
            {
                Assert.Equal(expected.GetPeak(bin, channel), actual.GetPeak(bin, channel));
            }
        }
    }

    /// <summary>Creates an identity using invariant fixture bytes.</summary>
    private static AudioWaveformCacheKey Key(string value)
    {
        return new AudioWaveformCacheKey(Encoding.UTF8.GetBytes(value));
    }

    /// <summary>Encodes independent fields unambiguously before constructing a full waveform identity.</summary>
    private static AudioWaveformCacheKey CompleteKey(IEnumerable<string> fields)
    {
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, Encoding.UTF8, true))
        {
            foreach (var field in fields)
            {
                var value = Encoding.UTF8.GetBytes(field);
                writer.Write(value.Length);
                writer.Write(value);
            }
        }

        return new AudioWaveformCacheKey(bytes.ToArray());
    }

    /// <summary>Finds distinct identities assigned to one quota shard.</summary>
    private static AudioWaveformCacheKey[] SameShardKeys(int count)
    {
        var result = new List<AudioWaveformCacheKey>();
        for (var index = 0; result.Count < count; index++)
        {
            var key = Key("waveform-" + index.ToString(CultureInfo.InvariantCulture));
            if (Convert.ToByte(key.Digest[..2], 16) % 16 == 0)
            {
                result.Add(key);
            }
        }

        return result.ToArray();
    }

    /// <summary>Finds exactly one published waveform file without relying on a platform path separator.</summary>
    private static string Entry(string directory, AudioWaveformCacheKey key)
    {
        return Directory.EnumerateFiles(directory, key.Digest + ".wave", SearchOption.AllDirectories).Single();
    }

    /// <summary>Corrupts one version-one file invariant and recomputes integrity for metadata validation cases.</summary>
    private static void Damage(byte[] bytes, string damage)
    {
        switch (damage)
        {
            case "truncated":
            case "trailing": return;
            case "checksum":
                bytes[^1] ^= 255;
                return;
            case "identity": bytes[8] ^= 255; break;
            case "sample-rate": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40, 4), 0); break;
            case "channels": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(44, 4), int.MaxValue); break;
            case "coverage": BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(56, 8), long.MaxValue); break;
            case "bins": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(88, 4), int.MaxValue); break;
            case "declaration": BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(48, 8), -2); break;
            case "bin-width": BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(64, 8), 0); break;
            case "sanitation": BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(72, 8), long.MaxValue); break;
            case "nonfinal": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(92, 4), 0); break;
            case "reserved": bytes[96] = 1; break;
            case "peak": BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(144, 4), float.NaN); break;
            default: throw new ArgumentOutOfRangeException(nameof(damage));
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(bytes.AsSpan(0, 112));
        hash.AppendData(bytes.AsSpan(144));
        hash.GetHashAndReset().CopyTo(bytes, 112);
    }
}
