// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.CompilerServices;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the destination normal graph against an independent stored Float32 point kernel.</summary>
public sealed class BlendSkinNormalDestinationBoundsTests
{
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private static readonly int[] OriginalSlots = [1, 0, 1, 0];
    private static readonly float[] OriginalWeights = [.25f, .375f, .125f, .5f];

    /// <summary>Original duplicate slots and a nonunit weight sum survive before normalization, without translation.</summary>
    [Fact]
    public void OriginalOrderedSlotsRetainRawAmplitudeAndIgnoreModifierSpaceFactors()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] matrices =
        [
            new(2, .5f, -.25f, 0, -.5f, 1.5f, .25f, 0, .125f, -.25f, .75f, 0, 100, -200, 300, 1),
            Matrix4x4.CreateRotationZ(.7f) * Matrix4x4.CreateTranslation(-400, 500, 600)
        ];
        var irrelevant = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(7));
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices(
            [BlendMatrixEnvelope.FromMatrix(matrices[0]), BlendMatrixEnvelope.FromMatrix(matrices[1])],
            irrelevant, irrelevant, token);
        int[] joints = [1, 0, 1, 0];
        float[] weights = [.25f, .375f, .125f, .5f];
        var normal = new Vector3(.5f, -2, 3);
        B[] raw = [default, default, default, B.Exact(71)];
        B[] normalized = [default, default, default, B.Exact(73)];

        BlendSkinNormalDestinationBounds.Enclose(normal, joints, weights, palette, raw, normalized, token);

        CheckKernels(normal, joints, weights, matrices, raw, normalized);
        Assert.True(raw[1].High < -1);
        Assert.InRange(normalized[1].High - normalized[1].Low, 0, .0001);
        Assert.Equal(71, raw[3].Low);
        Assert.Equal(73, normalized[3].Low);
        Assert.Equal(OriginalSlots, joints);
        Assert.Equal(OriginalWeights, weights);
    }

    /// <summary>Actual varying matrix lanes are enclosed throughout their box, rather than only at a midpoint.</summary>
    [Fact]
    public void VaryingMatrixBoxesContainIndependentInteriorAndEndpointExecution()
    {
        var token = TestContext.Current.CancellationToken;
        var first = Matrix4x4.Identity;
        var second = Matrix4x4.CreateRotationY(.3f);
        var firstLanes = BlendMatrixEnvelope.FromMatrix(first).Components.ToArray();
        firstLanes[0] = B.FromBounds(.5, 1.5);
        firstLanes[1] = B.FromBounds(-.75, .25);
        var secondLanes = BlendMatrixEnvelope.FromMatrix(second).Components.ToArray();
        secondLanes[5] = B.FromBounds(.5, 1.75);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices(
            [new BlendMatrixEnvelope(firstLanes), new BlendMatrixEnvelope(secondLanes)], Identity, Identity, token);
        int[] joints = [0, 1];
        float[] weights = [.25f, .75f];
        var normal = new Vector3(2, -1, .5f);
        Span<B> raw = stackalloc B[3];
        Span<B> normalized = stackalloc B[3];

        BlendSkinNormalDestinationBounds.Enclose(normal, joints, weights, palette, raw, normalized, token);

        for (var sample = 0; sample <= 16; sample++)
        {
            first.M11 = .5f + sample / 16f;
            first.M12 = .25f - sample / 16f;
            second.M22 = .5f + sample * 1.25f / 16f;
            CheckKernels(normal, joints, weights, [first, second], raw, normalized);
        }

        Assert.True(raw[0].High - raw[0].Low > .4);
        Assert.True(normalized[0].Low > 0);
    }

    /// <summary>Ordered slot additions distinguish the native graph from a pairwise or rearranged reduction.</summary>
    [Fact]
    public void CancellationSensitiveSlotsKeepTheSavedLeftToRightReduction()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] matrices =
        [
            Matrix4x4.CreateScale(100_000_000, 1, 1), Matrix4x4.Identity,
            Matrix4x4.CreateScale(-100_000_000, 1, 1), Matrix4x4.Identity
        ];
        var palette = Runtime(matrices);
        int[] joints = [0, 1, 2, 3];
        float[] weights = [1, 1, 1, 1];
        Span<B> raw = stackalloc B[3];
        Span<B> normalized = stackalloc B[3];

        BlendSkinNormalDestinationBounds.Enclose(Vector3.UnitX, joints, weights, palette, raw, normalized, token);

        CheckKernels(Vector3.UnitX, joints, weights, matrices, raw, normalized);
        Assert.InRange(raw[0].Low, .9, 1.1);
        Assert.InRange(raw[0].High, .9, 1.1);
        Assert.True(normalized[0].Low > .9);
        Assert.Equal(0, Add(Add(100_000_000, 1), Add(-100_000_000, 1)));
    }

    /// <summary>Nonzero values below the normalization threshold become zero, including optional subnormal input flushing.</summary>
    /// <param name="amplitude">The original normal's first component.</param>
    /// <param name="active">Whether its squared length clears the native cutoff.</param>
    [Theory]
    [InlineData(0f, false)]
    [InlineData(float.Epsilon, false)]
    [InlineData(1e-20f, false)]
    [InlineData(1e-17f, true)]
    public void TinyNormalsFollowTheSquaredLengthCutoff(float amplitude, bool active)
    {
        var token = TestContext.Current.CancellationToken;
        var normal = new Vector3(amplitude, 0, 0);
        Span<B> raw = stackalloc B[3];
        Span<B> normalized = stackalloc B[3];

        BlendSkinNormalDestinationBounds.Enclose(normal, [0], [1], Runtime([Matrix4x4.Identity]), raw, normalized,
            token);

        CheckKernels(normal, [0], [1], [Matrix4x4.Identity], raw, normalized);
        Assert.InRange(amplitude, raw[0].Low, raw[0].High);
        if (active)
        {
            Assert.True(normalized[0].Low > .99);
        }
        else
        {
            AssertZero(normalized);
        }
    }

    /// <summary>A complete window crossing the cutoff retains the normalized and zero outcomes.</summary>
    [Fact]
    public void ThresholdCrossingMatrixWindowUnionsBothBranches()
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.FromBounds((float)2e-18, (float)4e-18);
        var palette =
            BlendArmatureDestinationPalette.FromRuntimeMatrices([new BlendMatrixEnvelope(lanes)], Identity, Identity,
                token);
        Span<B> raw = stackalloc B[3];
        Span<B> normalized = stackalloc B[3];

        BlendSkinNormalDestinationBounds.Enclose(Vector3.UnitX, [0], [1], palette, raw, normalized, token);

        CheckKernels(Vector3.UnitX, [0], [1], [Matrix4x4.CreateScale(2e-18f, 1, 1)], raw, normalized);
        CheckKernels(Vector3.UnitX, [0], [1], [Matrix4x4.CreateScale(4e-18f, 1, 1)], raw, normalized);
        Assert.Equal(0, normalized[0].Low);
        Assert.True(normalized[0].High >= 1);
        Assert.True(raw[0].Low > 0);
    }

    /// <summary>Four ordered zero weights produce no source-normal fallback even when all palette indices repeat.</summary>
    [Fact]
    public void ZeroWeightRowsKeepBothRawAndNormalizedOutputsZero()
    {
        var token = TestContext.Current.CancellationToken;
        Span<B> raw = stackalloc B[3];
        Span<B> normalized = stackalloc B[3];

        BlendSkinNormalDestinationBounds.Enclose(new Vector3(2, -3, 4), [0, 0, 0, 0], [0, 0, 0, 0],
            Runtime([Matrix4x4.CreateRotationY(.8f)]), raw, normalized, token);

        AssertZero(raw);
        AssertZero(normalized);
    }

    /// <summary>Invalid zero slots, malformed weights, short or overlapping outputs and cancellation cannot publish lanes.</summary>
    [Fact]
    public void InvalidDomainsAndCancellationLeaveBothOutputsUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Runtime([Matrix4x4.Identity]);
        B[] raw = [B.Exact(11), B.Exact(11), B.Exact(11), B.Exact(11)];
        B[] normalized = [B.Exact(13), B.Exact(13), B.Exact(13), B.Exact(13)];
        int[][] invalidJoints = [[], [0, 0, 0, 0, 0], [-1], [1]];
        foreach (var joints in invalidJoints)
        {
            Assert.ThrowsAny<ArgumentException>(() => BlendSkinNormalDestinationBounds.Enclose(Vector3.One,
                joints, new float[joints.Length], palette, raw, normalized, token));
        }

        foreach (var weight in new[] { -.1f, 1.01f, float.NaN, float.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => BlendSkinNormalDestinationBounds.Enclose(Vector3.One,
                [0], [weight], palette, raw, normalized, token));
        }

        Assert.Throws<ArgumentException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(Vector3.One, [0], [], palette, raw, normalized, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(new Vector3(float.NaN), [0], [1], palette, raw, normalized,
                token));
        Assert.Throws<ArgumentException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(Vector3.One, [0], [1], palette, raw.AsSpan(0, 2), normalized,
                token));
        Assert.Throws<ArgumentException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(Vector3.One, [0], [1], palette, raw, normalized.AsSpan(0, 2),
                token));
        Assert.Throws<ArgumentException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(Vector3.One, [0], [1], palette, raw.AsSpan(0, 3), raw.AsSpan(1, 3),
                token));
        Assert.Throws<OperationCanceledException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(Vector3.One, [0], [1], palette, raw, normalized,
                new CancellationToken(true)));
        var oversized = BlendArmatureDestinationPalette.FromRuntimeMatrices(Enumerable.Repeat(Identity, 1025).ToArray(),
            Identity, Identity, token);
        Assert.Throws<NotSupportedException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(Vector3.One, [0], [1], oversized, raw, normalized, token));
        AssertUnchanged(raw, 11);
        AssertUnchanged(normalized, 13);
    }

    /// <summary>Zero weights still execute their matrix node, and finite raw output does not excuse a squared-length overflow.</summary>
    [Fact]
    public void NonfiniteIntermediateRefusalIsAtomicIncludingZeroWeightTransforms()
    {
        var token = TestContext.Current.CancellationToken;
        var huge = Runtime([Matrix4x4.CreateScale(float.MaxValue)]);
        var identity = Runtime([Matrix4x4.Identity]);
        B[] raw = [B.Exact(17), B.Exact(17), B.Exact(17)];
        B[] normalized = [B.Exact(19), B.Exact(19), B.Exact(19)];

        Assert.Throws<NotSupportedException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(new Vector3(2), [0], [0], huge, raw, normalized, token));
        Assert.Throws<NotSupportedException>(() =>
            BlendSkinNormalDestinationBounds.Enclose(new Vector3(1e20f, 0, 0), [0], [1], identity, raw, normalized,
                token));

        AssertUnchanged(raw, 17);
        AssertUnchanged(normalized, 19);
    }

    /// <summary>The highest legal palette index remains available without imposing the smaller slot limit on joints.</summary>
    [Fact]
    public void MaximumPaletteRetainsItsLastOriginalJoint()
    {
        var token = TestContext.Current.CancellationToken;
        var channels = Enumerable.Repeat(Identity, 1024).ToArray();
        channels[^1] = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 3, 4));
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels, Identity, Identity, token);
        Span<B> raw = stackalloc B[3];
        Span<B> normalized = stackalloc B[3];

        BlendSkinNormalDestinationBounds.Enclose(Vector3.UnitY, [1023], [.5f], palette, raw, normalized, token);

        Contains(raw, new Vector3(0, 1.5f, 0));
        Contains(normalized, Vector3.UnitY);
    }

    /// <summary>Creates immutable actual-runtime palette points with identity modifier spaces.</summary>
    private static BlendArmatureDestinationPalette Runtime(IReadOnlyList<Matrix4x4> matrices)
    {
        return BlendArmatureDestinationPalette.FromRuntimeMatrices(
            matrices.Select(BlendMatrixEnvelope.FromMatrix).ToArray(),
            Identity, Identity, TestContext.Current.CancellationToken);
    }

    /// <summary>Checks independent scalar kernels with and without multiply-add contraction and subnormal flushing.</summary>
    private static void CheckKernels(Vector3 normal, ReadOnlySpan<int> joints, ReadOnlySpan<float> weights,
        IReadOnlyList<Matrix4x4> matrices, ReadOnlySpan<B> raw, ReadOnlySpan<B> normalized)
    {
        for (var mode = 0; mode < 4; mode++)
        {
            var expected = Native(normal, joints, weights, matrices, (mode & 1) != 0, (mode & 2) != 0);
            Contains(raw, expected.Raw);
            Contains(normalized, expected.Normalized);
        }
    }

    /// <summary>Executes only point Float32 operations and never calls an interval or production normal helper.</summary>
    private static (Vector3 Raw, Vector3 Normalized) Native(Vector3 normal, ReadOnlySpan<int> joints,
        ReadOnlySpan<float> weights, IReadOnlyList<Matrix4x4> matrices, bool fused, bool flush)
    {
        var raw = Vector3.Zero;
        for (var slot = 0; slot < joints.Length; slot++)
        for (var axis = 0; axis < 3; axis++)
        {
            var transformed = 0f;
            for (var component = 0; component < 3; component++)
            {
                transformed = MultiplyAdd(Flush(normal[component], flush),
                    Flush(matrices[joints[slot]][component, axis], flush), transformed, fused, flush);
            }

            var weighted = Flush(Multiply(Flush(transformed, flush), Flush(weights[slot], flush)), flush);
            raw[axis] = slot == 0 ? weighted : Flush(Add(Flush(raw[axis], flush), weighted), flush);
        }

        var x = Flush(raw.X, flush);
        var squared = Flush(Multiply(x, x), flush);
        for (var axis = 1; axis < 3; axis++)
        {
            var value = Flush(raw[axis], flush);
            squared = MultiplyAdd(value, value, squared, fused, flush);
        }

        if (!(squared > BitConverter.Int32BitsToSingle(0x0554AD2E)))
        {
            return (raw, Vector3.Zero);
        }

        var length = Flush(MathF.Sqrt(squared), flush);
        var normalized = Vector3.Zero;
        for (var axis = 0; axis < 3; axis++)
        {
            normalized[axis] = Flush(Divide(Flush(raw[axis], flush), length), flush);
        }

        return (raw, normalized);
    }

    /// <summary>Separates scalar stores to prevent the independent unfused kernel from accidentally contracting.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Multiply(float left, float right)
    {
        return left * right;
    }

    /// <summary>Preserves a scalar addition boundary in the independent point kernel.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Add(float left, float right)
    {
        return left + right;
    }

    /// <summary>Preserves direct component division rather than reciprocal multiplication.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Divide(float numerator, float denominator)
    {
        return numerator / denominator;
    }

    /// <summary>Executes an admitted scalar contraction or the two separately stored point operations.</summary>
    private static float MultiplyAdd(float left, float right, float sum, bool fused, bool flush)
    {
        return Flush(
            fused
                ? MathF.FusedMultiplyAdd(left, right, Flush(sum, flush))
                : Add(Flush(Multiply(left, right), flush), Flush(sum, flush)), flush);
    }

    /// <summary>Optionally flushes subnormal values while preserving ordinary Float32 values.</summary>
    private static float Flush(float value, bool enabled)
    {
        return enabled && MathF.Abs(value) < BitConverter.Int32BitsToSingle(0x00800000) ? 0 : value;
    }

    /// <summary>Compares all three independently executed components against their interval endpoints.</summary>
    private static void Contains(ReadOnlySpan<B> actual, Vector3 expected)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(expected[axis], actual[axis].Low, actual[axis].High);
        }
    }

    /// <summary>Requires a true zero enclosure in every component without accepting a broad interval around it.</summary>
    private static void AssertZero(ReadOnlySpan<B> actual)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(0, actual[axis].Low);
            Assert.Equal(0, actual[axis].High);
        }
    }

    /// <summary>Checks both endpoints and any trailing lanes after a refused or canceled enclosure.</summary>
    private static void AssertUnchanged(ReadOnlySpan<B> actual, double sentinel)
    {
        foreach (var lane in actual)
        {
            Assert.Equal(sentinel, lane.Low);
            Assert.Equal(sentinel, lane.High);
        }
    }
}
