// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises coordinator ownership and position comparisons conditional on explicitly synthetic static factors.</summary>
/// <remarks>The fixed test matrices are not native readback or production admission evidence.</remarks>
public sealed class BlendArmatureBindingPreparationTests
{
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

    private static readonly SceneAffineMatrixEnvelope[] FixedRests =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(3, 0, 0))];

    private static readonly SceneAffineMatrixEnvelope[] FixedHelpers =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

    /// <summary>Original-order bindings are cached once and compare rest, moving and absent-track position windows.</summary>
    [Fact]
    public void SuppliedBindingsFeedCompletePhasePositionBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MovingDocument();
        var coordinator = Coordinator(source);
        var conditions = FixedConditions(source);
        var bindings = coordinator.PrepareArmatures(conditions, token);
        var preparedWork = coordinator.WorkItems;
        Assert.Equal(2, bindings.Count);
        Assert.Same(bindings, coordinator.PrepareArmatures(conditions, token));
        Assert.Equal(preparedWork, coordinator.WorkItems);
        for (var index = 0; index < bindings.Count; index++)
        {
            Assert.Same(coordinator.Layout, bindings[index].Layout);
            Assert.Same(conditions[index], bindings[index].StaticBounds);
            bindings[index].StaticBounds.RequireSource(source, index, 1);
        }

        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<BlendArmatureSceneBinding>>(bindings)[0] = bindings[1]);
        var original = conditions[0];
        conditions[0] = conditions[1];
        Assert.Same(original, bindings[0].StaticBounds);
        Assert.Throws<ArgumentException>(() => coordinator.PrepareArmatures(conditions, token));
        conditions[0] = original;
        var influences = source.Meshes[0].Primitives[0].SkinInfluences!;
        var weights = BlendNativeSkinWeights.Prepare(influences, influences, Positions.Length, 1, token,
            coordinator.ChargeWork);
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
                    var error = BlendNativeSkinPositionBounds.Enclose(weights, vertex, Positions[vertex],
                        Positions[vertex],
                        window.SourcePose.SkinMatrices[skin], palette, window.Output.IdealSourceTransform,
                        binding.MeshWorld,
                        differences, token);
                    foreach (var lane in differences)
                    {
                        Assert.InRange(0d, lane.Low, lane.High);
                    }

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
        Assert.Same(bindings, coordinator.PrepareArmatures(conditions, token));
        Assert.Equal(completeWork, coordinator.WorkItems);
        Assert.Throws<OperationCanceledException>(() =>
            coordinator.PrepareArmatures(conditions, new CancellationToken(true)));
        Assert.Equal(completeWork, coordinator.WorkItems);
        Assert.Equal(RawWeights, influences.Granny2FourWeightBytes);
        Assert.Equal(JointSlots, influences.JointIndices);
        Assert.Equal(100, source.Nodes[2].LocalTransform.M41);
        Assert.All(source.Skins, skin => Assert.Equal(TranslationBinds, skin.InverseBindMatrices));
    }

    /// <summary>A rejected aggregate reservation retains attempted work without caching a partial original-skin batch.</summary>
    [Fact]
    public void FailedBindingReservationKeepsItsPersistentBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MovingDocument();
        var coordinator = Coordinator(source, 256L * 1024 * 1024);
        var conditions = FixedConditions(source);
        IReadOnlyList<BlendArmatureSceneBinding>? published = null;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var failure =
                Assert.Throws<NotSupportedException>(() => published = coordinator.PrepareArmatures(conditions, token));
            Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
            Assert.Null(published);
            Assert.Equal(attempt * source.Skins.Count, coordinator.WorkItems);
        }
    }

    /// <summary>Cancellation after an actual window keeps consumed work and cached factors but publishes no partial aggregate.</summary>
    [Fact]
    public void CanceledAnalysisRetainsWorkAndAllowsACompleteRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MovingDocument();
        var coordinator = Coordinator(source);
        var conditions = FixedConditions(source);
        var bindings = coordinator.PrepareArmatures(conditions, token);
        var preparedWork = coordinator.WorkItems;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        BlendNativeHierarchyResult? published = null;
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            published = coordinator.Analyze((_, _, _, _) =>
            {
                cancellation.Cancel();
                return true;
            }, cancellation.Token)).CancellationToken);
        Assert.Null(published);
        Assert.True(coordinator.WorkItems > preparedWork);
        var failedWork = coordinator.WorkItems;
        Assert.Throws<OperationCanceledException>(() => coordinator.PrepareArmatures(conditions, cancellation.Token));
        Assert.Equal(failedWork, coordinator.WorkItems);
        Assert.Same(bindings, coordinator.PrepareArmatures(conditions, token));
        Assert.Equal(3, coordinator.Analyze(static (_, _, _, _) => true, token).PhaseCount);
        Assert.True(coordinator.WorkItems > failedWork);
    }

    /// <summary>
    ///     Missing or foreign conditions cannot publish bindings, and completed factors cannot be replaced by equal new
    ///     owners.
    /// </summary>
    [Fact]
    public void BindingConditionsRequireCompleteOriginalIdentityAndStableOwners()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MovingDocument();
        var coordinator = Coordinator(source);
        var conditions = FixedConditions(source);
        IReadOnlyList<BlendArmatureSceneBinding>? published = null;
        Assert.Throws<ArgumentException>(() => published = coordinator.PrepareArmatures([], token));
        Assert.Throws<ArgumentException>(() =>
            published = coordinator.PrepareArmatures([conditions[1], conditions[0]], token));
        Assert.Throws<ArgumentException>(() =>
            published = coordinator.PrepareArmatures(FixedConditions(MovingDocument()), token));
        Assert.Throws<ArgumentException>(() =>
            published = coordinator.PrepareArmatures(FixedConditions(source, .5), token));
        Assert.Null(published);
        var failedWork = coordinator.WorkItems;
        var bindings = coordinator.PrepareArmatures(conditions, token);
        Assert.True(coordinator.WorkItems > failedWork);
        Assert.Throws<ArgumentException>(() => coordinator.PrepareArmatures(FixedConditions(source), token));
        Assert.Same(bindings, coordinator.PrepareArmatures(conditions, token));
    }

    /// <summary>Creates the real source/layout coordinator with an optional reservation for other live owners.</summary>
    private static BlendNativeHierarchyPreparation Coordinator(ModelDocument source, long retainedBytes = 0)
    {
        var token = TestContext.Current.CancellationToken;
        return BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            BlendNativeHierarchyLayout.Create(source, MeshNode, token), new BlendGrannySrtPreparation(), 1, token,
            retainedBytes);
    }

    /// <summary>
    ///     Supplies fixed synthetic R=translation(+3), H=identity conditions; no Blender storage is predicted or
    ///     measured.
    /// </summary>
    private static BlendArmatureStaticBounds[] FixedConditions(ModelDocument source, double optionScale = 1)
    {
        return Enumerable.Range(0, source.Skins.Count).Select(index => BlendArmatureStaticBounds.Create(source, index,
            optionScale, FixedRests, FixedHelpers, TestContext.Current.CancellationToken)).ToArray();
    }

    /// <summary>Retains duplicate original skins, a moving ordinary joint and unrelated root-parented mesh placement.</summary>
    private static ModelDocument MovingDocument()
    {
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(JointSlots, RawWeights);
        var primitive = new ScenePrimitive("triangle", Positions.Select(static position =>
            new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero)), Triangle, skinInfluences: influences);
        return new ModelDocument("fixture", "prepared armature", [new SceneDefinition("same", SceneRoots)],
            [
                new SceneNode("same", Trs(2), JointNode), new SceneNode("same", Trs(1)),
                new SceneNode("same", Trs(100), meshIndex: 0, skinIndex: 0)
            ], [new SceneMesh("same", [primitive])],
            skins:
            [
                new SceneSkin("same", JointNode, TranslationBinds), new SceneSkin("same", JointNode, TranslationBinds)
            ],
            animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, Times, Translation)],
                    durationSeconds: 1),
                new SceneAnimation("same", [], durationSeconds: 1,
                    clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
    }

    /// <summary>Uses ordinary authored identity rotation and scale with an observable local translation.</summary>
    private static SceneTrs Trs(float x)
    {
        return new SceneTrs(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.One);
    }
}
