// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks retained local matrix images against independently executed source and destination transforms.</summary>
public sealed class ModelGltfHierarchyTrsImageTests
{
    /// <summary>Raw quaternion images do not silently inherit the destination's conditional normalization policy.</summary>
    /// <param name="amplitude">A nonunit amplitude below, inside, or above the destination's sanitation tolerance.</param>
    [Theory]
    [InlineData(.5f)]
    [InlineData(1.005f)]
    [InlineData(1.2f)]
    public void HeldImagesEncloseEachRuntimeAfterItsOwnNormalization(float amplitude)
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, -2, 3)), 1.1f) * amplitude;
        var translation = new Vector3(4096.125f, -8192.5f, float.Epsilon);
        var scale = new Vector3(-1.25f, .75f, 1.5f);
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(Values(rotation), Values(translation), Values(scale),
            out var sourceImages));
        Check(new SceneTrs(translation, rotation, scale).ToMatrix(), sourceImages);

        var destination = new AffineTransform(scale, rotation, translation);
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(Values(destination.Rotation), Values(translation),
            Values(scale),
            out var destinationImages));
        Check(destination.Matrix, destinationImages);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(translation[axis], sourceImages[12 + axis].Low);
            Assert.Equal(translation[axis], sourceImages[12 + axis].High);
            Assert.Equal(sourceImages[12 + axis], destinationImages[12 + axis]);
        }
    }

    /// <summary>Moving operand boxes contain runtime matrices at every quaternion and scale corner, including signed scale.</summary>
    [Fact]
    public void AdjacentStoredOperandBoxesEncloseSourceAndDestinationMatrices()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(-2, 1, 3)), 1.13f) * 1.003f;
        var scale = new Vector3(-1.25f, .75f, 1.5f);
        var translation = new Vector3(8192, -float.Epsilon, 3);
        var rotations = Adjacent(Values(rotation));
        var scales = Adjacent(Values(scale));
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(rotations, Values(translation), scales, out var images));
        for (var quaternionCorner = 0; quaternionCorner < 16; quaternionCorner++)
        {
            var q = new Quaternion(Corner(rotations, 0, quaternionCorner), Corner(rotations, 1, quaternionCorner),
                Corner(rotations, 2, quaternionCorner), Corner(rotations, 3, quaternionCorner));
            for (var scaleCorner = 0; scaleCorner < 8; scaleCorner++)
            {
                var s = new Vector3(Corner(scales, 0, scaleCorner), Corner(scales, 1, scaleCorner),
                    Corner(scales, 2, scaleCorner));
                Check(new SceneTrs(translation, q, s).ToMatrix(), images);
                var destination = new AffineTransform(s, q, translation);
                Assert.Equal(q, destination.Rotation);
                Check(destination.Matrix, images);
            }
        }
    }

    /// <summary>A held animation keeps distinct normalized and unsanitized matrices without inflating their individual ranges.</summary>
    [Fact]
    public void HeldAnimationRetainsRealNormalizationDifferenceAndTightRuntimeImages()
    {
        var token = TestContext.Current.CancellationToken;
        // Keep the authored key inside Core's unit-quaternion validation tolerance while retaining
        // a real difference between source normalization and the destination's wider sanitation band.
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, -2, 3)), 1.1f) * 1.000025f;
        var translation = new Vector3(4096.125f, -8192.5f, 12.75f);
        var scale = new Vector3(-1.25f, .75f, 1.5f);
        var node = new SceneNode("held rotation", new SceneTrs(translation, Quaternion.Identity, scale));
        float[] times = [.125f, .875f];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, times,
            [rotation.X, rotation.Y, rotation.Z, rotation.W, rotation.X, rotation.Y, rotation.Z, rotation.W],
            SceneInterpolation.Step);
        var clip = new SceneAnimation("held rotation", [], transformTracks: [track], durationSeconds: 1);
        var document = new ModelDocument("fixture", "held local images", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        var source = pose.LocalMatrices.Span[0];
        var destination = new AffineTransform(scale, rotation, translation);
        Assert.Equal(rotation, destination.Rotation);
        var proof = ModelGltfHierarchyTrsLocals.Enclose(node, [track], [track], null, .5f, .5f, token);
        var destinationEnvelope = Assert.Single(proof.DestinationFactors);
        Check(source, proof.SourceLocal.Components);
        Check(destination.Matrix, destinationEnvelope.Components);
        var maximumDifference = 0d;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                var difference = Math.Abs((double)source[row, column] - destination.Matrix[row, column]);
                maximumDifference = Math.Max(maximumDifference, difference);
                Assert.InRange(difference, 0, proof.MaximumLocalComponentErrors[lane]);
                Assert.InRange(destinationEnvelope.Components[lane].High - destinationEnvelope.Components[lane].Low, 0,
                    .00002);
            }
        }

        Assert.True(maximumDifference > .00001,
            "The fixture must retain an actual source/destination normalization difference.");
        for (var lane = 12; lane < 16; lane++)
        {
            Assert.Equal(0d, proof.MaximumLocalComponentErrors[lane]);
        }

        Assert.Equal(rotation.W, track.Values[3]);
        Assert.Equal(times, track.Times);
    }

    /// <summary>Malformed, nonfinite, empty Float32 domains and overflowing construction leave the optional image unavailable.</summary>
    [Fact]
    public void UnqualifiedOperandsReturnNoPartialImage()
    {
        var rotation = Values(Quaternion.Identity);
        var translation = Values(Vector3.Zero);
        var scale = Values(Vector3.One);
        Assert.False(ModelGltfHierarchyTrsImages.TryEnclose(rotation[..3], translation, scale, out var images));
        Assert.Empty(images);
        Assert.False(ModelGltfHierarchyTrsImages.TryEnclose(rotation, translation[..2], scale, out images));
        Assert.Empty(images);
        Assert.False(ModelGltfHierarchyTrsImages.TryEnclose(rotation, translation, scale[..2], out images));
        Assert.Empty(images);

        rotation[0] = B.Exact(double.NaN);
        Assert.False(ModelGltfHierarchyTrsImages.TryEnclose(rotation, translation, scale, out images));
        Assert.Empty(images);
        rotation[0] = B.FromBounds(Math.BitIncrement(1d), Math.BitDecrement(MathF.BitIncrement(1f)));
        Assert.False(ModelGltfHierarchyTrsImages.TryEnclose(rotation, translation, scale, out images));
        Assert.Empty(images);
        rotation = Values(new Quaternion(0, 0, 1, 1));
        scale[0] = B.Exact(float.MaxValue);
        Assert.False(ModelGltfHierarchyTrsImages.TryEnclose(rotation, translation, scale, out images));
        Assert.Empty(images);

        var token = TestContext.Current.CancellationToken;
        var node = new SceneNode("overflow", new SceneTrs(Vector3.Zero, new Quaternion(0, 0, 1, 1),
            new Vector3(float.MaxValue, 1, 1)));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfHierarchyTrsLocals.Enclose(node, [], [], null, 0, 0, token));
    }

    /// <summary>Copies actual stored quaternion components without normalizing or recentering them.</summary>
    /// <param name="value">The exact runtime quaternion.</param>
    /// <returns>Four singleton XYZW component intervals.</returns>
    private static B[] Values(Quaternion value)
    {
        return [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];
    }

    /// <summary>Copies actual stored vector components without adding arithmetic error.</summary>
    /// <param name="value">The exact runtime vector.</param>
    /// <returns>Three singleton XYZ component intervals.</returns>
    private static B[] Values(Vector3 value)
    {
        return [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z)];
    }

    /// <summary>Builds a nondegenerate box containing each stored input and its neighboring Float32 values.</summary>
    /// <param name="values">Singleton stored components.</param>
    /// <returns>Independent closed component ranges around the original operands.</returns>
    private static B[] Adjacent(IReadOnlyList<B> values)
    {
        return values.Select(static value =>
            B.FromBounds(MathF.BitDecrement((float)value.Low), MathF.BitIncrement((float)value.High))).ToArray();
    }

    /// <summary>Selects one endpoint of a component box for independently executed runtime samples.</summary>
    /// <param name="values">The component box.</param>
    /// <param name="lane">The selected component index.</param>
    /// <param name="corner">A bit mask choosing upper rather than lower endpoints.</param>
    /// <returns>The selected exact Float32 component.</returns>
    private static float Corner(B[] values, int lane, int corner)
    {
        return (float)((corner & (1 << lane)) == 0 ? values[lane].Low : values[lane].High);
    }

    /// <summary>Checks all affine components of an actual runtime matrix against the retained same-runtime image.</summary>
    /// <param name="actual">An independently executed source or destination transform.</param>
    /// <param name="images">The sixteen row-major component bounds.</param>
    private static void Check(Matrix4x4 actual, IReadOnlyList<B> images)
    {
        Assert.Equal(16, images.Count);
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var bound = images[row * 4 + column];
                Assert.InRange(actual[row, column], bound.Low, bound.High);
            }
        }
    }
}
