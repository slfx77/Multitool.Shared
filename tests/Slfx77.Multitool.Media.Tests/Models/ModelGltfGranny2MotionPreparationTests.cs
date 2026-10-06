// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks that optional motion preparation is charged only after a useful raw-skin position rejection.</summary>
public sealed class ModelGltfGranny2MotionPreparationTests
{
    private static readonly float[] Times = [0, 1];
    private static readonly int[] Roots = [0, 1];
    private static readonly int[] Joint = [0];
    private static readonly int[] Slots = new int[12];
    private static readonly byte[] Bytes = [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];

    /// <summary>An already acceptable interval spends exactly the unchanged original source admission work.</summary>
    [Fact]
    public void AcceptedRawWindowDoesNotPrepareOptionalMotion()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);

        var result = evidence.MeasureWindowForAdmission(fixture.Written, fixture.Map, 0, .5f, .500001f, 0, token);

        Assert.NotNull(result);
        Assert.InRange(result.MaximumPositionError, 0, .0005);
        Assert.InRange(result.MaximumNormalErrorDegrees, 0, .1);
        Assert.Equal(1, evidence.Attempts);
        var progress = Snapshot(evidence);
        Assert.Equal(3L, progress["visitedVertices"]);
        Assert.Equal(OriginalSourceWork(fixture.Source, .5f, .500001f, token), progress["sourceWork"]);
    }

    /// <summary>A completed normal rejection avoids motion graphs even when the raw position bound also fails.</summary>
    [Fact]
    public void NormalRejectionDoesNotSpendOptionalPositionWork()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(true, token);
        var complete = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);
        var admission = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);

        var result = complete.MeasureWindow(fixture.Written, fixture.Map, 0, .25f, .75f, token);
        Assert.True(result.MaximumPositionError > .0005);
        Assert.True(result.MaximumNormalErrorDegrees > 89);
        Assert.Null(admission.MeasureWindowForAdmission(fixture.Written, fixture.Map, 0, .25f, .75f, 0, token));

        var expectedWork = OriginalSourceWork(fixture.Source, .25f, .75f, token);
        Assert.Equal(1, complete.Attempts);
        Assert.Equal(1, admission.Attempts);
        Assert.Equal(expectedWork, Snapshot(complete)["sourceWork"]);
        var rejected = Snapshot(admission);
        Assert.Equal(expectedWork, rejected["sourceWork"]);
        Assert.Equal(1L, rejected["visitedVertices"]);
        Assert.Equal(0, rejected["acceptedWindows"]);
    }

    /// <summary>A useful retry retains both charged attempts and visits all geometry before accepting common movement.</summary>
    [Fact]
    public void PositionRetryCompletesEveryVertexAndRetainsBothCharges()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var evidence = new ModelGltfGranny2StaticEvidence(fixture.Plan, fixture.Written, token);

        var result = evidence.MeasureWindowForAdmission(fixture.Written, fixture.Map, 0, .25f, .75f, 0, token);

        Assert.NotNull(result);
        Assert.InRange(result.MaximumPositionError, 0, .0005);
        Assert.InRange(result.MaximumNormalErrorDegrees, 0, .1);
        Assert.Equal(2, evidence.Attempts);
        var progress = Snapshot(evidence);
        Assert.Equal(4L, progress["visitedVertices"]);
        Assert.True(Assert.IsType<int>(progress["sourceWork"]) > OriginalSourceWork(fixture.Source, .25f, .75f, token));
        Assert.Equal(Bytes, fixture.Source.Meshes[0].Primitives[0].SkinInfluences!.Granny2FourWeightBytes);
    }

    /// <summary>Measures the original transform admission independently of optional destination or motion preparation.</summary>
    private static int OriginalSourceWork(ModelDocument source, float first, float last, CancellationToken token)
    {
        var work = 0;
        _ = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(source, token), 0, first, last,
            null, SceneSourcePoseBounds.MaximumWorkItems, count => work += count, token);
        return work;
    }

    /// <summary>Reads owned diagnostic counters without altering the evidence owner's state.</summary>
    private static Dictionary<string, object?> Snapshot(ModelGltfGranny2StaticEvidence evidence)
    {
        var snapshot = new OperationCanceledException();
        evidence.Progress.Attach(snapshot);
        return Assert.IsType<Dictionary<string, object?>>(snapshot.Data[ModelGltfHierarchyProgress.DataKey]);
    }

    /// <summary>Uses the existing native-sample, affine-factor, helper-channel and coordinate-root preparation pipeline.</summary>
    private static Fixture Prepare(bool changeWrittenNormal, CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc53);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var primitive = new ScenePrimitive("raw skin", vertices, [0, 1, 2],
            skinInfluences: SceneSkinInfluences.FromGranny2FourWeightSse(Slots, Bytes));
        var clip = new SceneAnimation("linear", [], matrixTracks:
            [new SceneMatrixTrack(0, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                new SceneGrannyCurve(1, 3, Times, [0, 0, 0, 1, 0, 0]), null, null,
                SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token))], durationSeconds: 1);
        var source = new ModelDocument("granny2", "motion preparation", [new SceneDefinition("scene", Roots)],
            [new SceneNode("joint", frame), new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("skin", [primitive])], animations: [clip],
            skins: [new SceneSkin("skin", Joint, [Matrix4x4.Identity], 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
        SceneValidation.ValidateStructure(source, token);
        var options = new ModelConvertOptions();
        var coordinates = ModelGltfCoordinates.Plan(source, options, token);
        var layers = ModelGltfLayers.Plan(source, options.Layers, token);
        var draw = ModelGltfDrawSelection.Plan(source, layers, token);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var recipes = new Dictionary<int, ModelGltfAffineNode> { [0] = new(source.Nodes.Count, identity, identity, 0, 0) };
        var track = clip.MatrixTracks[0];
        var input = ModelGltfGranny2AnimationInput.Prepare(clip, track, null, token);
        var factors = new ModelGltfGrannySrtPlan(recipes,
            [new ModelGltfGrannySrtTrack(0, 0, track, ModelGltfAnimatedAffineConversion.Lower(input, token))], [], [0], source);
        var nodes = source.Nodes.Select(node => new SceneNode(node.Name, node.LocalTransform,
            node.Children, node.MeshIndex, skinIndex: node.SkinIndex)).ToArray();
        var writtenPrimitive = new ScenePrimitive(primitive.Name, vertices.Select(vertex => new SceneVertex(vertex.Position,
            changeWrittenNormal ? Vector3.UnitX : vertex.Normal, vertex.Color, vertex.TexCoord)), primitive.Indices,
            skinInfluences: new SceneSkinInfluences(4, primitive.SkinInfluences!.JointIndices, primitive.SkinInfluences.Weights));
        var candidate = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes,
            [new SceneMesh("skin", [writtenPrimitive])], animations:
            [new SceneAnimation(clip.Name, [], transformTracks:
                ModelGltfGrannySrtAnimation.Channels(source, 0, factors, [], token), durationSeconds: 1)],
            skins: source.Skins, units: source.Units, sourceBasis: source.SourceBasis);
        var plan = new ModelGlbPlan(source, new ModelGlbEnvironment(new ModelGlbWriter(), 1_048_576), options,
            coordinates, layers, draw, new Dictionary<int, ModelGltfMaterialPlan>(), new Dictionary<int, ModelGltfImagePlan>(),
            recipes, new ModelFidelityReport([], token), [], token) { Granny2StaticDestination = candidate, GrannySrt = factors };
        var written = ModelGltfCoordinates.Apply(ModelGltfAffineLowering.Apply(candidate, recipes, token), coordinates, token);
        SceneValidation.ValidateStructure(written, token);
        return new Fixture(source, plan, written, ModelGltfAnimationMap.Create(1, Joint, [], token));
    }

    /// <summary>Retains exact original, candidate and animation identities throughout each behavioral check.</summary>
    private sealed record Fixture(ModelDocument Source, ModelGlbPlan Plan, ModelDocument Written, ModelGltfAnimationMap Map);
}
