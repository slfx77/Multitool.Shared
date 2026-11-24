// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises coordinator ownership of bindings conditional on explicitly synthetic static factors.</summary>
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
    private static readonly Vector3[] Positions = [new(2, 1, -1), new(3, 1, -1), new(2, 2, -1)];
    private static readonly Matrix4x4[] TranslationBinds = [Matrix4x4.CreateTranslation(-3, 0, 0)];

    private static readonly SceneAffineMatrixEnvelope[] FixedRests =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(3, 0, 0))];

    private static readonly SceneAffineMatrixEnvelope[] FixedHelpers =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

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
