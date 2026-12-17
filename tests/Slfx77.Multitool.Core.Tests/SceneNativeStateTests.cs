using System.Numerics;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks owned native provenance, exact indexed domains and explicit coordinate admission without a renderer.</summary>
public sealed class SceneNativeStateTests
{
    /// <summary>
    ///     Raw bytes and the root collection are independently owned while native JSON, ordinary extras and source
    ///     occurrence remain distinct.
    /// </summary>
    [Fact]
    public void NativePayloadAndListAreOwnedWithoutReplacingExtras()
    {
        const string payload = "{\"flags\":4294967295, \"label\":\"same\", \"value\":1e-3}";
        const string extras = "{\"flags\":7,\"nativeState\":\"original extras\"}";
        var asset = new AssetReference("archive", "models/same.nif", "entry=8;language=1033");
        var location = new SceneSourceLocation("original-source", "block:17", 128, 4, asset);
        byte[] raw = [0, 127, 128, 255];
        var state = new SceneNativeState(new SceneElementRef(SceneElementKind.Node, 0), "bmt.nif.block", 3, payload,
            location, raw);
        List<SceneNativeState> rows = [state];
        var document = Document(rows, extras: extras);
        rows.Clear();
        Array.Fill(raw, (byte)9);
        var copy = state.CopyRawContent();
        copy[0] = 42;

        Assert.Same(state, Assert.Single(document.NativeStates));
        Assert.Equal(new byte[] { 0, 127, 128, 255 }, state.CopyRawContent());
        Assert.True(state.HasRawContent);
        Assert.Equal(4, state.RawByteLength);
        var absent = State(new SceneElementRef(SceneElementKind.Document));
        var empty = new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "awt.gr2.block", 1, "{}",
            rawBytes: ReadOnlyMemory<byte>.Empty);
        Assert.False(absent.HasRawContent);
        Assert.True(empty.HasRawContent);
        Assert.Empty(absent.CopyRawContent());
        Assert.Empty(empty.CopyRawContent());
        Assert.Equal(payload, state.PayloadJson);
        Assert.Equal(extras, document.ExtrasJson);
        Assert.Same(location, state.SourceLocation);
        Assert.Same(asset, state.SourceLocation!.AssetReference);
        Assert.Equal("entry=8;language=1033", state.SourceLocation.AssetReference!.OccurrenceId);
        Assert.Equal("block:17", state.SourceLocation.ElementIdentity);
        Assert.Throws<NotSupportedException>(() => ((IList<SceneNativeState>)document.NativeStates).Clear());
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Repeated native kinds and repeated display labels do not merge distinct mesh, primitive or morph occurrences.</summary>
    [Fact]
    public void RepeatedKindsPreserveCompleteNestedReferences()
    {
        SceneElementRef[] targets =
        [
            new(SceneElementKind.Document), new(SceneElementKind.Node, 0),
            new(SceneElementKind.Mesh, 0), new(SceneElementKind.Primitive, 0, 0),
            new(SceneElementKind.MorphTarget, 0, 0, 0), new(SceneElementKind.MorphTarget, 0, 0, 1)
        ];
        var rows = targets.Select(target => State(target)).ToArray();
        var document = Document(rows);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        Assert.Equal(rows.Length, document.NativeStates.Count);
        Assert.Equal(targets, document.NativeStates.Select(row => row.Target).ToArray());
        Assert.All(document.NativeStates, row => Assert.Equal("awt.gr2.block", row.Kind));
        Assert.NotEqual(document.NativeStates[^2].Target, document.NativeStates[^1].Target);
        Assert.Equal("same", document.Meshes[0].Primitives[0].MorphTargets[0].Name);
        Assert.Equal("same", document.Meshes[0].Primitives[0].MorphTargets[1].Name);
    }

    /// <summary>Reference construction rejects inconsistent nested shapes before a document can be consulted.</summary>
    [Fact]
    public void InvalidReferenceShapesAndNullRowsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new SceneElementRef(SceneElementKind.Document, 0));
        Assert.Throws<ArgumentException>(() => new SceneElementRef(SceneElementKind.Node));
        Assert.Throws<ArgumentException>(() => new SceneElementRef(SceneElementKind.Node, -1));
        Assert.Throws<ArgumentException>(() => new SceneElementRef(SceneElementKind.Node, 0, 0));
        Assert.Throws<ArgumentException>(() => new SceneElementRef(SceneElementKind.Primitive, 0));
        Assert.Throws<ArgumentException>(() => new SceneElementRef(SceneElementKind.MorphTarget, 0, 0));
        Assert.Throws<ArgumentException>(() => new SceneElementRef(SceneElementKind.MorphTarget, 0, 0, -1));
        Assert.Throws<ArgumentException>(() => new SceneElementRef((SceneElementKind)999, 0));
        Assert.Throws<ArgumentException>(() => Document([null!]));
    }

    /// <summary>Both validation modes reject stale top-level and nested references without rebinding matching labels.</summary>
    /// <param name="kind">The indexed domain.</param>
    /// <param name="index">The top-level index.</param>
    /// <param name="primitive">An optional nested primitive index.</param>
    /// <param name="morph">An optional nested morph index.</param>
    [Theory]
    [InlineData(SceneElementKind.Scene, 1, null, null)]
    [InlineData(SceneElementKind.Node, 1, null, null)]
    [InlineData(SceneElementKind.Material, 0, null, null)]
    [InlineData(SceneElementKind.Image, 0, null, null)]
    [InlineData(SceneElementKind.Mesh, 1, null, null)]
    [InlineData(SceneElementKind.Primitive, 0, 1, null)]
    [InlineData(SceneElementKind.MorphTarget, 0, 0, 2)]
    [InlineData(SceneElementKind.MorphTarget, 1, 0, 0)]
    public void OutOfDomainReferencesFailBothAdmissionPaths(SceneElementKind kind, int index, int? primitive,
        int? morph)
    {
        var document = Document([State(new SceneElementRef(kind, index, primitive, morph))]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Infinite-style row input stops at the first excessive row and disposes its producer rather than truncating it.</summary>
    [Fact]
    public void LazyRowBudgetIsInclusiveAndDisposesTheEnumerator()
    {
        var state = State(new SceneElementRef(SceneElementKind.Document));
        var yielded = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => Document(CountedRows(state,
            ModelDocument.MaximumNativeStates + 2, () => yielded++, () => disposed = true)));
        Assert.Equal(ModelDocument.MaximumNativeStates + 1, yielded);
        Assert.True(disposed);
        Assert.Equal(ModelDocument.MaximumNativeStates,
            Document(Enumerable.Repeat(state, ModelDocument.MaximumNativeStates)).NativeStates.Count);
    }

    /// <summary>Repeated immutable rows still count toward aggregate payload limits without allocating hundreds of megabytes.</summary>
    [Fact]
    public void AggregatePayloadBudgetCountsRepeatedRowsAndDisposesTheProducer()
    {
        var payload = "{\"native\":\"" + new string('x', SceneNativeState.MaximumPayloadCharacters - 13) + "\"}";
        var state = new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "awt.native.payload", 1,
            payload);
        var accepted = checked((int)(ModelDocument.MaximumNativePayloadBytes / (2L * state.PayloadJson.Length)));
        var yielded = 0;
        var disposed = false;
        Assert.Equal(accepted, Document(Enumerable.Repeat(state, accepted)).NativeStates.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => Document(CountedRows(state, accepted + 2,
            () => yielded++, () => disposed = true)));
        Assert.Equal(accepted + 1, yielded);
        Assert.True(disposed);
    }

    /// <summary>
    ///     A canceled lazy adapter is disposed and preserves its original token; validation also prioritizes cancellation
    ///     over stale indices.
    /// </summary>
    [Fact]
    public void CancellationPreservesTheAdapterTokenAndClosesItsEnumerator()
    {
        using var cancellation = new CancellationTokenSource();
        var disposed = false;
        var error = Assert.Throws<OperationCanceledException>(() => Document(CancelingRows(
            State(new SceneElementRef(SceneElementKind.Document)), cancellation, () => disposed = true)));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.True(disposed);
        var invalid = Document([State(new SceneElementRef(SceneElementKind.Node, 100))]);
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneValidation.ValidateStructure(invalid, cancellation.Token)).CancellationToken);
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneValidation.Validate(invalid, cancellation.Token)).CancellationToken);
    }

    /// <summary>Exact end-of-range offsets remain representable while negative, unanchored or overflowing ranges are rejected.</summary>
    [Fact]
    public void SourceByteRangesDoNotOverflowOrInventOffsets()
    {
        var unknown = new SceneSourceLocation("source");
        Assert.Null(unknown.ByteOffset);
        Assert.Null(unknown.ByteLength);
        var exact = new SceneSourceLocation("source", byteOffset: long.MaxValue - 7, byteLength: 7);
        Assert.Equal(long.MaxValue - 7, exact.ByteOffset);
        Assert.Equal(7, exact.ByteLength);
        Assert.Equal(0, new SceneSourceLocation("source", byteOffset: long.MaxValue, byteLength: 0).ByteLength);
        Assert.Throws<ArgumentException>(() =>
            new SceneSourceLocation("source", byteOffset: long.MaxValue, byteLength: 1));
        Assert.Throws<ArgumentException>(() =>
            new SceneSourceLocation("source", byteOffset: long.MaxValue - 7, byteLength: 8));
        Assert.Throws<ArgumentException>(() => new SceneSourceLocation("source", byteLength: 1));
        Assert.Throws<ArgumentException>(() => new SceneSourceLocation("source", byteOffset: -1));
        Assert.Throws<ArgumentException>(() => new SceneSourceLocation("source", byteOffset: 0, byteLength: -1));
    }

    /// <summary>
    ///     Structural validation preserves declared scale and axes while legacy consumers require explicit lowering,
    ///     regardless of normalization provenance.
    /// </summary>
    /// <param name="caseIndex">Nonunit scale, noncanonical up, or a nonunit authored right direction.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SourceCoordinatesRequireExplicitLoweringForLegacyConsumers(int caseIndex)
    {
        var units = new SceneUnits(caseIndex == 0 ? 0.0254 : 1, SceneValueProvenance.Authored, " source declaration ");
        var basis = new SceneSourceBasis(caseIndex == 1 ? Vector3.UnitZ : Vector3.UnitY,
            caseIndex == 1 ? Vector3.UnitY : Vector3.UnitZ, SceneHandedness.RightHanded,
            true, right: caseIndex == 2 ? Vector3.UnitX * 2 : Vector3.UnitX);
        var document = Document([State(new SceneElementRef(SceneElementKind.Node, 0))], units, basis);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Same(units, document.Units);
        Assert.Same(basis, document.SourceBasis);
        Assert.Equal(Vector3.UnitX, document.Meshes[0].Primitives[0].Vertices[1].Position);
    }

    /// <summary>
    ///     Absent, explicitly unknown and exact canonical declarations keep existing legacy scenes valid without
    ///     promoting unknown evidence.
    /// </summary>
    [Fact]
    public void UnknownAndExactCanonicalDeclarationsRemainLegacyCompatible()
    {
        SceneValidation.Validate(Document(), TestContext.Current.CancellationToken);
        var unknown = Document(units: SceneUnits.Unknown, basis: SceneSourceBasis.Unknown);
        SceneValidation.Validate(unknown, TestContext.Current.CancellationToken);
        Assert.Equal(SceneValueProvenance.Unknown, unknown.Units!.Provenance);
        Assert.Equal(SceneHandedness.Unknown, unknown.SourceBasis!.Handedness);
        foreach (var right in new Vector3?[] { null, Vector3.UnitX })
        {
            var canonical = Document(units: new SceneUnits(1, SceneValueProvenance.Authored),
                basis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded, right: right));
            SceneValidation.Validate(canonical, TestContext.Current.CancellationToken);
            SceneValidation.ValidateStructure(canonical, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Creates one native row without source-reader or renderer dependencies.</summary>
    /// <param name="target">The exact indexed domain under test.</param>
    /// <returns>An immutable empty source-state row.</returns>
    private static SceneNativeState State(SceneElementRef target)
    {
        return new SceneNativeState(target, "awt.gr2.block", 1, "{}");
    }

    /// <summary>Extends the existing valid triangle fixture with two same-named morphs and optional source metadata.</summary>
    /// <param name="states">Optional lazy native-state rows.</param>
    /// <param name="units">Optional source scale.</param>
    /// <param name="basis">Optional source axes.</param>
    /// <param name="extras">Independent existing document extras.</param>
    /// <returns>A structurally valid document apart from any deliberately invalid native reference.</returns>
    private static ModelDocument Document(IEnumerable<SceneNativeState>? states = null, SceneUnits? units = null,
        SceneSourceBasis? basis = null, string? extras = null)
    {
        var mesh = ScenePoseTestScenes.Triangle(targets:
        [
            new SceneMorphTarget("same", [Vector3.Zero, Vector3.UnitX, Vector3.Zero]),
            new SceneMorphTarget("same", [Vector3.Zero, Vector3.Zero, Vector3.UnitY])
        ]);
        var source = ScenePoseTestScenes.Single(mesh: mesh);
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            extrasJson: extras, units: units, sourceBasis: basis, nativeStates: states);
    }

    /// <summary>Exposes bounded advancement and disposal independently of document collection-copy code.</summary>
    /// <param name="state">The immutable repeated payload.</param>
    /// <param name="count">The finite upper test bound.</param>
    /// <param name="onYield">Counts consumed rows.</param>
    /// <param name="onDispose">Records deterministic iterator cleanup.</param>
    /// <returns>The lazy repeated rows.</returns>
    private static IEnumerable<SceneNativeState> CountedRows(SceneNativeState state, int count, Action onYield,
        Action onDispose)
    {
        try
        {
            for (var index = 0; index < count; index++)
            {
                onYield();
                yield return state;
            }
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Models an adapter canceled after one produced native row, with an independently observable finally block.</summary>
    /// <param name="state">The first immutable row.</param>
    /// <param name="cancellation">The adapter's original token source.</param>
    /// <param name="onDispose">Records iterator release on cancellation.</param>
    /// <returns>A sequence that cannot complete successfully.</returns>
    private static IEnumerable<SceneNativeState> CancelingRows(SceneNativeState state,
        CancellationTokenSource cancellation, Action onDispose)
    {
        try
        {
            yield return state;
            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        }
        finally
        {
            onDispose();
        }
    }
}
