using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Exercises bounded real content reads, immutable probe inputs, explicit registration and adversarial
///     recognition.
/// </summary>
public sealed class ModelSourceProbeTests
{
    /// <summary>A logical multi-terabyte input is probed in bounded chunks without seeking, full allocation or owner disposal.</summary>
    [Fact]
    public async Task HugeNonSeekableSourceStopsAtInclusiveContentBudget()
    {
        await using var source = new ProbeSource(long.MaxValue, 1000);
        var occurrence = new AssetReference(source.Id, "models/same.nif", "slot:12;language=1033");
        var item = new ModelSourceItem(source, new AssetEntry(occurrence, long.MaxValue));
        var candidate = await ModelSourceCandidate.CreateAsync(item, TestContext.Current.CancellationToken);

        Assert.Equal(ModelSourceCandidate.MaximumProbeBytes, candidate.ContentLength);
        Assert.Equal(ModelSourceCandidate.MaximumProbeBytes, source.Input.BytesRead);
        Assert.InRange(source.Input.MaximumRequest, 1, ModelSourceCandidate.MaximumProbeBytes);
        Assert.Equal(long.MaxValue, candidate.Length);
        Assert.False(candidate.IsComplete);
        Assert.Same(occurrence, candidate.Reference);
        Assert.Same(occurrence, source.OpenedReference);
        Assert.Equal(TestContext.Current.CancellationToken, source.OpenedToken);
        Assert.Equal(1, source.Input.Disposals);
        Assert.Equal(0, source.Disposals);
        Assert.True(candidate.Content[..4].SequenceEqual("MDL1"u8));
    }

    /// <summary>EOF-short metadata never produces padded zero bytes or content evidence beyond actual bytes.</summary>
    [Fact]
    public async Task ShortEofPreservesActualCountSeparatelyFromDeclaredLength()
    {
        await using var source = new ProbeSource(3, 2);
        var item = new ModelSourceItem(source, new AssetEntry(new AssetReference(source.Id, "fake.nif"), 4096));
        var candidate = await ModelSourceCandidate.CreateAsync(item, TestContext.Current.CancellationToken);
        Assert.Equal(3, candidate.ContentLength);
        Assert.Equal(4096, candidate.Length);
        Assert.True(candidate.IsComplete);
        Assert.True(candidate.Content.SequenceEqual("MDL"u8));
        var reader = new ProbeReader("test.model", _ => Supported());
        Assert.Throws<InvalidDataException>(() =>
            new ModelSourceRegistry([reader], TestContext.Current.CancellationToken)
                .Probe(candidate, TestContext.Current.CancellationToken));
        Assert.Equal(1, source.Input.Disposals);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>A capped prefix never treats stale declared length as observed EOF and never reads a forbidden extra byte.</summary>
    [Fact]
    public async Task CappedPrefixDoesNotInferCompletenessFromDeclaredLength()
    {
        await using var source = new ProbeSource(ModelSourceCandidate.MaximumProbeBytes + 100L, 1024);
        var item = new ModelSourceItem(source, new AssetEntry(new AssetReference(source.Id, "file.bin"),
            ModelSourceCandidate.MaximumProbeBytes));
        var candidate = await ModelSourceCandidate.CreateAsync(item, TestContext.Current.CancellationToken);
        Assert.Equal(ModelSourceCandidate.MaximumProbeBytes, candidate.ContentLength);
        Assert.Equal(ModelSourceCandidate.MaximumProbeBytes, source.Input.BytesRead);
        Assert.Equal(ModelSourceCandidate.MaximumProbeBytes, candidate.Length);
        Assert.False(candidate.IsComplete);
    }

    /// <summary>
    ///     Candidate construction owns bytes, preserves occurrence identity and rejects an oversized prefix before
    ///     copying it.
    /// </summary>
    [Fact]
    public void CandidateOwnsPrefixAndRejectsOversizedContent()
    {
        var occurrence = new AssetReference("source", "Models/Same.NIF", " Row:9 ");
        var entry = new AssetEntry(occurrence, null, Provenance: "language=1041");
        byte[] bytes = [77, 68, 76, 49];
        var candidate = new ModelSourceCandidate(entry, bytes);
        Array.Fill(bytes, (byte)0);
        Assert.True(candidate.Content.SequenceEqual("MDL1"u8));
        Assert.Same(entry, candidate.Entry);
        Assert.Same(occurrence, candidate.Reference);
        Assert.Equal(" Row:9 ", candidate.Reference.OccurrenceId);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelSourceCandidate(entry,
            new byte[ModelSourceCandidate.MaximumProbeBytes + 1]));
        Assert.Throws<ArgumentException>(() => new ModelSourceCandidate(entry with { Length = -1 }, []));
    }

    /// <summary>Cancellation after an ignored-token read is preserved and still closes only the opened probe stream.</summary>
    [Fact]
    public async Task CancellationDuringReadClosesProbeAndPreservesToken()
    {
        using var cancellation = new CancellationTokenSource();
        await using var source = new ProbeSource(100_000, 1024, cancellation.Cancel);
        var item = new ModelSourceItem(source, new AssetEntry(new AssetReference(source.Id, "file.nif"), null));
        var error = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await ModelSourceCandidate.CreateAsync(item, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(1024, source.Input.BytesRead);
        Assert.Equal(1, source.Input.Disposals);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>An already-canceled plan never opens its exact source occurrence.</summary>
    [Fact]
    public async Task PreCanceledProbeDoesNotOpenSource()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await using var source = new ProbeSource(4, 4);
        var item = new ModelSourceItem(source, new AssetEntry(new AssetReference(source.Id, "file.nif"), null));
        var error = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await ModelSourceCandidate.CreateAsync(item, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Null(source.OpenedReference);
        Assert.Equal(0, source.Input.Disposals);
    }

    /// <summary>Suffix-matching junk is not recognized while valid bytes without a familiar suffix can select a reader.</summary>
    [Fact]
    public void ContentRecognitionDoesNotDependOnExtension()
    {
        var registry = new ModelSourceRegistry([
                new ProbeReader("test.model", candidate =>
                    candidate.Content.StartsWith("MDL1"u8) ? Supported() : ModelProbeResult.NotAModel)
            ],
            TestContext.Current.CancellationToken);
        Assert.Equal(ModelSourceSelectionKind.NotAModel,
            registry.Probe(Candidate("garbage"u8, "fake.nif"), TestContext.Current.CancellationToken).Kind);
        var recognized = registry.Probe(Candidate("MDL1"u8, "real.unknown"), TestContext.Current.CancellationToken);
        Assert.Equal(ModelSourceSelectionKind.Supported, recognized.Kind);
        Assert.NotNull(recognized.Reader);
        Assert.Equal(ModelProbeConfidence.Confirmed, Assert.Single(recognized.Matches).Result.Confidence);
        Assert.Throws<ArgumentException>(() => new ModelProbeResult(ModelProbeKind.Supported,
            ModelProbeConfidence.Confirmed));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelProbeEvidence(0, 0, "extension"));
    }

    /// <summary>Unsupported content retains its fixed reason and competing confidence never silently breaks ambiguity.</summary>
    [Fact]
    public void UnsupportedAndCompetingReadersRemainExplicit()
    {
        var unsupported = new ProbeReader("test.future", _ => new ModelProbeResult(ModelProbeKind.Unsupported,
            ModelProbeConfidence.Tentative, new ModelProbeEvidence(0, 4, "MDL1 future header"),
            "version 99 is not supported"));
        var declined = new ModelSourceRegistry([unsupported], TestContext.Current.CancellationToken)
            .Probe(Candidate("MDL1"u8), TestContext.Current.CancellationToken);
        Assert.Equal(ModelSourceSelectionKind.Unsupported, declined.Kind);
        Assert.Null(declined.Reader);
        Assert.Equal("version 99 is not supported", Assert.Single(declined.Matches).Result.Reason);
        var supported = new ProbeReader("test.current", _ => Supported());
        foreach (var readers in new IModelSourceReader[][] { [supported, unsupported], [unsupported, supported] })
        {
            var ambiguous = new ModelSourceRegistry(readers, TestContext.Current.CancellationToken)
                .Probe(Candidate("MDL1"u8), TestContext.Current.CancellationToken);
            Assert.Equal(ModelSourceSelectionKind.Ambiguous, ambiguous.Kind);
            Assert.Null(ambiguous.Reader);
            Assert.Equal(2, ambiguous.Matches.Count);
        }

        Assert.Throws<ArgumentNullException>(() => new ModelProbeResult(ModelProbeKind.Unsupported,
            ModelProbeConfidence.Confirmed, new ModelProbeEvidence(0, 4, "MDL1 header")));
    }

    /// <summary>
    ///     Registry snapshots do not track list or format-ID mutation and reject duplicate, null or nonnamespaced
    ///     registration.
    /// </summary>
    [Fact]
    public void ExplicitRegistrationIsAnImmutableIdentitySnapshot()
    {
        var reader = new ProbeReader("test.original", _ => Supported());
        List<IModelSourceReader> readers = [reader];
        var registry = new ModelSourceRegistry(readers, TestContext.Current.CancellationToken);
        readers.Clear();
        reader.FormatId = "test.changed";
        Assert.Same(reader, registry.GetReader("test.original"));
        Assert.Throws<KeyNotFoundException>(() => registry.GetReader("test.changed"));
        Assert.Throws<KeyNotFoundException>(() => registry.GetReader("TEST.ORIGINAL"));
        Assert.Equal("test.original",
            Assert.Single(registry.Probe(Candidate("MDL1"u8), TestContext.Current.CancellationToken).Matches).FormatId);
        Assert.Throws<NotSupportedException>(() => ((IList<ModelSourceRegistration>)registry.Registrations).Clear());
        Assert.Throws<ArgumentException>(() =>
            new ModelSourceRegistry([reader, reader], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new ModelSourceRegistry([null!], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new ModelSourceRegistry([new ProbeReader(".nif", _ => Supported())],
            TestContext.Current.CancellationToken));
    }

    /// <summary>Lazy reader input has a fixed admission bound and is disposed when it exceeds that bound.</summary>
    [Fact]
    public void RegistryStopsExcessiveLazyRegistrationAndDisposesEnumerator()
    {
        var count = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelSourceRegistry(Registrations(
            () => count++, () => disposed = true), TestContext.Current.CancellationToken));
        Assert.Equal(ModelSourceRegistry.MaximumReaders + 1, count);
        Assert.True(disposed);
    }

    /// <summary>Cancellation between readers prevents a later reader from running, even if the first returned a result.</summary>
    [Fact]
    public void RegistryPreservesCancellationAndDoesNotFallbackOnReaderFailure()
    {
        using var cancellation = new CancellationTokenSource();
        var laterCalls = 0;
        var registry = new ModelSourceRegistry([
            new ProbeReader("test.first", _ =>
            {
                cancellation.Cancel();
                return Supported();
            }),
            new ProbeReader("test.later", _ =>
            {
                laterCalls++;
                return Supported();
            })
        ], TestContext.Current.CancellationToken);
        var error = Assert.Throws<OperationCanceledException>(() =>
            registry.Probe(Candidate("MDL1"u8), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, laterCalls);
        var failure = new InvalidDataException("broken native header");
        var failing = new ModelSourceRegistry([
            new ProbeReader("test.broken", _ => throw failure),
            new ProbeReader("test.later", _ =>
            {
                laterCalls++;
                return Supported();
            })
        ], TestContext.Current.CancellationToken);
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() =>
            failing.Probe(Candidate("MDL1"u8), TestContext.Current.CancellationToken)));
        Assert.Equal(0, laterCalls);
    }

    /// <summary>Builds a content prefix without any file or source access.</summary>
    private static ModelSourceCandidate Candidate(ReadOnlySpan<byte> bytes, string path = "file.bin")
    {
        return new ModelSourceCandidate(new AssetEntry(new AssetReference("source", path), null), bytes);
    }

    /// <summary>Describes the fixture's four-byte content signature.</summary>
    private static ModelProbeResult Supported()
    {
        return new ModelProbeResult(ModelProbeKind.Supported,
            ModelProbeConfidence.Confirmed, new ModelProbeEvidence(0, 4, "MDL1 magic"));
    }

    /// <summary>Produces a finite excessive set while exposing advancement and deterministic disposal.</summary>
    private static IEnumerable<IModelSourceReader> Registrations(Action onYield, Action onDispose)
    {
        try
        {
            for (var index = 0; index < ModelSourceRegistry.MaximumReaders + 2; index++)
            {
                onYield();
                yield return new ProbeReader($"test.reader{index}", _ => ModelProbeResult.NotAModel);
            }
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Provides independent recognition behavior without parsing a model.</summary>
    private sealed class ProbeReader : IModelSourceReader
    {
        private readonly Func<ModelSourceCandidate, ModelProbeResult> _probe;

        /// <summary>Retains one test content callback and mutable ID to challenge snapshot ownership.</summary>
        internal ProbeReader(string formatId, Func<ModelSourceCandidate, ModelProbeResult> probe)
        {
            FormatId = formatId;
            _probe = probe;
        }

        /// <summary>The deliberately mutable application-reader ID.</summary>
        public string FormatId { get; set; }

        /// <summary>Executes only the independent test callback.</summary>
        public ModelProbeResult Probe(ModelSourceCandidate candidate)
        {
            return _probe(candidate);
        }

        /// <summary>Fails if probe tests accidentally enter model parsing.</summary>
        public ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("A probe must not parse a model.");
        }
    }

    /// <summary>Exposes one generated nonseekable stream while observing exact references and owner disposal.</summary>
    private sealed class ProbeSource : IAssetSource
    {
        /// <summary>Creates a logical source without allocating its payload length.</summary>
        internal ProbeSource(long actualLength, int maximumChunk, Action? afterRead = null)
        {
            Input = new ProbeStream(actualLength, maximumChunk, afterRead);
        }

        /// <summary>The independently instrumented generated stream.</summary>
        internal ProbeStream Input { get; }

        /// <summary>The complete exact opened reference.</summary>
        internal AssetReference? OpenedReference { get; private set; }

        /// <summary>The original opening cancellation token.</summary>
        internal CancellationToken OpenedToken { get; private set; }

        /// <summary>The number of caller-owned source releases.</summary>
        internal int Disposals { get; private set; }

        /// <summary>The source's stable identity.</summary>
        public string Id => "probe-source";

        /// <summary>The independent display label.</summary>
        public string DisplayName => "probe source";

        /// <summary>The source's path policy.</summary>
        public StringComparer PathComparer => StringComparer.Ordinal;

        /// <summary>Provides no catalog because probing uses its already-selected occurrence.</summary>
        public async IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            yield break;
        }

        /// <summary>Records the passed occurrence and returns the generated caller-owned stream.</summary>
        public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
        {
            OpenedReference = reference;
            OpenedToken = cancellationToken;
            return ValueTask.FromResult<Stream>(Input);
        }

        /// <summary>Records source ownership release independently of stream disposal.</summary>
        public ValueTask DisposeAsync()
        {
            Disposals++;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Generates bytes lazily and forbids seeking so a full-file shortcut cannot hide in a fixture.</summary>
    private sealed class ProbeStream : Stream
    {
        private readonly long _actualLength;
        private readonly Action? _afterRead;
        private readonly int _maximumChunk;

        /// <summary>Retains logical length and chunk limits without creating a payload array.</summary>
        internal ProbeStream(long actualLength, int maximumChunk, Action? afterRead)
        {
            _actualLength = actualLength;
            _maximumChunk = maximumChunk;
            _afterRead = afterRead;
        }

        /// <summary>The actual generated byte count.</summary>
        internal long BytesRead { get; private set; }

        /// <summary>The maximum buffer requested from the source.</summary>
        internal int MaximumRequest { get; private set; }

        /// <summary>The probe-stream disposal count.</summary>
        internal int Disposals { get; private set; }

        /// <summary>The stream is readable before disposal.</summary>
        public override bool CanRead => Disposals == 0;

        /// <summary>The stream never permits seeking.</summary>
        public override bool CanSeek => false;

        /// <summary>The stream never permits writes.</summary>
        public override bool CanWrite => false;

        /// <summary>Rejects full-length inspection on the nonseekable stream.</summary>
        public override long Length => throw new NotSupportedException();

        /// <summary>Rejects position inspection and mutation on the nonseekable stream.</summary>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Generates at most one requested chunk and optionally cancels after producing it.</summary>
        public override int Read(Span<byte> buffer)
        {
            MaximumRequest = Math.Max(MaximumRequest, buffer.Length);
            var count = (int)Math.Min(Math.Min(buffer.Length, _maximumChunk), _actualLength - BytesRead);
            for (var index = 0; index < count; index++)
            {
                buffer[index] = BytesRead + index < 4 ? "MDL1"u8[(int)BytesRead + index] : (byte)0xA5;
            }

            BytesRead += count;
            if (count > 0)
            {
                _afterRead?.Invoke();
            }

            return count;
        }

        /// <summary>Implements the required array overload through generated span reads.</summary>
        public override int Read(byte[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }

        /// <summary>Deliberately ignores cancellation so production must check it after every read.</summary>
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult(Read(buffer.Span));
        }

        /// <summary>Records disposal separately from the source owner.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Disposals++;
            }

            base.Dispose(disposing);
        }

        /// <summary>No flush operation is needed for read-only generated data.</summary>
        public override void Flush()
        {
        }

        /// <summary>Forbids seeking.</summary>
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <summary>Forbids resizing.</summary>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <summary>Forbids writes.</summary>
        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
