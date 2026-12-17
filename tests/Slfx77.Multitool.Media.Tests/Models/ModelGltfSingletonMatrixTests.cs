// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks ordinary singleton matrix factoring through real GLB playback and independent source/rest retention.</summary>
public sealed class ModelGltfSingletonMatrixTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-singleton-").FullName;

    /// <summary>Deletes only this test instance's resolved temporary output directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Disposal must refuse deletion outside the test-owned temporary directory.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) +
                   Path.DirectorySeparatorChar;
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-glb-singleton-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The singleton matrix test does not own this directory.");
        }

        Directory.Delete(path, true);
    }

    /// <summary>Distinct reflected/sheared rest and clip matrices survive exact-node skinning and ordinary parent animation.</summary>
    /// <param name="componentParent">Whether the matrix's parent also has ordinary linear translation and rotation tracks.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedSingletonPreservesRestSkinClipIdentityAndRawMatrixBits(bool componentParent)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(componentParent);
        var original = source.Nodes[0];
        var track = source.Animations[0].MatrixTracks[0];
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        var retained = Assert.Single(plan.GrannySrt.Tracks);
        Assert.Same(track, retained.Source);
        Assert.Same(track, retained.Factors.Input.OrdinaryMatrix);
        Assert.Null(retained.Factors.Input.GrannySource);
        Assert.Equal(0, retained.Factors.Input.MaximumAbsoluteComponentError);
        Assert.Equal(new float[] { 0, 1 }, retained.Factors.Times);
        Assert.All(retained.Factors.Segments,
            static segment => Assert.Equal(SceneInterpolation.Step, segment.Interpolation));
        Assert.DoesNotContain(plan.Fidelity.Rows,
            static row => row.ReasonCode.StartsWith("animation.granny-srt", StringComparison.Ordinal));
        Assert.Contains(plan.Fidelity.Rows,
            static row => row.ReasonCode == "animation.singleton-matrix-local" && row.Bounds!.ObservedError == 0);
        var path = Path.Combine(_directory, "singleton.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(path);
        var clip = Assert.Single(graph.LogicalAnimations);
        Assert.Equal("idle", clip.Name);
        Assert.Equal(1, clip.Duration);
        Assert.Equal(0, Assert.Single(graph.LogicalSkins).GetJoint(0).Joint.LogicalIndex);
        Assert.Equal(source.Skins[0].InverseBindMatrices[0], graph.LogicalSkins[0].GetJoint(0).InverseBindMatrix);
        var helper = plan.GrannySrt.Recipes[0].HelperNodeIndex;
        Assert.Equal(helper, graph.LogicalNodes[0].VisualParent.LogicalIndex);
        Assert.Equal(1, graph.LogicalNodes[helper].VisualParent.LogicalIndex);

        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        CheckPositions(pose, graph, null, 0, result.Fidelity);
        var restWorld = graph.LogicalNodes[0].WorldMatrix;
        foreach (var seconds in new[] { 0, 1, .25f, .75f, 0 })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            CheckPositions(pose, graph, clip, seconds, result.Fidelity);
        }

        Assert.NotEqual(restWorld, graph.LogicalNodes[0].GetWorldMatrix(clip, 0));
        evaluator.EvaluateRest(pose, token);
        CheckPositions(pose, graph, null, 0, result.Fidelity);

        var extras = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!;
        Assert.Null(extras["multitoolMatrixAnimations"]);
        Assert.Null(extras[ModelGltfGrannySrtMetadata.ExtrasName]);
        var carrier = extras[ModelGltfSingletonMatrixMetadata.ExtrasName]!;
        Assert.Equal("sourceMetadataOnly", carrier["execution"]!.GetValue<string>());
        var encodedClip = Assert.Single(carrier["clips"]!.AsArray())!;
        Assert.Equal(0, encodedClip["clip"]!.GetValue<int>());
        Assert.Equal(0, encodedClip["animation"]!.GetValue<int>());
        var encoded = Assert.Single(encodedClip["tracks"]!.AsArray())!;
        Assert.Equal(0, encoded["sourceTrack"]!.GetValue<int>());
        Assert.Equal(helper, encoded["helperNode"]!.GetValue<int>());
        Assert.Equal("STEP_NEXT", encoded["interpolation"]!.GetValue<string>());
        Assert.Equal(track.Times, graph.LogicalAccessors[encoded["input"]!.GetValue<int>()].AsScalarArray());
        var raw = Assert.Single(graph.LogicalAccessors[encoded["output"]!.GetValue<int>()].AsMatrix4x4Array());
        Assert.Equal(Bits(track.Matrices[0]), Bits(raw));
        var readback = SceneGlbImporter.Read(await File.ReadAllBytesAsync(path, token), "singleton",
            cancellationToken: token);
        Assert.All(readback.Animations, static animation => Assert.Empty(animation.MatrixTracks));
        Assert.Same(original, source.Nodes[0]);
        Assert.Same(track, source.Animations[0].MatrixTracks[0]);
        Assert.Null(original.LocalTrs);
        Assert.NotEqual(original.LocalTransform, raw);
    }

    /// <summary>Moving matrices and transform bases remain explicit failures rather than borrowing singleton evidence.</summary>
    /// <param name="basis">Whether the unsupported feature is an affine basis rather than a moving matrix.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MovingMatricesAndBasesStillRefuseBeforeOutput(bool basis)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(false, basis ? "basis" : "moving");
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, static row => row.ReasonCode == "animation.extension-unsupported");
        var path = Path.Combine(_directory, "refused.glb");
        Assert.Throws<NotSupportedException>(() => writer.ResolveFidelity(plan, token));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), token));
        Assert.False(File.Exists(path));
    }

    /// <summary>Original malformed/canceled input cannot publish a partial singleton factor result.</summary>
    [Fact]
    public void SingletonPreparationRetainsValidationAndCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var invalid = Matrix4x4.Identity;
        invalid.M12 = float.NaN;
        var track = new SceneMatrixTrack(0, [0], [invalid], SceneMatrixInterpolation.NextKey);
        var clip = new SceneAnimation("invalid", [], matrixTracks: [track], durationSeconds: 1);
        Assert.Throws<InvalidDataException>(() => ModelGltfSingletonMatrix.Prepare(clip, track, token));
        var source = Fixture(false);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfSingletonMatrix.Prepare(source.Animations[0],
            source.Animations[0].MatrixTracks[0], canceled.Token));
    }

    /// <summary>Builds a Reporter-shaped split rig with distinct reflected shear at rest and in a held animation.</summary>
    /// <param name="componentParent">Adds ordinary linear translation and quaternion channels on the parent.</param>
    /// <param name="unsupported">Optional independent unsupported moving-matrix or post-transform case.</param>
    /// <returns>An unchanged source document with one exact-index joint, authored parent TRS and small skinned geometry.</returns>
    private static ModelDocument Fixture(bool componentParent, string? unsupported = null)
    {
        var rest = Matrix4x4.Identity;
        rest.M11 = .99999994f;
        rest.M33 = -.99999994f;
        rest.M12 = .125f;
        rest.M41 = .125f;
        var held = rest;
        held.M11 = 1;
        held.M33 = -1;
        held.M12 = .25f;
        held.M41 = 0;
        var second = held;
        second.M41 = .05f;
        var matrix = unsupported == "moving"
            ? new SceneMatrixTrack(0, [0, 1], [held, second], SceneMatrixInterpolation.NextKey)
            : new SceneMatrixTrack(0, [0], [held], SceneMatrixInterpolation.NextKey);
        SceneTransformTrack[] transforms = componentParent
            ?
            [
                new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, .02f, 0, 0]),
                new SceneTransformTrack(1, SceneTransformProperty.Rotation, [0, 1],
                    [0, 0, 0, 1, 0, 0, .005f, .9999875f])
            ]
            : [];
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(.01f, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(0, .01f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ], [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        return new ModelDocument("fixture", "ordinary singleton", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("Box07_scaleShear", rest, meshIndex: 0, skinIndex: 0),
                new SceneNode("Box07", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [0])
            ],
            [new SceneMesh("mesh", [primitive])], [new SceneMaterial("plain", Vector4.One, unlit: true)],
            animations:
            [
                new SceneAnimation("idle", [], transformTracks: transforms, matrixTracks: [matrix], durationSeconds: 1,
                    transformBases: unsupported == "basis"
                        ? [new SceneTransformBasis(1, Matrix4x4.CreateTranslation(.01f, 0, 0))]
                        : null)
            ],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 1)]);
    }

    /// <summary>Compares every actual saved single-influence palette result with the unchanged source evaluator.</summary>
    /// <param name="pose">The published source rest or clip pose.</param>
    /// <param name="graph">The reloaded GLB.</param>
    /// <param name="clip">The saved clip, or null for independent rest.</param>
    /// <param name="seconds">Requested clip second.</param>
    /// <param name="fidelity">The complete writer report containing the unchanged skin-position allowance.</param>
    private static void CheckPositions(ScenePoseWorkspace pose, ModelRoot graph, Animation? clip, float seconds,
        ModelFidelityReport fidelity)
    {
        var row = Assert.Single(fidelity.Rows,
            static item => item.ReasonCode == "node.skinned-world-positions-bounded" && item.Target.Index == 0);
        Assert.Equal(.0005, row.Bounds!.MaximumError);
        var bound = Assert.IsType<double>(row.Bounds.ObservedError);
        var (joint, inverse) = graph.LogicalSkins[0].GetJoint(0);
        var palette = inverse * (clip is null ? joint.WorldMatrix : joint.GetWorldMatrix(clip, seconds));
        var positions = graph.LogicalMeshes[0].Primitives[0].GetVertexAccessor("POSITION").AsVector3Array();
        var expected = pose.GetWorldPositions(0).ToArray();
        for (var vertex = 0; vertex < positions.Count; vertex++)
        {
            Assert.InRange(Vector3.Distance(expected[vertex], Vector3.Transform(positions[vertex], palette)), 0, bound);
        }
    }

    /// <summary>Returns exact row-major scalar bit patterns, including signed zero and tiny shear lanes.</summary>
    /// <param name="matrix">An authored or binary-accessor matrix.</param>
    /// <returns>All sixteen unmodified scalar bit patterns.</returns>
    private static int[] Bits(Matrix4x4 matrix)
    {
        return Enumerable.Range(0, 16)
            .Select(index => BitConverter.SingleToInt32Bits(matrix[index / 4, index % 4])).ToArray();
    }
}
