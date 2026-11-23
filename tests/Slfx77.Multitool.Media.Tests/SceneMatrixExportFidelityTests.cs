using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks explicit matrix metadata and actual decoded accessor contents without a lossy TRS fallback.</summary>
public sealed class SceneMatrixExportFidelityTests
{
    /// <summary>Matrix-only clips do not create invalid empty standard animations or lose shear and singular scale.</summary>
    /// <param name="policy">The exact authored interpolation policy.</param>
    /// <param name="expectedPolicy">Its declared matrix-protocol identifier.</param>
    /// <param name="intent">Viewer preservation or explicit matrix-sidecar interchange.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey, "STEP_PREVIOUS", GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.NextKey, "STEP_NEXT", GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, "LINEAR_CLAMPED", GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, "LINEAR_EXTRAPOLATED_END", GltfExportIntent.Viewer)]
    [InlineData(SceneMatrixInterpolation.PreviousKey, "STEP_PREVIOUS", GltfExportIntent.InterchangeWithMatrixSidecar)]
    [InlineData(SceneMatrixInterpolation.NextKey, "STEP_NEXT", GltfExportIntent.InterchangeWithMatrixSidecar)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, "LINEAR_CLAMPED",
        GltfExportIntent.InterchangeWithMatrixSidecar)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, "LINEAR_EXTRAPOLATED_END",
        GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void MatrixOnlyClipRetainsExactBinaryMatricesAndPolicy(SceneMatrixInterpolation policy,
        string expectedPolicy,
        GltfExportIntent intent)
    {
        var source = Fixture(policy, false, intent != GltfExportIntent.Viewer);
        var model = RoundTrip(source, intent);
        Assert.Empty(model.LogicalAnimations);
        if (intent == GltfExportIntent.Viewer)
        {
            Assert.Equal(Matrix4x4.Identity, model.LogicalNodes[0].LocalMatrix);
            var restMatrices = model.Extras!["multitoolNodeMatrices"]!;
            Assert.Equal(1, restMatrices["version"]!.GetValue<int>());
            var rest = Assert.Single(restMatrices["nodes"]!.AsArray())!;
            Assert.Equal(0, rest["node"]!.GetValue<int>());
            Assert.Equal(new float[] { 1, 3, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 7, 0, 0, 1 },
                rest["matrix"]!.AsArray().Select(static component => component!.GetValue<float>()));
        }
        else
        {
            Assert.Equal(Matrix4x4.CreateTranslation(7, -3, 2), model.LogicalNodes[0].LocalMatrix);
            Assert.Null(model.Extras!["multitoolNodeMatrices"]);
        }

        var extension = model.Extras!["multitoolMatrixAnimations"]!;
        Assert.Equal(1, extension["version"]!.GetValue<int>());
        var clip = Assert.Single(extension["clips"]!.AsArray())!;
        Assert.Equal(0, clip["clip"]!.GetValue<int>());
        Assert.Null(clip["animation"]);
        Assert.Equal(9, clip["duration"]!.GetValue<float>());
        Assert.Equal(17, clip["extras"]!["nativeClip"]!.GetValue<int>());
        var track = Assert.Single(clip["tracks"]!.AsArray())!;
        Assert.Equal(0, track["node"]!.GetValue<int>());
        Assert.Equal(expectedPolicy, track["interpolation"]!.GetValue<string>());
        var input = model.LogicalAccessors[track["input"]!.GetValue<int>()].AsScalarArray();
        var output = model.LogicalAccessors[track["output"]!.GetValue<int>()].AsMatrix4x4Array();
        Assert.Equal(source.Animations[0].MatrixTracks[0].Times, input);
        Assert.Equal(source.Animations[0].MatrixTracks[0].Matrices, output);
        Assert.Equal(new Vector3(8, 4, 0), Vector3.Transform(new Vector3(1, 1, 0), output[0]));
        Assert.Equal(new Vector3(13, 3, 0), Vector3.Transform(new Vector3(1, 1, 0), output[1]));
        Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
    }

    /// <summary>Source clip indices remain distinct from actual standard animation indices when labels repeat.</summary>
    /// <param name="intent">The explicit matrix-capable export policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void MixedClipsRetainSourceAndStandardIndexAssociations(GltfExportIntent intent)
    {
        var model = RoundTrip(Fixture(SceneMatrixInterpolation.LinearClamped, true,
            intent != GltfExportIntent.Viewer), intent);
        Assert.Equal(2, model.LogicalAnimations.Count);
        var clips = model.Extras!["multitoolMatrixAnimations"]!["clips"]!.AsArray();
        Assert.Equal(2, clips.Count);
        Assert.Equal(0, clips[0]!["clip"]!.GetValue<int>());
        Assert.Null(clips[0]!["animation"]);
        Assert.Equal(2, clips[1]!["clip"]!.GetValue<int>());
        Assert.Equal(1, clips[1]!["animation"]!.GetValue<int>());
        Assert.Equal("same", clips[0]!["name"]!.GetValue<string>());
        Assert.Equal("same", clips[1]!["name"]!.GetValue<string>());
        Assert.Equal(6, clips[1]!["duration"]!.GetValue<float>());
        Assert.Equal(new Vector3(3, 0, 0), Vector3.Transform(Vector3.Zero,
            model.LogicalNodes[1].GetLocalTransform(model.LogicalAnimations[1], 3).Matrix));
    }

    /// <summary>Matrix-sidecar interchange never hides a nonportable rest transform behind an identity node.</summary>
    /// <param name="withAnimation">Whether the scene also carries a full matrix animation.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MatrixSidecarInterchangeRejectsNonportableRestTransforms(bool withAnimation)
    {
        var source = Fixture(SceneMatrixInterpolation.PreviousKey, false);
        if (!withAnimation)
        {
            source = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes);
        }

        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source,
            GltfExportIntent.InterchangeWithMatrixSidecar, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source,
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
        Assert.Equal(3, source.Nodes[0].LocalTransform.M12);
        Assert.Equal(7, source.Nodes[0].LocalTransform.M41);
    }

    /// <summary>Appending the explicit mode preserves existing values, unknown-intent rejection and cancellation.</summary>
    [Fact]
    public void IntentValuesAndCancellationRemainExplicit()
    {
        Assert.Equal(0, (int)GltfExportIntent.Viewer);
        Assert.Equal(1, (int)GltfExportIntent.Interchange);
        Assert.Equal(2, (int)GltfExportIntent.InterchangeWithMatrixSidecar);
        var source = Fixture(SceneMatrixInterpolation.LinearClamped, true, true);
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGltfBuilder.Build(source, (GltfExportIntent)99,
            TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGltfBuilder.Build(source,
            GltfExportIntent.InterchangeWithMatrixSidecar, canceled.Token));
        var graph = SceneGltfBuilder.Build(source, GltfExportIntent.InterchangeWithMatrixSidecar,
            TestContext.Current.CancellationToken);
        Assert.Equal(GltfExportIntent.InterchangeWithMatrixSidecar, graph.Intent);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GltfDocument(graph.Model, "fixture", "unknown", (GltfExportIntent)99));
    }

    /// <summary>Matrix geometry includes a shear and a singular negative scale that cannot safely be decomposed.</summary>
    /// <param name="policy">The exact matrix interpolation policy.</param>
    /// <param name="mixed">Whether to interleave matrix-only, standard-only and mixed clips with duplicate names.</param>
    /// <param name="portableRest">Whether the bind pose fits standard glTF while the animation still contains shear.</param>
    /// <returns>A scene carrying independently authored matrix and optional standard animation channels.</returns>
    private static ModelDocument Fixture(SceneMatrixInterpolation policy, bool mixed, bool portableRest = false)
    {
        var first = Matrix4x4.Identity;
        first.M12 = 3;
        first.M41 = 7;
        var last = Matrix4x4.Identity;
        last.M11 = 0;
        last.M22 = -2;
        last.M12 = 5;
        last.M41 = 13;
        var matrix = new SceneMatrixTrack(0, [1, 3], [first, last], policy);
        var transform = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 6], [0, 0, 0, 6, 0, 0]);
        var firstClip =
            new SceneAnimation("same", [], "{\"nativeClip\":17}", matrixTracks: [matrix], durationSeconds: 9);
        SceneAnimation[] clips = mixed
            ?
            [
                firstClip, new SceneAnimation("same", [], transformTracks: [transform]),
                new SceneAnimation("same", [], transformTracks: [transform], matrixTracks: [matrix])
            ]
            : [firstClip];
        return new ModelDocument("fixture", "matrix", [new SceneDefinition("scene", [0, 1])],
        [
            new SceneNode("same", portableRest ? Matrix4x4.CreateTranslation(7, -3, 2) : first),
            new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
        ], [], animations: clips);
    }

    /// <summary>All assertions inspect the actual binary graph after parsing.</summary>
    /// <param name="source">The authored fixture.</param>
    /// <param name="intent">The explicit matrix-capable export intent.</param>
    /// <returns>The re-read GLB graph, including embedded sidecar accessors.</returns>
    private static ModelRoot RoundTrip(ModelDocument source, GltfExportIntent intent)
    {
        return ModelRoot.ParseGLB(GltfExporter.Encode(
            SceneGltfBuilder.Build(source, intent, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken));
    }
}
