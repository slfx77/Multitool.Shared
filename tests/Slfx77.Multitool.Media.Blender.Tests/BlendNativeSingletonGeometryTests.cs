// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks bounded refinable probes while preserving complete accepted geometry and terminal point diagnostics.</summary>
/// <remarks>Identity static armature factors are explicit synthetic conditions, not measured Blender evidence.</remarks>
public sealed class BlendNativeSingletonGeometryTests
{
    private static readonly int[] Root = [0];
    private static readonly int[] Roots = [0, 1, 2, 3];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] Slots = new int[12];
    private static readonly byte[] FullBytes = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];
    private static readonly byte[] PartialBytes = [255, 0, 0, 0, 255, 0, 0, 0, 100, 100, 0, 0];
    private static readonly Matrix4x4[] Binds = [Matrix4x4.Identity];

    private static readonly SceneAffineMatrixEnvelope[] Identity =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

    private static readonly float[] Times = [0, 1];
    private static readonly float[] Positions = [0, 0, 0, 1f / 8192f, 0, 0];
    private static readonly float[] ExactPoint = [0];
    private static readonly int?[] Phases = [null, 0, 1];

    /// <summary>A failed refinable point skips remaining placements and publishes no partial geometry evidence.</summary>
    [Fact]
    public void RejectedRefinableSingletonStopsBeforeCompleteGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(true));
        var window = owner.PreparePhase(0, token).Enclose(.25f, .25f, token);
        Assert.True(window.HasAbsentNativeSample);
        var end = new InvalidOperationException("End of rejected singleton comparison.");
        BlendNativeSceneGeometryResult? published = null;

        var failure = Assert.Throws<InvalidOperationException>(() => published = geometry.Analyze((accept, begin) =>
        {
            begin(0);
            var before = owner.WorkItems;
            Assert.False(accept(0, .25f, .25f, window));
            var rejectedWork = owner.WorkItems - before;
            before = owner.WorkItems;
            // The identical numeric window isolates traversal policy from native sampling and enclosure cost.
            Assert.False(accept(0, .25f, .25f, window with { HasAbsentNativeSample = false }));
            var completeWork = owner.WorkItems - before;
            Assert.True(rejectedWork < completeWork,
                $"A refinable singleton spent {rejectedWork} items; its complete measurement spent {completeWork}.");
            throw end;
        }, token));

        Assert.Same(end, failure);
        Assert.Null(published);
        Assert.Equal(0, owner.NativeRevision);
    }

    /// <summary>
    ///     The first finite point refusal survives a later budget failure without replacing its identity or doing more
    ///     geometry work.
    /// </summary>
    [Fact]
    public void PersistentWorkFailureRetainsFirstFinitePointRejection()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(true));
        var window = owner.PreparePhase(0, token).Enclose(.25f, .25f, token);
        Assert.True(window.HasAbsentNativeSample);
        NotSupportedException? primary = null;
        BlendNativeSceneGeometryResult? published = null;

        var failure = Assert.Throws<NotSupportedException>(() => published = geometry.Analyze((accept, begin) =>
        {
            begin(0);
            Assert.False(accept(0, .25f, .25f, window));
            // A new phase attempt resets provisional acceptance, not the first already observed refusal.
            begin(0);
            owner.ChargeWork(checked((int)(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems)));
            try
            {
                owner.ChargeWork(1);
            }
            catch (NotSupportedException error)
            {
                primary = error;
                error.Data["retained-fixture-value"] = 17;
                throw;
            }

            throw new InvalidOperationException("The unchanged persistent work allowance must refuse another item.");
        }, token));

        Assert.Null(published);
        Assert.Same(primary, failure);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal("Complete Blender hierarchy preparation exhausted its persistent work allowance.",
            failure.Message);
        Assert.Equal(17, failure.Data["retained-fixture-value"]);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, owner.WorkItems);
        Assert.Equal(0, owner.NativeRevision);
        var prefix = BlendNativeSceneGeometry.RejectionDataPrefix;
        Assert.Equal(0, failure.Data[prefix + "PhaseIndex"]);
        Assert.Equal(BitConverter.SingleToInt32Bits(.25f), failure.Data[prefix + "TimeBits"]);
        Assert.Equal(.25f, failure.Data[prefix + "Seconds"]);
        Assert.Equal(0L, failure.Data[prefix + "NativeRevision"]);
        Assert.Equal("position", failure.Data[prefix + "Kind"]);
        Assert.Equal(1, failure.Data[prefix + "Node"]);
        Assert.Equal(0, failure.Data[prefix + "Mesh"]);
        Assert.Equal(0, failure.Data[prefix + "Primitive"]);
        Assert.Equal(0, failure.Data[prefix + "Skin"]);
        Assert.Equal(2, failure.Data[prefix + "Vertex"]);
        var bound = Assert.IsType<double>(failure.Data[prefix + "Bound"]);
        Assert.True(double.IsFinite(bound) && bound > BlendFidelityBounds.PositionMaximumMeters);
        Assert.Equal(BlendFidelityBounds.PositionMaximumMeters, failure.Data[prefix + "Limit"]);
    }

    /// <summary>Remembering a refused point does not turn later cancellation into a resource refusal or charge more work.</summary>
    [Fact]
    public void RejectedPointPreservesLaterCancellationAndWork()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(true));
        var window = owner.PreparePhase(0, token).Enclose(.25f, .25f, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var primary = new OperationCanceledException(cancellation.Token);
        long rejectedWork = 0;
        BlendNativeSceneGeometryResult? published = null;
        var failure = Assert.Throws<OperationCanceledException>(() => published = geometry.Analyze((accept, begin) =>
        {
            begin(0);
            Assert.False(accept(0, .25f, .25f, window));
            rejectedWork = owner.WorkItems;
            cancellation.Cancel();
            throw primary;
        }, cancellation.Token));
        Assert.Null(published);
        Assert.Same(primary, failure);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(rejectedWork, owner.WorkItems);
        Assert.Equal(0, owner.NativeRevision);
        Assert.False(failure.Data.Contains(BlendNativeSceneGeometry.RejectionDataPrefix + "PhaseIndex"));
    }

    /// <summary>The latest actual covering refusal survives a later cap failure without becoming the terminal interval.</summary>
    /// <param name="normal">Selects a genuine normal reversal instead of the existing partial-weight position failure.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PersistentWorkFailureRetainsLatestRejectedCoveringWindow(bool normal)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(!normal), reverseNormals: normal);
        var phase = owner.PreparePhase(0, token);
        var first = phase.Enclose(.25f, .5f, token);
        var last = phase.Enclose(.5f, .75f, token);
        var point = phase.Enclose(.75f, .75f, token);
        long rejectedWork = 0;
        NotSupportedException? primary = null;
        BlendNativeSceneGeometryResult? published = null;
        var failure = Assert.Throws<NotSupportedException>(() => published = geometry.Analyze((accept, begin) =>
        {
            begin(0);
            Assert.False(accept(0, .25f, .5f, first));
            Assert.False(accept(0, .5f, .75f, last));
            rejectedWork = owner.WorkItems;
            Assert.False(accept(0, .75f, .75f, point));
            owner.ChargeWork(checked((int)(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems)));
            try
            {
                owner.ChargeWork(1);
            }
            catch (NotSupportedException error)
            {
                primary = error;
                throw;
            }

            throw new InvalidOperationException("The unchanged persistent allowance must refuse another item.");
        }, token));

        Assert.Null(published);
        Assert.Same(primary, failure);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, owner.WorkItems);
        var prefix = BlendNativeSceneGeometry.WindowRejectionDataPrefix;
        Assert.Equal(0, failure.Data[prefix + "PhaseIndex"]);
        Assert.Equal(BitConverter.SingleToInt32Bits(.5f), failure.Data[prefix + "IntervalFirstBits"]);
        Assert.Equal(BitConverter.SingleToInt32Bits(.75f), failure.Data[prefix + "IntervalLastBits"]);
        Assert.Equal(0L, failure.Data[prefix + "NativeRevision"]);
        Assert.Equal(rejectedWork, failure.Data[prefix + "WorkItems"]);
        Assert.Equal(normal ? "normal" : "position", failure.Data[prefix + "Kind"]);
        Assert.Equal(1, failure.Data[prefix + "Node"]);
        Assert.Equal(0, failure.Data[prefix + "Mesh"]);
        Assert.Equal(0, failure.Data[prefix + "Primitive"]);
        Assert.Equal(0, failure.Data[prefix + "Skin"]);
        Assert.Equal(normal ? 0 : 2, failure.Data[prefix + "Vertex"]);
        var bound = Assert.IsType<double>(failure.Data[prefix + "Bound"]);
        var limit = normal ? BlendFidelityBounds.AngleMaximumDegrees : BlendFidelityBounds.PositionMaximumMeters;
        Assert.True(double.IsFinite(bound) && bound > limit);
        Assert.Equal(limit, failure.Data[prefix + "Limit"]);
        Assert.False(failure.Data.Contains(prefix + "ExceptionType"));
        Assert.Equal(.75f, failure.Data[BlendNativeSceneGeometry.RejectionDataPrefix + "Seconds"]);
    }

    /// <summary>A new attempt cannot mislabel an older covering refusal as evidence for its new candidate.</summary>
    [Fact]
    public void NewAttemptClearsRejectedCoveringWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(true));
        var window = owner.PreparePhase(0, token).Enclose(.25f, .5f, token);
        var primary = SceneBoundResourceFailure.Create("Fixture next-attempt refusal.");
        long work = 0;
        var failure = Assert.Throws<NotSupportedException>(() => geometry.Analyze((accept, begin) =>
        {
            begin(0);
            Assert.False(accept(0, .25f, .5f, window));
            begin(0);
            work = owner.WorkItems;
            throw primary;
        }, token));
        Assert.Same(primary, failure);
        Assert.Equal(work, owner.WorkItems);
        Assert.False(failure.Data.Contains(BlendNativeSceneGeometry.WindowRejectionDataPrefix + "PhaseIndex"));
    }

    /// <summary>Cancellation after a covering refusal remains cancellation and incurs no diagnostic work charge.</summary>
    [Fact]
    public void RejectedCoveringWindowPreservesCancellationAndWork()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(true));
        var window = owner.PreparePhase(0, token).Enclose(.25f, .5f, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var primary = new OperationCanceledException(cancellation.Token);
        long work = 0;
        var failure = Assert.Throws<OperationCanceledException>(() => geometry.Analyze((accept, begin) =>
        {
            begin(0);
            Assert.False(accept(0, .25f, .5f, window));
            work = owner.WorkItems;
            cancellation.Cancel();
            throw primary;
        }, cancellation.Token));
        Assert.Same(primary, failure);
        Assert.Equal(work, owner.WorkItems);
        Assert.False(failure.Data.Contains(BlendNativeSceneGeometry.WindowRejectionDataPrefix + "PhaseIndex"));
    }

    /// <summary>An already caught interval exception remains distinguishable from a finite position or normal refusal.</summary>
    [Fact]
    public void PersistentWorkFailureRetainsCaughtGeometryIntervalException()
    {
        var token = TestContext.Current.CancellationToken;
        var armed = false;
        var expected = new NotSupportedException("Fixture interval geometry premise unavailable.");
        var (owner, geometry) = Prepare(Source(), onBindingWork: _ =>
        {
            if (armed)
            {
                throw expected;
            }
        });
        var window = owner.PreparePhase(0, token).Enclose(.25f, .5f, token);
        var primary = SceneBoundResourceFailure.Create("Fixture later resource refusal.");
        long rejectedWork = 0;
        var failure = Assert.Throws<NotSupportedException>(() => geometry.Analyze((accept, begin) =>
        {
            begin(0);
            armed = true;
            Assert.False(accept(0, .25f, .5f, window));
            rejectedWork = owner.WorkItems;
            throw primary;
        }, token));
        Assert.Same(primary, failure);
        Assert.Equal(rejectedWork, owner.WorkItems);
        var prefix = BlendNativeSceneGeometry.WindowRejectionDataPrefix;
        Assert.Equal("exception", failure.Data[prefix + "Kind"]);
        Assert.Equal(0, failure.Data[prefix + "PhaseIndex"]);
        Assert.Equal(BitConverter.SingleToInt32Bits(.25f), failure.Data[prefix + "IntervalFirstBits"]);
        Assert.Equal(BitConverter.SingleToInt32Bits(.5f), failure.Data[prefix + "IntervalLastBits"]);
        Assert.Equal(0L, failure.Data[prefix + "NativeRevision"]);
        Assert.Equal(rejectedWork, failure.Data[prefix + "WorkItems"]);
        Assert.Equal(expected.GetType().FullName, failure.Data[prefix + "ExceptionType"]);
        Assert.Equal(expected.Message, failure.Data[prefix + "ExceptionMessage"]);
        Assert.False(failure.Data.Contains(prefix + "Bound"));
        Assert.False(failure.Data.Contains(prefix + "Vertex"));
    }

    /// <summary>
    ///     An accepted refinable point traverses all placements; complete phase publication retains every vertex and
    ///     normal.
    /// </summary>
    [Fact]
    public void AcceptedRefinableSingletonRetainsCompleteGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source());
        var window = owner.PreparePhase(0, token).Enclose(.25f, .25f, token);
        Assert.True(window.HasAbsentNativeSample);

        var result = geometry.Analyze((accept, begin) =>
        {
            begin(0);
            var before = owner.WorkItems;
            Assert.True(accept(0, .25f, .25f, window));
            var boundedWork = owner.WorkItems - before;
            before = owner.WorkItems;
            Assert.True(accept(0, .25f, .25f, window with { HasAbsentNativeSample = false }));
            Assert.Equal(boundedWork, owner.WorkItems - before);
            // The real coordinator resets provisional probes and proves every complete original phase.
            return owner.AnalyzeRefined(accept, begin, token);
        }, token);

        Assert.Equal(Phases, result.Phases.Select(static phase => phase.AnimationIndex));
        Assert.All(result.Phases, phase =>
        {
            Assert.Equal(9, phase.VertexCount);
            Assert.Equal(1, phase.UndefinedZeroNormalCount);
            Assert.InRange(phase.MaximumRawNormalLengthChange, 1.29, 1.30);
            Assert.InRange(phase.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
            Assert.InRange(phase.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
        });
    }

    /// <summary>An existing native key retains the later placement's complete maximum when refinement must terminate.</summary>
    [Fact]
    public void IrreducibleNativeSingletonReportsTheCompletePlacementMaximum()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(true, true), 2);
        var phase = owner.PreparePhase(0, token);
        var window = phase.Enclose(0, 0, token);
        Assert.False(window.HasAbsentNativeSample);
        var expectedNode = -1;
        BlendNativeSkinGeometryWindow? expected = null;
        for (var node = 2; node <= 3; node++)
        {
            var measured = BlendNativePlacementGeometry.Enclose(window, node, 0, owner.ChargeWork, token);
            if (expected is null || measured.MaximumPositionError > expected.MaximumPositionError)
            {
                expectedNode = node;
                expected = measured;
            }
        }

        var maximum = Assert.IsType<BlendNativeSkinGeometryWindow>(expected);
        Assert.True(maximum.MaximumPositionError > .5);
        Assert.Equal(2, maximum.PositionDiagnostic?.Vertex);
        NotSupportedException? primary = null;
        BlendNativeSceneGeometryResult? published = null;

        var failure = Assert.Throws<NotSupportedException>(() => published = geometry.Analyze((accept, begin) =>
        {
            begin(0);
            Assert.False(accept(0, 0, 0, window));
            try
            {
                owner.RefineNative(0, ExactPoint, phase.RetainedBytes, token);
            }
            catch (NotSupportedException error)
            {
                primary = error;
                throw;
            }

            throw new InvalidOperationException("An existing native sample cannot be refined again.");
        }, token));

        Assert.Null(published);
        Assert.NotNull(primary);
        Assert.Same(primary, failure.InnerException);
        Assert.Contains("original phase 0, singleton 0 seconds", failure.Message, StringComparison.Ordinal);
        Assert.Contains($"position {maximum.MaximumPositionError.ToString("R", CultureInfo.InvariantCulture)} m",
            failure.Message, StringComparison.Ordinal);
        Assert.Contains($"node {expectedNode}, mesh 1, primitive 0, vertex 2, skin none", failure.Message,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Armature stage context:", failure.Message, StringComparison.Ordinal);
        Assert.Equal(0, owner.NativeRevision);
    }

    /// <summary>Retains real source/hierarchy owners and explicitly supplied identity static armature factors.</summary>
    private static (BlendNativeHierarchyPreparation Owner, BlendNativeSceneGeometry Geometry)
        Prepare(ModelDocument source, double scale = 1, bool reverseNormals = false, Action<int>? onBindingWork = null)
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(source, Root, token);
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, new BlendGrannySrtPreparation(), scale, token);
        var helpers = reverseNormals
            ? new[] { SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-1, 1, 1)) }
            : Identity;
        var factors = BlendArmatureStaticBounds.Create(source, 0, scale, Identity, helpers, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token,
            count =>
            {
                owner.ChargeWork(count);
                onBindingWork?.Invoke(count);
            });
        var admission = BlendNativeSceneGeometryAdmission.Measure(owner, token);
        return (owner, BlendNativeSceneGeometry.Prepare(owner, [binding], admission, token));
    }

    /// <summary>Combines tiny native translation, raw byte skinning and two later placements of one unskinned mesh.</summary>
    private static ModelDocument Source(bool rejectGeometry = false, bool largeRigidPoint = false)
    {
        SceneVertex[] skinned =
        [
            new(Vector3.Zero, new Vector3(2, 1, .5f), Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.Zero, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        SceneVertex[] plain =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(largeRigidPoint ? new Vector3(100_000_000, 1, 0) : Vector3.UnitY, Vector3.UnitZ, Vector4.One,
                Vector2.Zero)
        ];
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, rejectGeometry ? PartialBytes : FullBytes);
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, Times, Positions),
            null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        return new ModelDocument("fixture", "singleton native geometry", [new SceneDefinition("scene", Roots)],
            [
                new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
                    SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24)),
                new SceneNode("skin", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0),
                new SceneNode("rigid", new SceneTrs(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 1),
                new SceneNode("rigid", new SceneTrs(new Vector3(-3, 0, 0), Quaternion.Identity, Vector3.One),
                    meshIndex: 1)
            ],
            [
                new SceneMesh("skin", [new ScenePrimitive("skin", skinned, Triangle, skinInfluences: influences)]),
                new SceneMesh("rigid", [new ScenePrimitive("rigid", plain, Triangle)])
            ],
            skins: [new SceneSkin("skin", Root, Binds)],
            animations:
            [
                new SceneAnimation("active", [], matrixTracks: [new SceneMatrixTrack(0, native)], durationSeconds: 1),
                new SceneAnimation("absent", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
