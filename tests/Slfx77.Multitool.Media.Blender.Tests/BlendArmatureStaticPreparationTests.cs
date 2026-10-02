// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises conditional static preparation and its real hierarchy/position consumers without claiming Blender readback parity.</summary>
public sealed class BlendArmatureStaticPreparationTests
{
    private static readonly int[] OneNode = [0];
    private static readonly int[] JointNode = [1];
    private static readonly int[] MeshNode = [2];
    private static readonly int[] SceneRoots = [0, 2];
    private static readonly int[] Triangle = [0, 1, 2];
    private static readonly int[] JointSlots = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] RawWeights = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Translation = [1, 0, 0, 1.5f, 0, 0];
    private static readonly int?[] PhaseIndices = [null, 0, 1];
    private static readonly Vector3[] Positions = [new(2, 1, -1), new(3, 1, -1), new(2, 2, -1)];
    private static readonly Matrix4x4[] TranslationBinds = [Matrix4x4.CreateTranslation(-3, 0, 0)];
    private static readonly Matrix4x4 ProperRest = new(0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 6, -8, 2, 1);

    /// <summary>Translation, rotation, nonuniform scale, shear and reflection remain in their correct noncommuting factors.</summary>
    /// <param name="reflected">Whether the original bind reverses its third axis while the rest reference stays proper.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoncommutingBindsProduceProperConditionalRestsAndWholeBoxHelpers(bool reflected)
    {
        var token = TestContext.Current.CancellationToken;
        var inverseBind = new Matrix4x4(.125f, -.25f, 0, 0, .5f, 0, 0, 0, 0, 0, reflected ? -2 : 2, 0,
            3.25f, 1.5f, reflected ? 4 : -4, 1);
        var source = BindDocument(inverseBind);
        var layout = BlendNativeHierarchyLayout.Create(source, OneNode, token);
        var charged = 0;
        var bounds = BlendArmatureStaticPreparation.Prepare(layout, 0, .125, token, count => charged += count);
        var rest = Assert.Single(bounds.RestMatrices);
        var helper = Assert.Single(bounds.HelperParentInverses);

        Assert.Same(source, bounds.Source);
        Assert.Equal(OneNode, bounds.JointNodeIndices);
        bounds.RequireSource(source, 0, .125);
        Assert.Equal(1, charged);
        Assert.True(BlendArmatureStaticPreparation.EstimateRetainedBytes(layout, 0) >= bounds.RetainedBytes);
        Contains(rest.Components, ProperRest);
        Contains(helper.Components, StoredDoubleProduct(ProperRest, inverseBind));
        foreach (var upper in new[] { false, true })
        {
            var storedRest = StoredCorner(rest, upper);
            Contains(rest.Components, storedRest);
            Contains(helper.Components, StoredDoubleProduct(storedRest, inverseBind));
        }
        Assert.True(rest.Components[12].High > rest.Components[12].Low);
        Assert.True(Math.Abs(StoredDoubleProduct(inverseBind, ProperRest).M41) > helper.Components[12].Magnitude());
        Assert.Equal(inverseBind, Assert.Single(source.Skins[0].InverseBindMatrices));
        Assert.Equal(Matrix4x4.Identity, Assert.Single(source.Nodes).LocalTransform);
    }

    /// <summary>A singular authored bind uses the identity reference condition while retaining its complete singular helper.</summary>
    [Fact]
    public void SingularBindFallbackDoesNotReplaceTheAuthoredInverseBind()
    {
        var token = TestContext.Current.CancellationToken;
        var inverseBind = Matrix4x4.CreateScale(0, 2, 3);
        inverseBind.Translation = new Vector3(5, -6, 7);
        var source = BindDocument(inverseBind);
        var layout = BlendNativeHierarchyLayout.Create(source, OneNode, token);
        var bounds = BlendArmatureStaticPreparation.Prepare(layout, 0, 1, token);

        Contains(Assert.Single(bounds.RestMatrices).Components, Matrix4x4.Identity);
        Contains(Assert.Single(bounds.HelperParentInverses).Components, inverseBind);
        Assert.True(bounds.RestMatrices[0].Components[0].High > bounds.RestMatrices[0].Components[0].Low);
        Assert.Equal(inverseBind, Assert.Single(source.Skins[0].InverseBindMatrices));
        Assert.Equal(SceneSkinBindMode.InverseBind, source.Skins[0].BindMode);
        Assert.Empty(source.Animations);
    }

    /// <summary>Cancellation and caller budget failures publish no partial recipe and never refund already admitted joint work.</summary>
    [Fact]
    public void PreparationRetainsWorkChargesAcrossFailedAndCanceledAttempts()
    {
        var token = TestContext.Current.CancellationToken;
        var source = BindDocument(Matrix4x4.Identity);
        var layout = BlendNativeHierarchyLayout.Create(source, OneNode, token);
        var charged = 0;
        BlendArmatureStaticBounds? published = null;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            published = BlendArmatureStaticPreparation.Prepare(layout, 0, 1, cancellation.Token, count =>
            {
                charged += count;
                cancellation.Cancel();
            })).CancellationToken);
        Assert.Null(published);
        Assert.Equal(1, charged);
        Assert.Throws<OperationCanceledException>(() => BlendArmatureStaticPreparation.Prepare(layout, 0, 1,
            cancellation.Token, count => charged += count));
        Assert.Equal(1, charged);
        var failure = SceneBoundResourceFailure.Create("The persistent test allowance is exhausted.");
        Assert.Same(failure, Record.Exception(() => published = BlendArmatureStaticPreparation.Prepare(layout, 0, 1,
            token, _ => throw failure)));
        Assert.Null(published);
        var completed = BlendArmatureStaticPreparation.Prepare(layout, 0, 1, token, count => charged += count);
        Assert.Equal(2, charged);
        Assert.Same(source, completed.Source);
        Assert.Throws<ArgumentException>(() => completed.RequireSource(BindDocument(Matrix4x4.Identity), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BlendArmatureStaticPreparation.Prepare(layout, 1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => BlendArmatureStaticPreparation.Prepare(layout, 0, 0, token));
    }

    /// <summary>Prepared original-order bindings are cached once and compare real rest, moving and absent-track position windows.</summary>
    [Fact]
    public void CoordinatorPreparedBindingsFeedCompletePhasePositionBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MovingDocument();
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, MeshNode, token);
        var coordinator = BlendNativeHierarchyPreparation.Create(evaluator, layout, new BlendGrannySrtPreparation(), 1, token);
        var bindings = coordinator.PrepareArmatures(token);
        var preparedWork = coordinator.WorkItems;
        Assert.Equal(2, bindings.Count);
        Assert.Same(bindings, coordinator.PrepareArmatures(token));
        Assert.Equal(preparedWork, coordinator.WorkItems);
        for (var index = 0; index < bindings.Count; index++)
        {
            Assert.Same(layout, bindings[index].Layout);
            bindings[index].StaticBounds.RequireSource(source, index, 1);
        }
        if (bindings is IList<BlendArmatureSceneBinding> mutable)
            Assert.Throws<NotSupportedException>(() => mutable[0] = bindings[1]);
        var influences = source.Meshes[0].Primitives[0].SkinInfluences!;
        var weights = BlendNativeSkinWeights.Prepare(influences, influences, Positions.Length, 1, token, coordinator.ChargeWork);
        var accepted = new List<int?>();
        var rejected = 0;
        var result = coordinator.Analyze((phase, first, last, window) =>
        {
            Assert.Same(source, window.SourcePose.Document);
            var maximum = 0d;
            Span<B> differences = stackalloc B[3];
            for (var skin = 0; skin < bindings.Count; skin++)
            {
                var binding = bindings[skin];
                var palette = binding.Enclose(window, token);
                for (var vertex = 0; vertex < Positions.Length; vertex++)
                {
                    var error = BlendNativeSkinPositionBounds.Enclose(weights, vertex, Positions[vertex], Positions[vertex],
                        window.SourcePose.SkinMatrices[skin], palette, window.Output.IdealSourceTransform, binding.MeshWorld,
                        differences, token);
                    foreach (var lane in differences) Assert.InRange(0d, lane.Low, lane.High);
                    maximum = Math.Max(maximum, error);
                }
            }
            if (maximum > .1)
            {
                Assert.Equal(0, phase);
                Assert.True(first < last);
                rejected++;
                return false;
            }
            accepted.Add(phase);
            return true;
        }, token);

        Assert.Equal(3, result.PhaseCount);
        Assert.Equal(PhaseIndices, accepted.Distinct());
        Assert.Equal(accepted.Count, result.AcceptedWindowCount);
        Assert.True(rejected > 0);
        Assert.True(coordinator.WorkItems > preparedWork);
        var completeWork = coordinator.WorkItems;
        Assert.Same(bindings, coordinator.PrepareArmatures(token));
        Assert.Equal(completeWork, coordinator.WorkItems);
        Assert.Throws<OperationCanceledException>(() => coordinator.PrepareArmatures(new CancellationToken(true)));
        Assert.Equal(completeWork, coordinator.WorkItems);
        Assert.Equal(RawWeights, influences.Granny2FourWeightBytes);
        Assert.Equal(JointSlots, influences.JointIndices);
        Assert.Equal(100, source.Nodes[2].LocalTransform.M41);
        Assert.All(source.Skins, skin => Assert.Equal(TranslationBinds, skin.InverseBindMatrices));
    }

    /// <summary>A rejected aggregate reservation keeps attempted work and cannot cache a partial original-skin batch.</summary>
    [Fact]
    public void FailedCoordinatorPreparationKeepsItsPersistentBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MovingDocument();
        var layout = BlendNativeHierarchyLayout.Create(source, MeshNode, token);
        var coordinator = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token), layout,
            new BlendGrannySrtPreparation(), 1, token, retainedContextBytes: 256L * 1024 * 1024);
        IReadOnlyList<BlendArmatureSceneBinding>? published = null;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var failure = Assert.Throws<NotSupportedException>(() => published = coordinator.PrepareArmatures(token));
            Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
            Assert.Null(published);
            Assert.Equal(attempt * source.Skins.Count, coordinator.WorkItems);
        }
    }

    /// <summary>Creates a static exact source whose single inverse bind is not altered by reference preparation.</summary>
    private static ModelDocument BindDocument(Matrix4x4 inverseBind) => new("fixture", "conditional rest",
        [new SceneDefinition("same", OneNode)], [new SceneNode("same", Matrix4x4.Identity)], [],
        skins: [new SceneSkin("same", OneNode, [inverseBind])],
        units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);

    /// <summary>Retains duplicate original skins, a moving ordinary joint and unrelated root-parented mesh placement.</summary>
    private static ModelDocument MovingDocument()
    {
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(JointSlots, RawWeights);
        var primitive = new ScenePrimitive("triangle", Positions.Select(static position =>
            new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero)), Triangle, skinInfluences: influences);
        return new ModelDocument("fixture", "prepared armature", [new SceneDefinition("same", SceneRoots)],
            [new SceneNode("same", Trs(2), JointNode), new SceneNode("same", Trs(1)),
                new SceneNode("same", Trs(100), meshIndex: 0, skinIndex: 0)], [new SceneMesh("same", [primitive])],
            skins: [new SceneSkin("same", JointNode, TranslationBinds), new SceneSkin("same", JointNode, TranslationBinds)],
            animations: [new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, Times, Translation)], durationSeconds: 1),
                new SceneAnimation("same", [], durationSeconds: 1,
                    clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }

    /// <summary>Uses ordinary authored identity rotation and scale with an observable local translation.</summary>
    private static SceneTrs Trs(float x) => new(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.One);

    /// <summary>Chooses representable Float32 corners inside the supplied condition instead of treating double endpoints as stored values.</summary>
    private static Matrix4x4 StoredCorner(SceneAffineMatrixEnvelope envelope, bool upper)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                var interval = envelope.Components[row * 4 + column];
                var endpoint = upper ? interval.High : interval.Low;
                var stored = (float)endpoint;
                if (upper && stored > endpoint) stored = MathF.BitDecrement(stored);
                if (!upper && stored < endpoint) stored = MathF.BitIncrement(stored);
                result[row, column] = stored;
            }
        return result;
    }

    /// <summary>Evaluates one possible binary64 helper association with explicit Float32 storage, independently of interval operations.</summary>
    private static Matrix4x4 StoredDoubleProduct(Matrix4x4 left, Matrix4x4 right)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                double sum = 0;
                for (var term = 0; term < 4; term++) sum += (double)left[row, term] * right[term, column];
                result[row, column] = (float)sum;
            }
        return result;
    }

    /// <summary>Checks all sixteen stored lanes against a complete conditional enclosure.</summary>
    private static void Contains(IReadOnlyList<B> bounds, Matrix4x4 matrix)
    {
        Assert.Equal(16, bounds.Count);
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
                Assert.InRange((double)matrix[row, column], bounds[row * 4 + column].Low, bounds[row * 4 + column].High);
    }
}
