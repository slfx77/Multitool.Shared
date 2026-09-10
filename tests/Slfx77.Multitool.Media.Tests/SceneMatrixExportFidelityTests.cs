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
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey, "STEP_PREVIOUS")]
    [InlineData(SceneMatrixInterpolation.NextKey, "STEP_NEXT")]
    [InlineData(SceneMatrixInterpolation.LinearClamped, "LINEAR_CLAMPED")]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, "LINEAR_EXTRAPOLATED_END")]
    public void MatrixOnlyClipRetainsExactBinaryMatricesAndPolicy(SceneMatrixInterpolation policy, string expectedPolicy)
    {
        var source = Fixture(policy, mixed: false);
        var model = RoundTrip(source);
        Assert.Empty(model.LogicalAnimations);
        Assert.Equal(Matrix4x4.Identity, model.LogicalNodes[0].LocalMatrix);
        var restMatrices = model.Extras!["multitoolNodeMatrices"]!;
        Assert.Equal(1, restMatrices["version"]!.GetValue<int>());
        var rest = Assert.Single(restMatrices["nodes"]!.AsArray())!;
        Assert.Equal(0, rest["node"]!.GetValue<int>());
        Assert.Equal(new float[] { 1, 3, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 7, 0, 0, 1 },
            rest["matrix"]!.AsArray().Select(static component => component!.GetValue<float>()));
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
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
    }

    /// <summary>Source clip indices remain distinct from actual standard animation indices when labels repeat.</summary>
    [Fact]
    public void MixedClipsRetainSourceAndStandardIndexAssociations()
    {
        var model = RoundTrip(Fixture(SceneMatrixInterpolation.LinearClamped, mixed: true));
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

    /// <summary>Matrix geometry includes a shear and a singular negative scale that cannot safely be decomposed.</summary>
    private static SceneDocument Fixture(SceneMatrixInterpolation policy, bool mixed)
    {
        var first = Matrix4x4.Identity;
        first.M12 = 3; first.M41 = 7;
        var last = Matrix4x4.Identity;
        last.M11 = 0; last.M22 = -2; last.M12 = 5; last.M41 = 13;
        var matrix = new SceneMatrixTrack(0, [1, 3], [first, last], policy);
        var transform = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 6], [0, 0, 0, 6, 0, 0]);
        var firstClip = new SceneAnimation("same", [], "{\"nativeClip\":17}", matrixTracks: [matrix], durationSeconds: 9);
        SceneAnimation[] clips = mixed
            ? [firstClip, new SceneAnimation("same", [], transformTracks: [transform]),
               new SceneAnimation("same", [], transformTracks: [transform], matrixTracks: [matrix])]
            : [firstClip];
        return new SceneDocument("fixture", "matrix", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("same", first), new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [], animations: clips);
    }

    /// <summary>All assertions inspect the actual binary graph after parsing.</summary>
    private static ModelRoot RoundTrip(SceneDocument source) => ModelRoot.ParseGLB(GltfExporter.Encode(
        SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, TestContext.Current.CancellationToken), TestContext.Current.CancellationToken));
}
