// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit numerical source-space evaluation without weakening legacy coordinate or other pose admission.</summary>
public sealed class ScenePoseSourceSpaceTests
{
    /// <summary>Declared source coordinates stay attached to the original owner and never change frames, palettes or positions.</summary>
    /// <param name="units">Whether the source declares centimeters.</param>
    /// <param name="basis">Whether the source declares negative-Z forward.</param>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void SourceCoordinatesRequireExplicitAdmissionAndDoNotAlterNumericalPose(bool units, bool basis)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(units, basis);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(source, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(source, token));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var baseline = new ScenePoseEvaluator(Fixture(false, false), token);
        var reference = baseline.CreateWorkspace(0, token);
        baseline.EvaluateRest(reference, token);

        Assert.Same(source, evaluator.Document);
        Assert.Same(source, pose.Document);
        Assert.Same(source.Units, evaluator.Document.Units);
        Assert.Same(source.SourceBasis, evaluator.Document.SourceBasis);
        Assert.Same(source.Nodes[0], evaluator.Document.Nodes[0]);
        Assert.Same(source.Skins[0], evaluator.Document.Skins[0]);
        Assert.Equal(reference.LocalMatrices.ToArray(), pose.LocalMatrices.ToArray());
        Assert.Equal(reference.WorldMatrices.ToArray(), pose.WorldMatrices.ToArray());
        Assert.Equal(reference.GetSkinMatrices(0).ToArray(), pose.GetSkinMatrices(0).ToArray());
        Assert.Equal(reference.GetWorldPositions(0).ToArray(), pose.GetWorldPositions(0).ToArray());
        Assert.Equal(new Vector3(10, 20, 30), pose.WorldMatrices.Span[0].Translation);
        Assert.Equal(new Vector3(9, 18, 27), pose.GetSkinMatrices(0).Span[0].Translation);
        Assert.Equal(new Vector3(10, 20, 30), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(SceneGranny2Precision.Pc24, source.Nodes[0].Granny2Transform!.Value.Precision);
    }

    /// <summary>Deferring coordinate interpretation does not admit bad scene indices, absolute morphs, ordinary raw normals or stale metadata.</summary>
    [Fact]
    public void SourceSpaceRetainsAllOtherPoseValidation()
    {
        for (var invalid = 0; invalid < 4; invalid++)
        {
            var source = Fixture(true, true, invalid);
            Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateSourceSpace(source, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Null, cancellation and workspace scene-range checks remain explicit on the source-space path.</summary>
    [Fact]
    public void SourceSpaceCancellationAndOwnershipAdmissionRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(true, true);
        Assert.Throws<ArgumentNullException>(() => ScenePoseEvaluator.CreateSourceSpace(null!, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScenePoseEvaluator.CreateSourceSpace(source, canceled.Token));
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.CreateWorkspace(1, token));
        Assert.Throws<OperationCanceledException>(() => evaluator.CreateWorkspace(0, canceled.Token));
    }

    /// <summary>Creates one native translation joint and a separately transformed skinned mesh with exact source coordinates.</summary>
    /// <param name="units">Whether to retain an unapplied centimeter declaration.</param>
    /// <param name="basis">Whether to retain an unapplied negative-Z-forward declaration.</param>
    /// <param name="invalid">Optional independent malformed pose domain; minus one keeps the source valid.</param>
    /// <returns>An owned synthetic document without a runtime coordinate conversion.</returns>
    private static ModelDocument Fixture(bool units, bool basis, int invalid = -1)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(1, 2, 3), new Vector3(0, 0, 2), Vector4.One, Vector2.Zero),
            new(new Vector3(2, 2, 3), new Vector3(0, 0, 2), Vector4.One, Vector2.UnitX),
            new(new Vector3(1, 3, 3), new Vector3(0, 0, 2), Vector4.One, Vector2.UnitY)
        ];
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(
            [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]);
        if (invalid == 2) influences = new SceneSkinInfluences(4, influences.JointIndices, influences.Weights);
        SceneMorphTarget[] morphs = [];
        if (invalid == 1)
            morphs = [new SceneMorphTarget("absolute", [], absolutePositions: vertices.Select(static vertex => vertex.Position))];
        var primitive = new ScenePrimitive("raw", vertices, [0, 1, 2], morphTargets: morphs, skinInfluences: influences);
        var frame = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(10, 20, 30), Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc24);
        SceneNativeState[] native = [];
        if (invalid == 3) native = [new SceneNativeState(new SceneElementRef(SceneElementKind.Node, 9), "fixture.stale", 1, "{}")];
        return new ModelDocument("fixture", "source-space", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", frame, [1]),
                new SceneNode("mesh", Matrix4x4.CreateTranslation(999, 999, 999), meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("mesh", [primitive])], defaultSceneIndex: invalid == 0 ? 1 : 0, sourceIdentity: "source-space-fixture",
            skins: [new SceneSkin("skin", [0], [Matrix4x4.CreateTranslation(-1, -2, -3)], 0)],
            units: units ? new SceneUnits(.01, SceneValueProvenance.Authored) : null,
            sourceBasis: basis ? new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored, right: Vector3.UnitX) : null,
            nativeStates: native);
    }
}
