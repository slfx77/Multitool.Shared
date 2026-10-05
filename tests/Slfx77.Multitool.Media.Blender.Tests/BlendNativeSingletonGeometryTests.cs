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
    private static readonly SceneAffineMatrixEnvelope[] Identity = [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Positions = [0, 0, 0, 1f / 8192f, 0, 0];
    private static readonly float[] ExactPoint = [0];
    private static readonly int?[] Phases = [null, 0, 1];

    /// <summary>A failed refinable point skips remaining placements and publishes no partial geometry evidence.</summary>
    [Fact]
    public void RejectedRefinableSingletonStopsBeforeCompleteGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, geometry) = Prepare(Source(rejectGeometry: true));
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

    /// <summary>An accepted refinable point traverses all placements; complete phase publication retains every vertex and normal.</summary>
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
        var (owner, geometry) = Prepare(Source(rejectGeometry: true, largeRigidPoint: true), 2);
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
        Assert.Contains($"node {expectedNode}, mesh 1, primitive 0, vertex 2, skin none", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Armature stage context:", failure.Message, StringComparison.Ordinal);
        Assert.Equal(0, owner.NativeRevision);
    }

    /// <summary>Retains real source/hierarchy owners and explicitly supplied identity static armature factors.</summary>
    private static (BlendNativeHierarchyPreparation Owner, BlendNativeSceneGeometry Geometry)
        Prepare(ModelDocument source, double scale = 1)
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(source, Root, token);
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, new BlendGrannySrtPreparation(), scale, token);
        var factors = BlendArmatureStaticBounds.Create(source, 0, scale, Identity, Identity, token);
        var binding = BlendArmatureSceneBinding.Prepare(layout, factors, token, owner.ChargeWork);
        var admission = BlendNativeSceneGeometryAdmission.Measure(owner, token);
        return (owner, BlendNativeSceneGeometry.Prepare(owner, [binding], admission, token));
    }

    /// <summary>Combines tiny native translation, raw byte skinning and two later placements of one unskinned mesh.</summary>
    private static ModelDocument Source(bool rejectGeometry = false, bool largeRigidPoint = false)
    {
        SceneVertex[] skinned =
        [new(Vector3.Zero, new Vector3(2, 1, .5f), Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.Zero, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)];
        SceneVertex[] plain =
        [new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(largeRigidPoint ? new Vector3(100_000_000, 1, 0) : Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)];
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, rejectGeometry ? PartialBytes : FullBytes);
        var native = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, new SceneGrannyCurve(1, 3, Times, Positions), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, TestContext.Current.CancellationToken);
        return new ModelDocument("fixture", "singleton native geometry", [new SceneDefinition("scene", Roots)],
            [new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
                 SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24)),
                new SceneNode("skin", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0, skinIndex: 0),
                new SceneNode("rigid", new SceneTrs(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One), meshIndex: 1),
                new SceneNode("rigid", new SceneTrs(new Vector3(-3, 0, 0), Quaternion.Identity, Vector3.One), meshIndex: 1)],
            [new SceneMesh("skin", [new ScenePrimitive("skin", skinned, Triangle, skinInfluences: influences)]),
                new SceneMesh("rigid", [new ScenePrimitive("rigid", plain, Triangle)])],
            skins: [new SceneSkin("skin", Root, Binds)],
            animations: [new SceneAnimation("active", [], matrixTracks: [new SceneMatrixTrack(0, native)], durationSeconds: 1),
                new SceneAnimation("absent", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")])],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
