// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks native byte arithmetic against the unchanged reference built from actual written weights.</summary>
public sealed class SceneGranny2ReferenceWeightTests
{
    private static readonly int[] Slots = [0, 1, 2, 3];
    private static readonly int[] RootChildren = [1, 2, 3];
    private static readonly Vector3 Point = new(.75f, -.5f, .25f);

    private static readonly Matrix4x4[] Binds =
    [
        Matrix4x4.CreateTranslation(-.5f, 0, 0), Matrix4x4.CreateTranslation(0, .5f, 0),
        Matrix4x4.CreateTranslation(0, 0, -.25f), Matrix4x4.CreateTranslation(.25f, -.25f, .5f)
    ];

    private static readonly double[] OutputScales = [.5, -2, 1.5];

    /// <summary>Real byte sets admit normalized weights one stored step below native values without erasing source rounding.</summary>
    /// <param name="precision">The unchanged native sampling arithmetic.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NormalizedWrittenWeightsEncloseMovingNativeSamples(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var (range, source, destination) = Create(precision, token);
        byte[][] cases = [[235, 9, 9, 2], [128, 127, 0, 0]];
        foreach (var bytes in cases)
        {
            var native = NativeWeights(bytes);
            var sum = native.Sum(static weight => (double)weight);
            var written = native.Select(weight => (float)(weight / sum)).ToArray();
            for (var slot = 0; slot < 4; slot++)
            {
                Assert.Equal(bytes[slot] == 0 ? 0 : MathF.BitDecrement(native[slot]), written[slot]);
            }

            var matched = new double[3];
            var adjusted = new double[3];
            Assert.True(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(source, destination,
                Slots, Slots, bytes, native, Point, matched, token));
            Assert.True(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(source, destination,
                Slots, Slots, bytes, written, Point, adjusted, token));
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(adjusted[axis], matched[axis], .0001);
            }

            AssertSamples(range, bytes, native, matched, token);
            AssertSamples(range, bytes, written, adjusted, token);
        }
    }

    /// <summary>Large signed weight differences and native-zero slots retain their complete written reference contribution.</summary>
    /// <param name="precision">The original source arithmetic.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void LargeAndZeroSlotDifferencesCannotDisappear(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var (range, source, destination) = Create(precision, token);
        (byte[] Bytes, float[] Written)[] cases =
        [
            ([255, 0, 0, 0], [.5f, 0, 0, 0]),
            ([255, 0, 0, 0], [1, .25f, 0, 0]),
            ([0, 0, 0, 0], [0, 0, .25f, 0])
        ];
        foreach (var (bytes, written) in cases)
        {
            var errors = new double[3];
            Assert.True(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(source, destination,
                Slots, Slots, bytes, written, Point, errors, token));
            Assert.True(AssertSamples(range, bytes, written, errors, token) > .09);
        }
    }

    /// <summary>Matched queries keep the original work cost; every changed slot pattern pays the fixed extra reference pass.</summary>
    [Fact]
    public void WorkEstimateDistinguishesWeightsAndValidatesAllSlots()
    {
        byte[] bytes = [128, 127, 0, 0];
        var weights = NativeWeights(bytes);
        Assert.Equal(9, SceneSkinPositionCertificate.Granny2ReferenceComparisonWork(bytes, weights));
        weights[1] = MathF.BitDecrement(weights[1]);
        Assert.Equal(14, SceneSkinPositionCertificate.Granny2ReferenceComparisonWork(bytes, weights));
        Assert.Equal(14,
            SceneSkinPositionCertificate.Granny2ReferenceComparisonWork([0, 0, 0, 0], [0, 0, 0, float.Epsilon]));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.Granny2ReferenceComparisonWork([255], [1]));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Granny2ReferenceComparisonWork(bytes, [1, 0, 0]));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Granny2ReferenceComparisonWork(bytes, [1, 0, 0, float.NaN]));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Granny2ReferenceComparisonWork(bytes, [1, 0, float.PositiveInfinity, 0]));
    }

    /// <summary>Evaluates the original native kernel against an independently computed real weighted translation reference.</summary>
    /// <param name="range">The exact original source owner.</param>
    /// <param name="bytes">Original native weights.</param>
    /// <param name="written">Actual written reference weights, without renormalization here.</param>
    /// <param name="errors">Completed comparison-space error bounds.</param>
    /// <param name="token">Cancels native samples.</param>
    /// <returns>The largest actual coordinate difference across the samples.</returns>
    private static double AssertSamples(SceneSourcePoseEnclosure range, byte[] bytes, float[] written,
        double[] errors, CancellationToken token)
    {
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(range.Document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var maximum = 0d;
        foreach (var time in new[] { 0f, .5f, 1f })
        {
            evaluator.EvaluateClip(pose, 0, time, token);
            var actual =
                SceneGranny2SkinMath.TransformPosition(Point, Slots, bytes, pose.GetSkinMatrices(0).ToArray(), token);
            var reference = new double[3];
            for (var slot = 0; slot < 4; slot++)
            {
                var world = pose.WorldMatrices.Span[slot];
                // These authored worlds and binds contain only translations; the double operations
                // exactly retain each Float32 coefficient, weighted sum and ideal output scale.
                reference[0] += ((double)Point.X + Binds[slot].M41 + world.M41) * written[slot];
                reference[1] += ((double)Point.Y + Binds[slot].M42 + world.M42) * written[slot];
                reference[2] += ((double)Point.Z + Binds[slot].M43 + world.M43) * written[slot];
            }

            for (var axis = 0; axis < 3; axis++)
            {
                var difference = Math.Abs((actual[axis] - reference[axis]) * OutputScales[axis]);
                Assert.InRange(difference, 0, errors[axis]);
                maximum = Math.Max(maximum, difference);
            }
        }

        return maximum;
    }

    /// <summary>Retains the original reciprocal multiplication and Float32 weight store.</summary>
    /// <param name="bytes">Four original bytes.</param>
    /// <returns>The four stored native weights.</returns>
    private static float[] NativeWeights(byte[] bytes)
    {
        return bytes.Select(static value =>
            (float)(value * (double)BitConverter.Int32BitsToSingle(0x3b808081))).ToArray();
    }

    /// <summary>
    ///     Builds four distinct native translation joints under one moving source root and a matching destination
    ///     witness.
    /// </summary>
    /// <param name="precision">Original native arithmetic.</param>
    /// <param name="token">Cancels complete preparation.</param>
    /// <returns>The original source owner and both qualified palettes.</returns>
    private static (SceneSourcePoseEnclosure Range, SceneSkinPositionPalette Source, SceneSkinPositionPalette
        Destination)
        Create(SceneGranny2Precision precision, CancellationToken token)
    {
        Vector3[] offsets = [Vector3.Zero, new(.25f, 0, 0), new(0, .5f, 0), new(0, 0, -.25f)];
        var nodes = offsets.Select((offset, index) => new SceneNode("native translation",
            new SceneGranny2Frame(new SceneGrannySrt(offset, Quaternion.Identity, Matrix4x4.Identity),
                SceneGranny2TransformComponents.Translation, precision), index == 0 ? RootChildren : [])).ToArray();
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, .125f, -.25f, .5f]), null, null, precision, precision, token);
        var document = new ModelDocument("granny2", "different written weights", [new SceneDefinition("scene", [0])],
            nodes, [],
            animations:
            [
                new SceneAnimation("translation", [], matrixTracks: [new SceneMatrixTrack(0, curve)],
                    durationSeconds: 1)
            ],
            skins: [new SceneSkin("skin", Slots, Binds, 0)]);
        var range = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(document, token), 0, 0, 1,
            cancellationToken: token);
        var transform = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f, -2, 1.5f));
        var output = new SceneHierarchyOutputTransform(transform, transform, new double[16]);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices,
            offsets.Select(offset => new SceneHierarchyDestinationNode(null,
                [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(offset))])).ToArray(), output, token);
        return (range, SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, Binds, range, 0, output, token),
            SceneSkinPositionCertificate.Prepare(hierarchy, Binds, output, token));
    }
}
