// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks complete original-placement geometry obligations on the existing hierarchy and measured binding owner.</summary>
/// <remarks>Identity static factors are explicit synthetic conditions, not importer measurement evidence.</remarks>
public sealed class BlendNativeSceneGeometryTests
{
    private static readonly int[] RootNode = [0];
    private static readonly int[] Roots = [0, 1, 2, 3];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] Slots = new int[12];
    private static readonly byte[] FullBytes = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];
    private static readonly byte[] PartialBytes = [255, 0, 0, 0, 255, 0, 0, 0, 100, 100, 0, 0];
    private static readonly float[] OrdinaryWeights = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];
    private static readonly Vector3[] ZeroDeltas = new Vector3[3];
    private static readonly Matrix4x4[] Binds = [Matrix4x4.Identity];
    private static readonly SceneAffineMatrixEnvelope[] Identity = [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];
    private static readonly int?[] PhaseIndices = [null, 0, 1];

    /// <summary>Rest and duplicate-named original clips include raw skin vertices and both placements of the same unskinned mesh.</summary>
    [Fact]
    public void CompleteGeometryRetainsEveryPhasePlacementAndPreparedLaneOwner()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source();
        var (owner, preparation, factors) = Prepare(source);
        Assert.Throws<InvalidOperationException>(() => owner.AnalyzeGeometry(token));
        owner.PrepareArmatures([factors], token);
        var result = owner.AnalyzeGeometry(token);

        Assert.Same(source, result.Hierarchy.Source);
        Assert.Same(owner.Layout, result.Hierarchy.Layout);
        Assert.Equal(PhaseIndices, result.Phases.Select(static phase => phase.AnimationIndex));
        Assert.Equal(3, result.Hierarchy.PhaseCount);
        Assert.All(result.Phases, phase =>
        {
            Assert.Equal(9, phase.VertexCount);
            Assert.InRange(phase.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
            Assert.InRange(phase.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
            Assert.InRange(phase.MaximumRawNormalLengthChange, 1.29, 1.30);
            Assert.Equal(1, phase.UndefinedZeroNormalCount);
        });
        var raw = source.Meshes[0].Primitives[0].SkinInfluences;
        Assert.Same(raw, result.SkinLanes.Primitive(0, 0)!.Source);
        Assert.Same(raw, result.SkinLanes.Emitted(0, 0));
        Assert.Equal(FullBytes, raw!.Granny2FourWeightBytes);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<BlendNativeSceneGeometryPhase>>(result.Phases).Clear());
        result.Hierarchy.RequireCurrentPreparation(preparation);
        var work = owner.WorkItems;
        var repeated = owner.AnalyzeGeometry(token);
        Assert.Same(result.SkinLanes, repeated.SkinLanes);
        Assert.Equal(result.Phases, repeated.Phases);
        Assert.True(owner.WorkItems > work);
    }

    /// <summary>A later raw vertex exceeding the fixed position allowance refuses even when the first stored point is zero.</summary>
    /// <param name="scale">The exact output scale applied to both measured error and the unchanged position allowance.</param>
    [Theory]
    [InlineData(1d)]
    [InlineData(2d)]
    public void PositionLossCannotReplaceTheFixedAllowanceOrPublishPartialPhases(double scale)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(profile: 4);
        var (owner, _, factors) = Prepare(source, scale);
        owner.PrepareArmatures([factors], token);
        var work = owner.WorkItems;
        BlendNativeSceneGeometryResult? published = null;

        Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeGeometry(token));

        Assert.Null(published);
        Assert.True(owner.WorkItems > work);
        Assert.Equal(Vector3.Zero, source.Meshes[0].Primitives[0].Vertices[0].Position);
        Assert.Equal(PartialBytes, source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>Ordinary skin execution, morph geometry and explicit point domains remain unsupported instead of being omitted.</summary>
    /// <param name="profile">Ordinary skin, a morph target or an explicit original point mapping.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void UnsupportedGeometryProfilesRefuseBeforeAnyPhaseCanBePublished(int profile)
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, factors) = Prepare(Source(profile));
        owner.PrepareArmatures([factors], token);
        BlendNativeSceneGeometryResult? published = null;
        Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeGeometry(token));
        Assert.Null(published);
    }

    /// <summary>Canceled and resource-exhausted analyses publish nothing while prepared lane reuse retains the spent-work counter.</summary>
    [Fact]
    public void CancellationAndPersistentBudgetFailureCannotPublishGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, factors) = Prepare(Source());
        owner.PrepareArmatures([factors], token);
        var canceled = new CancellationToken(true);
        BlendNativeSceneGeometryResult? published = null;
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => published = owner.AnalyzeGeometry(canceled)).CancellationToken);
        Assert.Null(published);
        var complete = owner.AnalyzeGeometry(token);
        Assert.Equal(3, complete.Phases.Count);
        owner.ChargeWork(SceneSourcePoseBounds.MaximumWorkItems - owner.WorkItems);
        var failure = Assert.Throws<NotSupportedException>(() => published = owner.AnalyzeGeometry(token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Null(published);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, owner.WorkItems);
    }

    /// <summary>Equal-sized foreign layouts or poses cannot borrow another window's rigid hierarchy evidence or spend geometry work.</summary>
    [Fact]
    public void RigidGeometryRejectsForeignWindowEvidenceBeforeChargingWork()
    {
        var token = TestContext.Current.CancellationToken;
        var (owner, _, _) = Prepare(Source());
        var (other, _, _) = Prepare(Source());
        BlendNativeHierarchyWindow? captured = null;
        BlendNativeHierarchyWindow? foreign = null;
        owner.Analyze((phase, _, _, window) =>
        {
            if (phase is null) captured = window;
            return true;
        }, token);
        other.Analyze((phase, _, _, window) =>
        {
            if (phase is null) foreign = window;
            return true;
        }, token);
        var current = Assert.IsType<BlendNativeHierarchyWindow>(captured);
        var different = Assert.IsType<BlendNativeHierarchyWindow>(foreign);
        Assert.Equal(current.Layout.NodeCount, different.Layout.NodeCount);
        Assert.Same(current.SourcePose.WorldMatrices[2], current.Hierarchy[2].SourceDocumentWorld);
        var charged = 0;
        Action<int> charge = count => charged += count;

        Assert.Throws<ArgumentException>(() => BlendNativePlacementGeometry.Enclose(
            current with { Layout = different.Layout }, 2, 0, token, charge));
        Assert.Throws<ArgumentException>(() => BlendNativePlacementGeometry.Enclose(
            current with { SourcePose = different.SourcePose }, 2, 0, token, charge));
        Assert.Throws<ArgumentException>(() => BlendNativePlacementGeometry.Enclose(
            current with { Layout = different.Layout, SourcePose = different.SourcePose }, 2, 0, token, charge));
        Assert.Equal(0, charged);
    }

    /// <summary>Creates the existing exact hierarchy and source-bound measured static recipe without preparing any geometry.</summary>
    /// <param name="source">The immutable original geometry and phase owner.</param>
    /// <param name="scale">The shared finite output scale.</param>
    /// <returns>The persistent owner, cache and original skin recipe.</returns>
    private static (BlendNativeHierarchyPreparation Owner, BlendGrannySrtPreparation Preparation, BlendArmatureStaticBounds Factors)
        Prepare(ModelDocument source, double scale = 1)
    {
        var token = TestContext.Current.CancellationToken;
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);
        var preparation = new BlendGrannySrtPreparation();
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token), layout, preparation, scale, token);
        return (owner, preparation, BlendArmatureStaticBounds.Create(source, 0, scale, Identity, Identity, token));
    }

    /// <summary>Retains one raw skin placement, two unskinned instances and absent-track/zero-duration original phases.</summary>
    /// <param name="profile">Zero is qualified; one through three select unsupported domains; four retains partial raw byte sums.</param>
    /// <returns>A small source-only scene with observably different original normal amplitudes.</returns>
    private static ModelDocument Source(int profile = 0)
    {
        SceneVertex[] skinned =
        [new(Vector3.Zero, new Vector3(2, 1, .5f), Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.Zero, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)];
        SceneVertex[] plain =
        [new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)];
        var influences = profile == 1
            ? new SceneSkinInfluences(4, Slots, OrdinaryWeights)
            : SceneSkinInfluences.FromGranny2FourWeightSse(Slots, profile == 4 ? PartialBytes : FullBytes);
        var primitive = new ScenePrimitive("raw", profile == 1 ? plain : skinned, Triangle, skinInfluences: influences,
            morphTargets: profile == 2 ? [new SceneMorphTarget("morph", ZeroDeltas)] : null)
        {
            PointIndices = profile == 3 ? new ScenePointIndices(3, Triangle) : null
        };
        return new ModelDocument("fixture", "complete native geometry", [new SceneDefinition("scene", Roots)],
            [new SceneNode("joint", Matrix4x4.Identity),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0, skinIndex: 0),
                new SceneNode("same", new SceneTrs(new Vector3(2, 0, 0), Quaternion.Identity, Vector3.One), meshIndex: 1),
                new SceneNode("same", new SceneTrs(new Vector3(-3, 0, 0), Quaternion.Identity, Vector3.One), meshIndex: 1)],
            [new SceneMesh("raw", [primitive]), new SceneMesh("plain", [new ScenePrimitive("plain", plain, Triangle)])],
            skins: [new SceneSkin("skin", RootNode, Binds)],
            animations: [new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")]),
                new SceneAnimation("same", [], durationSeconds: 0, clock: new SceneAnimationClock(0, 1, 0, 1, SceneAnimationCycle.Clamp))],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }
}
