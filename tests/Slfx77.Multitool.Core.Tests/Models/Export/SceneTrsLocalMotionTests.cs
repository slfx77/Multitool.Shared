// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks written-local derivatives against analytical curves and independently executed destination matrices.</summary>
public sealed class SceneTrsLocalMotionTests
{
    /// <summary>Equal signed-unit vector keys remain exact through the admitted weighted, difference and fused schedules.</summary>
    /// <param name="unit">The positive or negative unit endpoint.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void SignedUnitKeysRetainExactScaleAndBoundaryExecution(float unit)
    {
        Assert.Equal(0, SceneTrsVectorBounds.DestinationError(unit, unit, 4 * SceneTrsBoundArithmetic.UnitRoundoff));
        ReadOnlySpan<float> amounts =
        [
            0, float.Epsilon, MathF.ScaleB(1, -126), MathF.ScaleB(1, -25), MathF.BitDecrement(MathF.ScaleB(1, -24)),
            MathF.ScaleB(1, -24), MathF.BitIncrement(MathF.ScaleB(1, -24)), MathF.BitDecrement(.5f), .5f,
            MathF.BitIncrement(.5f), MathF.BitDecrement(1), 1
        ];
        foreach (var amount in amounts)
        {
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
            var complement = 1 - amount;
            var first = complement * unit;
            var second = amount * unit;
            Assert.Equal(unit, first + second);
            Assert.Equal(unit, MathF.FusedMultiplyAdd(amount, unit, first));
            Assert.Equal(unit, MathF.FusedMultiplyAdd(complement, unit, second));
            Assert.Equal(unit, unit + (unit - unit) * amount);
            Assert.Equal(unit, MathF.FusedMultiplyAdd(unit - unit, amount, unit));
        }

        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneTransformTrack[] tracks =
            [new(0, SceneTransformProperty.Scale, [0, 2], [unit, unit, unit, unit, unit, unit])];
        var motion = RequireMotion(new SceneNode("signed unit scale", rest), tracks, .2f, 1.6f);
        for (var phase = 0; phase < 3; phase++)
        for (var axis = 0; axis < 3; axis++)
        {
            var diagonal = motion.Phase(phase)[axis * 5];
            Contains(diagonal.Value, unit);
            Assert.InRange(diagonal.Value.High - diagonal.Value.Low, 0, 1e-12);
            Assert.InRange(diagonal.First.Magnitude(), 0, 1e-12);
            Assert.InRange(diagonal.Second.Magnitude(), 0, 1e-12);
            Assert.Equal(0, diagonal.Error);
        }

        AssertSamples(motion, rest, tracks);
    }

    /// <summary>Equal nonunit keys retain an exact ideal constant without discarding possible weighted-interpolation rounding.</summary>
    [Fact]
    public void EqualNonunitVectorKeysKeepRuntimeLossAndFiniteAdmission()
    {
        const float value = .1f;
        Assert.True(SceneTrsVectorBounds.DestinationError(value, value, 0) > 0);
        Assert.True(SceneTrsVectorBounds.DestinationError(-1, 1, 0) > 0);
        Assert.Throws<NotSupportedException>(() =>
            SceneTrsVectorBounds.DestinationError(float.MaxValue, float.MaxValue, 0));
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneTransformTrack[] tracks = [new(0, SceneTransformProperty.Translation, [0, 2], [value, 0, 0, value, 0, 0])];
        var motion = RequireMotion(new SceneNode("constant reference", rest), tracks, .2f, 1.6f);
        for (var phase = 0; phase < 3; phase++)
        {
            var translation = motion.Phase(phase)[12];
            Assert.Equal(value, translation.Value.Low);
            Assert.Equal(value, translation.Value.High);
            Assert.Equal(0, translation.First.Magnitude());
            Assert.Equal(0, translation.Second.Magnitude());
            Assert.True(translation.Error > 0);
        }

        AssertSamples(motion, rest, tracks);
    }

    /// <summary>
    ///     Animated identity rotations preserve idle matrix diagonals instead of adding an unrelated quaternion-radius
    ///     loss.
    /// </summary>
    /// <param name="negate">Whether the equivalent stored quaternion uses negative W.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedCardinalRotationKeepsIdleDiagonalsTight(bool negate)
    {
        var rotation = negate ? -Quaternion.Identity : Quaternion.Identity;
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneTransformTrack[] tracks =
            [RotationTrack(rotation, rotation), new(0, SceneTransformProperty.Scale, [0, 2], [1, 1, 1, 1, 1, 1])];
        var motion = RequireMotion(new SceneNode("idle identity", rest), tracks, .2f, 1.6f);
        for (var phase = 0; phase < 3; phase++)
        for (var axis = 0; axis < 3; axis++)
        {
            var diagonal = motion.Phase(phase)[axis * 5];
            Contains(diagonal.Value, 1);
            Assert.InRange(diagonal.Error, 0, 1e-10);
            Assert.InRange(diagonal.First.Magnitude(), 0, 1e-10);
            Assert.InRange(diagonal.Second.Magnitude(), 0, 1e-10);
        }

        AssertSamples(motion, rest, tracks);
    }

    /// <summary>Written vector motion uses output seconds and retains reflected scales without decomposition.</summary>
    [Fact]
    public void TranslationAndScaleDerivativesUseOutputSeconds()
    {
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneTransformTrack[] tracks =
        [
            new(0, SceneTransformProperty.Translation, [1, 5], [1, -2, 3, 9, 2, -1]),
            new(0, SceneTransformProperty.Scale, [1, 5], [-1, 2, 1, -3, 6, 1])
        ];
        var motion = RequireMotion(new SceneNode("written", rest), tracks, 2, 3);
        Assert.Equal(2, motion.StartSeconds);
        Assert.Equal(3, motion.StopSeconds);
        var full = motion.Phase(0);
        Contains(full[12].First, 2);
        Contains(full[13].First, 1);
        Contains(full[14].First, -1);
        Contains(full[0].First, -.5);
        Contains(full[5].First, 1);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(full[lane].Second.Magnitude(), 0, 1e-10);
        }

        Contains(motion.Phase(1)[12].Value, 3);
        Contains(motion.Phase(2)[12].Value, 5);
        AssertSamples(motion, rest, tracks);
    }

    /// <summary>Normalized stored-constant sine weights retain the actual angular speed and curvature.</summary>
    [Fact]
    public void SineReferenceDerivativesMatchAnalyticalNormalizedCurve()
    {
        var last = new Quaternion(0, 0, MathF.Sqrt(.5f), MathF.Sqrt(.5f));
        SceneTransformTrack[] tracks = [RotationTrack(Quaternion.Identity, last)];
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var motion = RequireMotion(new SceneNode("written", rest), tracks, .3f, .7f);
        var full = motion.Phase(0);
        var omega = MathF.Acos(Quaternion.Dot(Quaternion.Identity, last));
        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds = .3 + .4 * sample / 16;
            var amount = seconds / 2;
            var left = (1 - amount) * omega;
            var right = amount * omega;
            var rate = (double)omega / 2;
            // The common reciprocal-sine factor cancels exactly in this independently normalized 2D curve.
            var z = last.Z * Math.Sin(right);
            var w = Math.Sin(left) + last.W * Math.Sin(right);
            var dz = last.Z * Math.Cos(right) * rate;
            var dw = (-Math.Cos(left) + last.W * Math.Cos(right)) * rate;
            var ddz = -z * rate * rate;
            var ddw = -w * rate * rate;
            var norm = z * z + w * w;
            var numerator = w * dz - z * dw;
            var angle = 2 * Math.Atan2(z, w);
            var speed = 2 * numerator / norm;
            var acceleration = 2 * ((w * ddz - z * ddw) * norm -
                                    numerator * 2 * (z * dz + w * dw)) / (norm * norm);
            Contains(full[0].First, -Math.Sin(angle) * speed);
            Contains(full[1].First, Math.Cos(angle) * speed);
            Contains(full[0].Second, -Math.Cos(angle) * speed * speed - Math.Sin(angle) * acceleration);
            Contains(full[1].Second, -Math.Sin(angle) * speed * speed + Math.Cos(angle) * acceleration);
        }

        Assert.True(full[0].Second.High < 0);
        AssertSamples(motion, rest, tracks);
    }

    /// <summary>
    ///     Actual binary32 weighted/sine samplers and shortest-arc sign alignment remain inside the complete local
    ///     losses.
    /// </summary>
    /// <param name="z">The retained second quaternion's Z component.</param>
    /// <param name="negate">Whether its authored sign is negative.</param>
    [Theory]
    [InlineData(.0002f, false)]
    [InlineData(.5f, false)]
    [InlineData(.5f, true)]
    public void StoredSamplerAndSanitationAreEnclosed(float z, bool negate)
    {
        var last = new Quaternion(0, 0, z, MathF.Sqrt(1 - z * z));
        if (negate)
        {
            last = -last;
        }

        var rest = new SceneTrs(new Vector3(1, -2, 4), Quaternion.Identity, new Vector3(-2, 3, .5f));
        SceneTransformTrack[] tracks = [RotationTrack(Quaternion.Identity, last)];
        var motion = RequireMotion(new SceneNode("written", rest), tracks, .2f, 1.6f);
        AssertSamples(motion, rest, tracks);
        Assert.Contains(motion.Phase(0).ToArray(), static lane => lane.Error > 0);
    }

    /// <summary>Key ownership is fixed across all phases; STEP discontinuities and intermediate keys refuse optional evidence.</summary>
    [Fact]
    public void StableStepAndHoldsDoNotCrossKeyOwnership()
    {
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var node = new SceneNode("written", rest);
        SceneTransformTrack[] step =
        [
            new(0, SceneTransformProperty.Translation, [1, 2, 3], [1, 0, 0, 7, 0, 0, -2, 0, 0], SceneInterpolation.Step)
        ];
        var motion = RequireMotion(node, step, 1, 1.9f);
        for (var phase = 0; phase < 3; phase++)
        {
            Contains(motion.Phase(phase)[12].Value, 1);
            Assert.Equal(0, motion.Phase(phase)[12].First.Magnitude());
            Assert.Equal(0, motion.Phase(phase)[12].Second.Magnitude());
        }

        Assert.Null(SceneTrsLocalMotion.TryCreate(node, step, 1, 2, TestContext.Current.CancellationToken));
        Assert.Null(SceneTrsLocalMotion.TryCreate(node, step, 1.1f, 2.1f, TestContext.Current.CancellationToken));
        Contains(RequireMotion(node, step, 0, .9f).Phase(0)[12].Value, 1);
        Contains(RequireMotion(node, step, 3, 4).Phase(0)[12].Value, -2);
    }

    /// <summary>An actual static image stays time-independent even when earlier runtime arithmetic gives uncertain lanes.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S4143", Justification =
        "Intentionally mutates the caller array after publication to verify that the retained motion owns its values.")]
    public void StaticEnvelopeRetainsUncertaintyWithoutInventingMotion()
    {
        var values = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        values[12] = B.FromBounds(2, 3);
        var envelope = new SceneAffineMatrixEnvelope(values);
        var motion = SceneTrsLocalMotion.CreateConstant(envelope, 1, 9, TestContext.Current.CancellationToken);
        values[12] = B.Exact(100);
        for (var phase = 0; phase < 3; phase++)
        {
            Assert.Equal(2, motion.Phase(phase)[12].Value.Low);
            Assert.Equal(3, motion.Phase(phase)[12].Value.High);
            foreach (var lane in motion.Phase(phase))
            {
                Assert.Equal(0, lane.First.Magnitude());
                Assert.Equal(0, lane.Second.Magnitude());
                Assert.Equal(0, lane.Error);
            }
        }
    }

    /// <summary>Optional unsupported profiles cannot substitute a proof or swallow cancellation and argument errors.</summary>
    [Fact]
    public void UnsupportedAndInvalidInputsDoNotPublishEvidence()
    {
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var node = new SceneNode("written", rest);
        var special = new SceneNode("native", rest) { WorldComposition = SceneWorldComposition.Granny1Pc53 };
        Assert.Null(SceneTrsLocalMotion.TryCreate(special, [], 0, 1, TestContext.Current.CancellationToken));
        Assert.Null(SceneTrsLocalMotion.TryCreate(new SceneNode("matrix", Matrix4x4.Identity), [], 0, 1,
            TestContext.Current.CancellationToken));
        var overflow = new SceneNode("overflow",
            new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(float.PositiveInfinity)));
        Assert.Null(SceneTrsLocalMotion.TryCreate(overflow, [], 0, 1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneTrsLocalMotion.TryCreate(node, [], 2, 1,
            TestContext.Current.CancellationToken));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneTrsLocalMotion.TryCreate(node, [], 0, 1, canceled)).CancellationToken);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneTrsLocalMotion.CreateConstant(SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), 0, 1,
                canceled)).CancellationToken);
    }

    /// <summary>Creates the original two-second stored quaternion channel without normalization or rewritten signs.</summary>
    private static SceneTransformTrack RotationTrack(Quaternion first, Quaternion last)
    {
        return new SceneTransformTrack(0,
            SceneTransformProperty.Rotation, [0, 2],
            [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W]);
    }

    /// <summary>Asserts the optional proof is available for a deliberately supported immutable profile.</summary>
    private static SceneTrsLocalMotion RequireMotion(SceneNode node, SceneTransformTrack[] tracks, float first,
        float last)
    {
        var result = SceneTrsLocalMotion.TryCreate(node, tracks, first, last, TestContext.Current.CancellationToken);
        Assert.NotNull(result);
        return result;
    }

    /// <summary>Executes the pinned Float32 sampler and sanitation rules without using the certificate's reference evaluator.</summary>
    private static void AssertSamples(SceneTrsLocalMotion motion, SceneTrs rest, SceneTransformTrack[] tracks)
    {
        for (var sample = 0; sample <= 64; sample++)
        {
            var seconds = motion.StartSeconds + (motion.StopSeconds - motion.StartSeconds) * sample / 64;
            var translation = rest.Translation;
            var rotation = rest.Rotation;
            var scale = rest.Scale;
            foreach (var track in tracks)
            {
                var amount = (seconds - track.Times[0]) / (track.Times[1] - track.Times[0]);
                var a = track.Values;
                if (track.Property == SceneTransformProperty.Rotation)
                {
                    rotation = Quaternion.Slerp(new Quaternion(a[0], a[1], a[2], a[3]),
                        new Quaternion(a[4], a[5], a[6], a[7]), amount);
                }
                else
                {
                    var value = Vector3.Lerp(new Vector3(a[0], a[1], a[2]), new Vector3(a[3], a[4], a[5]), amount);
                    if (track.Property == SceneTransformProperty.Translation)
                    {
                        translation = value;
                    }
                    else
                    {
                        scale = value;
                    }
                }
            }

            if (MathF.Abs(rotation.Length() - 1) > .00769f)
            {
                rotation = Quaternion.Normalize(rotation);
            }

            var matrix = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation);
            matrix.Translation = translation;
            AssertMatrix(motion.Phase(0), matrix);
            if (sample == 0)
            {
                AssertMatrix(motion.Phase(1), matrix);
            }

            if (sample == 64)
            {
                AssertMatrix(motion.Phase(2), matrix);
            }
        }
    }

    /// <summary>Checks all actual matrix lanes against reference plus independently charged runtime error.</summary>
    private static void AssertMatrix(ReadOnlySpan<Node> expected, Matrix4x4 actual)
    {
        Span<float> lanes =
        [
            actual.M11, actual.M12, actual.M13, actual.M14, actual.M21, actual.M22, actual.M23, actual.M24,
            actual.M31, actual.M32, actual.M33, actual.M34, actual.M41, actual.M42, actual.M43, actual.M44
        ];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            Assert.InRange(lanes[lane], expected[lane].LowInclusive, expected[lane].HighInclusive);
        }
    }

    /// <summary>Checks an independently derived scalar inside an outward mathematical interval.</summary>
    private static void Contains(B interval, double value)
    {
        Assert.InRange(value, interval.Low, interval.High);
    }
}
