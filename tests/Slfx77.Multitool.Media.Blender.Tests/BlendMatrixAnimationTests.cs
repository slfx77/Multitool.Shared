// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks matrix component packages against original source selectors and preserves affine basis declarations.</summary>
public sealed class BlendMatrixAnimationTests
{
    /// <summary>
    ///     Every matrix policy becomes bounded native numeric channels retaining all sixteen asymmetric affine
    ///     components.
    /// </summary>
    /// <param name="policy">The original source matrix selection and interpolation policy.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey)]
    [InlineData(SceneMatrixInterpolation.NextKey)]
    [InlineData(SceneMatrixInterpolation.LinearClamped)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd)]
    [InlineData(SceneMatrixInterpolation.QuadraticGranny2)]
    public async Task MatrixChannelsMatchOriginalSamplingWithinPlaybackWindow(SceneMatrixInterpolation policy)
    {
        float[] times = policy switch
        {
            SceneMatrixInterpolation.NextKey => [-.5f, .5f, .5f, 3],
            SceneMatrixInterpolation.LinearExtrapolatedEnd => [-1, .5f, 1.25f],
            SceneMatrixInterpolation.QuadraticGranny2 => [-.25f, .5f, 1.25f, 3],
            _ => [0, .75f, 2]
        };
        var matrices = times.Select((_, index) => Asymmetric(index - 1)).ToArray();
        var track = new SceneMatrixTrack(0, times, matrices, policy,
            policy == SceneMatrixInterpolation.QuadraticGranny2 ? 2 : 0,
            sourcePolicy: new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored,
                "original matrix knots"));
        var source = Document([new SceneAnimation("matrix", [], matrixTracks: [track], durationSeconds: 2)]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(2, clip.GetProperty("durationSeconds").GetSingle());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("LocalMatrix", channel.GetProperty("property").GetString());
        Assert.Equal("matrix-tracks", channel.GetProperty("sourceDomain").GetString());
        Assert.Equal(16, channel.GetProperty("width").GetInt32());
        var outputTimes = Read(package, channel, "times");
        var outputValues = Read(package, channel, "values");
        Assert.Equal(0, outputTimes[0]);
        Assert.InRange(outputTimes[^1], 0, 2);
        var sampler = new SceneMatrixCurve(track, TestContext.Current.CancellationToken);
        foreach (var time in Enumerable.Range(0, 129).Select(index => index / 64f)
                     .Concat([MathF.BitDecrement(.5f), .5f, MathF.BitIncrement(.5f), MathF.BitDecrement(1.25f), 1.25f]))
        {
            var expected = Components(sampler.Sample(time));
            var actual = Sample(channel, outputTimes, outputValues, time);
            for (var component = 0; component < 16; component++)
            {
                Assert.InRange(actual[component], expected[component] - .00005, expected[component] + .00005);
            }
        }

        var declaration = Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray());
        Assert.Equal(policy.ToString(), declaration.GetProperty("interpolation").GetString());
        Assert.Equal(times, declaration.GetProperty("sourceTimes").EnumerateArray().Select(value => value.GetSingle()));
        Assert.Equal("original matrix knots",
            declaration.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
        Assert.Equal(times, track.Times);
        Assert.Equal(matrices, track.Matrices);
    }

    /// <summary>A basis-only clip is an executable static post-transform while retaining the node's authored TRS.</summary>
    [Fact]
    public async Task BasisOnlyClipPreservesAffinePostTransform()
    {
        var basis = new SceneTransformBasis(0, Asymmetric(2));
        var source = Document([new SceneAnimation("basis only", [], transformBases: [basis], durationSeconds: 3)]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("PostTransform", channel.GetProperty("property").GetString());
        Assert.Equal("transform-bases", channel.GetProperty("sourceDomain").GetString());
        Assert.Equal(16, channel.GetProperty("width").GetInt32());
        Assert.Equal("Step", channel.GetProperty("interpolation").GetString());
        Assert.Equal(Components(basis.PostTransform), Read(package, channel, "values"));
        Assert.Equal(Components(basis.PostTransform), clip.GetProperty("metadata").GetProperty("channels")[0]
            .GetProperty("staticValue").EnumerateArray().Select(value => value.GetSingle()));
        Assert.Equal(3, clip.GetProperty("durationSeconds").GetSingle());
        Assert.Equal(new Vector3(1, 2, 3), source.Nodes[0].LocalTrs!.Value.Translation);
    }

    /// <summary>
    ///     A complete-matrix track on the descendant of camera-facing presentation is published: the child animates
    ///     under the parent's presentation child, and no residual sits on its parent inverse. Control: the same basis-changing
    ///     track moved onto the camera-facing parent itself refuses the whole export with the typed reason.
    /// </summary>
    [Fact]
    public async Task MatrixUnderCameraAncestorIsPublishedButNotOnTheCameraFacingNode()
    {
        // <summary>Builds a camera-plane billboard parent and triangle child with an asymmetric matrix animation on the selected node.</summary>
        // <param name="node">Node receiving the matrix track: parent zero or geometry child one.</param>
        ModelDocument Source(int node)
        {
            return new ModelDocument("fixture", "camera ancestor", [new SceneDefinition("scene", [0])],
                [
                    new SceneNode("parent", Matrix4x4.Identity, [1],
                        presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane)),
                    new SceneNode("child", Matrix4x4.Identity, meshIndex: 0)
                ],
                [new SceneMesh("mesh", [new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2])])],
                animations:
                [
                    new SceneAnimation("camera matrix", [], matrixTracks:
                        [
                            new SceneMatrixTrack(node, [0, 1], [Asymmetric(0), Asymmetric(1)],
                                SceneMatrixInterpolation.LinearClamped)
                        ],
                        durationSeconds: 1)
                ],
                units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
        }

        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Source(1));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves);
        using var package = await BlendTestPackage.WriteAsync(tree, Source(1));
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, Source(0)));
        Assert.EndsWith(BlendAnimationPresentationAdmission.MatrixBasisReason, error.Message, StringComparison.Ordinal);
    }

    /// <summary>Produces unequal off-diagonal and translation components that expose matrix transposition or partial indexing.</summary>
    internal static Matrix4x4 Asymmetric(float value)
    {
        return new Matrix4x4(
            1 + .125f * value, .25f * value, -.125f, 0,
            -.375f * value, 1.5f - .2f * value, .25f, 0,
            .0625f, .5f * value, .75f + .125f * value, 0,
            2 * value, -.5f + value, 1 - .25f * value, 1);
    }

    /// <summary>Creates one TRS-authored node with nonidentity rest values and a complete triangle.</summary>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        return BlendTestDocuments.Single(animations: clips,
            nodes:
            [
                new SceneNode("node",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .4f),
                        new Vector3(1, 2, .5f)),
                    meshIndex: 0)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Reads one owned scalar stream through the package's recorded entry path.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }

    /// <summary>
    ///     Samples serialized numeric interpolation, including cubic layouts with local linear jump bridges,
    ///     independently of source lowering.
    /// </summary>
    private static double[] Sample(JsonElement channel, float[] times, float[] values, float time)
    {
        var cubic = channel.GetProperty("interpolation").GetString() == "CubicSpline";
        var stride = cubic ? 48 : 16;
        var valueOffset = cubic ? 16 : 0;
        var left = 0;
        while (left + 1 < times.Length && times[left + 1] <= time)
        {
            left++;
        }

        var policy = channel.GetProperty("interpolation").GetString();
        if (left + 1 < times.Length && channel.TryGetProperty("segmentInterpolations", out var segments) &&
            segments.ValueKind == JsonValueKind.Array)
        {
            policy = segments[left].GetString();
        }

        var output = new double[16];
        for (var component = 0; component < 16; component++)
        {
            var a = values[left * stride + valueOffset + component];
            if (left + 1 == times.Length || time <= times[left] || policy == "Step")
            {
                output[component] = a;
                continue;
            }

            var b = values[(left + 1) * stride + valueOffset + component];
            var duration = (double)times[left + 1] - times[left];
            var u = (time - times[left]) / duration;
            output[component] = policy == "Linear"
                ? a * (1 - u) + b * u
                : (2 * u * u * u - 3 * u * u + 1) * a +
                  (u * u * u - 2 * u * u + u) * duration * values[left * stride + 32 + component] +
                  (-2 * u * u * u + 3 * u * u) * b +
                  (u * u * u - u * u) * duration * values[(left + 1) * stride + component];
        }

        return output;
    }

    /// <summary>Returns source row-major coefficients without matrix decomposition.</summary>
    internal static float[] Components(Matrix4x4 m)
    {
        return
        [
            m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43,
            m.M44
        ];
    }
}
