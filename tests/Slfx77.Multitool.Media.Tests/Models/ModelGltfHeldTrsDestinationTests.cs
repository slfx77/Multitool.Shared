// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks the complete held-factor domain against encoded playback and independent normalized matrices.</summary>
public sealed class ModelGltfHeldTrsDestinationTests
{
    /// <summary>Direct held images enclose pinned destination matrices with reflection, nonunit amplitude and tiny products.</summary>
    [Fact]
    public void ActualImagesRetainTheRawQuaternionAndSignedScaleProducts()
    {
        Quaternion[] rotations =
        [
            Quaternion.Identity, new(-3e-14f, 2e-14f, -4e-14f, 1),
            new(.3f, -.4f, .2f, MathF.Sqrt(.71f)),
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, .3f) * 1.003f,
            new(MathF.ScaleB(1, -75), MathF.ScaleB(1, -75), 0, 1)
        ];
        Vector3[] scales = [Vector3.One, new(-1, 0, float.Epsilon), new(-2.25f, .99999994f, 1.5f)];
        foreach (var rotation in rotations)
        foreach (var scale in scales)
        {
            var factor = new SceneTrs(new Vector3(1.25f, -4, float.Epsilon), rotation, scale);
            Assert.True(ModelGltfHeldTrsDestinationArithmetic.TryImages(factor, out var images));
            var actual = new AffineTransform(scale, rotation, factor.Translation);
            Assert.Equal(rotation, actual.Rotation);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(actual.Matrix[lane / 4, lane % 4], images[lane].Low, images[lane].High);
            }

            for (var column = 0; column < 3; column++)
            {
                Assert.Equal(factor.Translation[column], images[12 + column].Low);
                Assert.Equal(images[12 + column].Low, images[12 + column].High);
                Assert.Equal(0d, images[4 * column + 3].Low);
                Assert.Equal(0d, images[4 * column + 3].High);
            }

            Assert.Equal(1d, images[15].Low);
            Assert.Equal(1d, images[15].High);
        }
    }

    /// <summary>Stored images preserve a singleton scale on diagonals whose tiny rotations round to one.</summary>
    [Fact]
    public void NearIdentityImagesPreserveExactStoredDiagonalValues()
    {
        var factor = new SceneTrs(Vector3.Zero, new Quaternion(-3e-14f, 2e-14f, -4e-14f, 1),
            new Vector3(-1, .99999994f, 0));
        Assert.True(ModelGltfHeldTrsDestinationArithmetic.TryImages(factor, out var images));
        for (var row = 0; row < 3; row++)
        {
            Assert.Equal(factor.Scale[row], images[5 * row].Low);
            Assert.Equal(factor.Scale[row], images[5 * row].High);
        }

        for (var column = 0; column < 3; column++)
        {
            Assert.Equal(0d, images[8 + column].Low);
            Assert.Equal(0d, images[8 + column].High);
        }
    }

    /// <summary>Nonfinite and overflowing optional factors never supply a partial image.</summary>
    [Fact]
    public void InvalidHeldImagesKeepTheExistingFallbackAvailable()
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneTrs[] invalid =
        [
            identity with { Translation = new Vector3(float.NaN, 0, 0) },
            identity with { Scale = new Vector3(float.PositiveInfinity, 1, 1) },
            identity with { Rotation = new Quaternion(float.NaN, 0, 0, 1) },
            identity with { Rotation = new Quaternion(0, 0, 1.003f, 0), Scale = new Vector3(float.MaxValue, 1, 1) }
        ];
        foreach (var factor in invalid)
        {
            Assert.False(ModelGltfHeldTrsDestinationArithmetic.TryImages(factor, out var images));
            Assert.Empty(images);
        }
    }

    /// <summary>A held near-unit quaternion avoids an unexecuted normalization allowance without changing its amplitude.</summary>
    /// <param name="amplitude">Stored multiplier, either ordinary factor rounding or accepted raw nonunit amplitude.</param>
    /// <param name="nominalUnit">Selects the independently specified unit-amplitude expectation.</param>
    [Theory]
    [InlineData(1f, true)]
    [InlineData(1.003f, false)]
    public void HeldFactorsRetainRawAmplitudeWithSmallerCompleteBounds(float amplitude, bool nominalUnit)
    {
        var rotation = new Quaternion(.3f, 0, 0, MathF.Sqrt(1 - .3f * .3f)) * amplitude;
        var factor = new SceneTrs(new Vector3(2, -3, 4), rotation, new Vector3(2, -1, 3));
        Assert.True(ModelGltfHeldTrsDestinationArithmetic.TryErrors(factor, factor, out var errors));
        Assert.Equal(errors, ModelGltfTrsDestinationArithmetic.FactorErrors(factor, factor, false, 0));
        var actual = new AffineTransform(factor.Scale, factor.Rotation, factor.Translation);
        Assert.Equal(rotation, actual.Rotation);
        CheckMatrix(actual.Matrix, Ideal(factor), errors);
        if (nominalUnit)
        {
            Assert.InRange(errors.Take(12).Max(), double.Epsilon, .00001);
        }
        else
        {
            Assert.True(errors.Take(12).Max() > .001);
        }

        Assert.All(errors.Skip(12), static error => Assert.Equal(0d, error));
    }

    /// <summary>STEP playback retains both exact endpoint factors, including reflected and subnormal scales.</summary>
    [Fact]
    public void EncodedStepEndpointsUseTheCompleteHeldProof()
    {
        var token = TestContext.Current.CancellationToken;
        var first = new SceneTrs(new Vector3(2, -3, 4),
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, .3f), new Vector3(2, -1, 3));
        var last = new SceneTrs(new Vector3(-7, 8, 9),
            -Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -.6f), new Vector3(-2, float.Epsilon, 0));
        Assert.True(ModelGltfHeldTrsDestinationArithmetic.TryErrors(first, last, out var errors));
        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
        [
            first.Rotation.X, first.Rotation.Y, first.Rotation.Z, first.Rotation.W,
            last.Rotation.X, last.Rotation.Y, last.Rotation.Z, last.Rotation.W
        ], SceneInterpolation.Step);
        var scale = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1],
            [first.Scale.X, first.Scale.Y, first.Scale.Z, last.Scale.X, last.Scale.Y, last.Scale.Z],
            SceneInterpolation.Step);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1],
        [
            first.Translation.X, first.Translation.Y, first.Translation.Z,
            last.Translation.X, last.Translation.Y, last.Translation.Z
        ], SceneInterpolation.Step);
        var document = new ModelDocument("fixture", "held factors", [new SceneDefinition("scene", [0])],
            [new SceneNode("factor", first)], [],
            animations: [new SceneAnimation("step", [], transformTracks: [rotation, scale, translation])]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var node = Assert.Single(graph.LogicalNodes);
        var clip = Assert.Single(graph.LogicalAnimations);
        foreach (var seconds in new[] { -.5f, 0, .5f, MathF.BitDecrement(1), 1, 2 })
        {
            var selected = seconds < 1 ? first : last;
            var actual = node.GetLocalTransform(clip, seconds);
            Assert.Equal(selected.Rotation, actual.Rotation);
            Assert.Equal(selected.Scale, actual.Scale);
            Assert.Equal(selected.Translation, actual.Translation);
            CheckMatrix(actual.Matrix, Ideal(selected), errors);
        }

        Assert.InRange(errors.Take(12).Max(), double.Epsilon, .00001);
        Assert.Equal(first.Rotation.X, rotation.Values[0]);
        Assert.Equal(last.Rotation.W, rotation.Values[7]);
    }

    /// <summary>Threshold uncertainty or definite normalization retains the original two-branch fallback.</summary>
    /// <param name="length">The stored length at or outside the sanitation threshold.</param>
    [Theory]
    [InlineData(1.00769f)]
    [InlineData(1.02f)]
    public void UnprovedSanitationKeepsTheGeneralBound(float length)
    {
        var first = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var last = first with { Rotation = new Quaternion(0, 0, 0, length) };
        Assert.False(ModelGltfHeldTrsDestinationArithmetic.TryErrors(first, last, out var refused));
        Assert.Empty(refused);
        Assert.False(ModelGltfHeldTrsDestinationArithmetic.TryImages(last, out var images));
        Assert.Empty(images);
        var errors = ModelGltfTrsDestinationArithmetic.FactorErrors(first, last, false, 0);
        CheckMatrix(new AffineTransform(last.Scale, last.Rotation, last.Translation).Matrix, Ideal(last), errors);
        Assert.True(errors[0] > .00001);
    }

    /// <summary>Static admission does not substitute held arithmetic for a LINEAR sampler, even with equal keys.</summary>
    [Fact]
    public void LinearInterpolationRetainsItsIndependentRuntimeProof()
    {
        var factor = new SceneTrs(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitY, .3f), Vector3.One);
        var held = ModelGltfTrsDestinationArithmetic.FactorErrors(factor, factor, false, 0);
        var interpolated = ModelGltfTrsDestinationArithmetic.FactorErrors(factor, factor, true,
            ModelGltfTrsDestinationArithmetic.FractionError(0, 1));
        Assert.True(interpolated.Take(12).Max() > held.Take(12).Max());
    }

    /// <summary>Constructs an independent normalized real-polynomial matrix without System.Numerics quaternion conversion.</summary>
    /// <param name="factor">The exact stored components; raw quaternion amplitude is used only to find its unit direction.</param>
    /// <returns>Sixteen binary64 reference components for the normalized ideal.</returns>
    private static double[] Ideal(SceneTrs factor)
    {
        var q = factor.Rotation;
        var norm = Math.Sqrt((double)q.X * q.X + (double)q.Y * q.Y + (double)q.Z * q.Z + (double)q.W * q.W);
        var x = q.X / norm;
        var y = q.Y / norm;
        var z = q.Z / norm;
        var w = q.W / norm;
        double[] result =
        [
            1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0,
            2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
            2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0,
            factor.Translation.X, factor.Translation.Y, factor.Translation.Z, 1
        ];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                result[row * 4 + column] *= factor.Scale[row];
            }
        }

        return result;
    }

    /// <summary>Checks observed playback against precomputed analytic errors; observations never choose or enlarge a bound.</summary>
    /// <param name="actual">Actual pinned-library Float32 matrix.</param>
    /// <param name="ideal">Independent ideal components.</param>
    /// <param name="errors">Previously returned complete lane bounds.</param>
    private static void CheckMatrix(Matrix4x4 actual, double[] ideal, double[] errors)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(Math.Abs(actual[lane / 4, lane % 4] - ideal[lane]), 0, errors[lane]);
        }
    }
}
