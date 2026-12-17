// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Xunit;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks common-reciprocal contraction against stored inverse paths without replacing the original graph.</summary>
public sealed class BlendMatrixInverseWitnessTests
{
    private const float Center = 262144;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private static readonly BlendNativeSkinGroup[] Active = [new(0, 1)];

    /// <summary>Large rest offsets contract before reciprocal multiplication while all stored outputs remain enclosed.</summary>
    /// <param name="x">Signed first diagonal, including an inexact reciprocal.</param>
    /// <param name="w">Homogeneous diagonal whose inverse must survive subsequent translations.</param>
    /// <param name="refined">Selects the native RCPPS/FMA schedule; only these rows require x86 SSE.</param>
    [Theory]
    [InlineData(1f, 1f, false)]
    [InlineData(3f, 2f, false)]
    [InlineData(-3f, 2f, false)]
    [InlineData(1f, 1f, true)]
    [InlineData(3f, 2f, true)]
    [InlineData(-3f, 2f, true)]
    public void CommonReciprocalContractsOffsetsAndRetainsStoredGraph(float x, float w, bool refined)
    {
        Assert.SkipWhen(refined && !Sse.IsSupported, "The native reciprocal probe requires x86 SSE.");
        var token = TestContext.Current.CancellationToken;
        var rest = new Matrix4x4(x, 0, 0, 0, 0, 5, 0, 0, 0, 0, 7, 0, Center, 0, 0, w);
        var source = BlendMatrixEnvelope.FromMatrix(rest);
        var inverse = BlendMatrixInverseBounds.Enclose(source, out var witness, token);
        Assert.NotNull(witness);
        Assert.Same(inverse, witness.Inverse);
        Assert.Equal(BlendMatrixInverseBounds.Enclose(source, token).Components, inverse.Components);
        var helperMatrix = Matrix4x4.CreateTranslation(128, 11, -9);
        var jointMatrix = new Matrix4x4(0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 17, 0, 0, 1);
        var armatureMatrix = Matrix4x4.CreateScale(.5f, 2, 1);
        var helper = BlendMatrixEnvelope.FromMatrix(helperMatrix);
        var joint = BlendMatrixEnvelope.FromMatrix(jointMatrix);
        var armature = BlendMatrixEnvelope.FromMatrix(armatureMatrix);
        var point = new Vector3(Center / w, 2, 3);
        B[] input = [B.Exact(point.X), B.Exact(point.Y), B.Exact(point.Z), B.Exact(1)];
        var reference = Reference(input, inverse, helper, joint, armature);
        var completed = (B[])reference.Clone();
        witness.RefineReference(input, helper, joint, armature, completed, token);
        Assert.True(Width(completed) < Width(reference));
        Assert.InRange(1d / w, completed[3].Low, completed[3].High);
        if (w > 1)
        {
            Assert.True(completed[3].High < .51);
        }

        var target = A.Product(Identity, A.Product(helper, joint, token), token);
        var palette =
            BlendArmatureDestinationPalette.FromConstraintTargets([target], [inverse], armature, Identity, Identity,
                token);
        var proof = BlendArmatureChannelPointBounds.TryCreate(inverse, helper, joint, armature, palette.Channels[0],
            witness, token);
        Assert.NotNull(proof);
        var charged = 0;
        var refinedPalette = palette.WithPointBounds([proof], count => charged += count, token);
        var output = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, refinedPalette, output, token);
        Assert.Equal(2, charged);
        var diagnosticOutput = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, Active,
            palette.WithPointBounds([proof], null, token), diagnosticOutput, out var diagnostic, token);
        Assert.Equal(output, diagnosticOutput);
        var stages = Assert.IsType<BlendArmaturePointDiagnostic>(diagnostic);
        Assert.True(stages.PointProof);
        Assert.True(stages.InverseWitness);
        Assert.True(stages.Completed);
        Assert.Equal(0, stages.Joint);
        Assert.Equal(1, stages.Weight);
        Assert.Equal(0, stages.HelperWidth);
        Assert.Equal(0, stages.JointWorldWidth);
        Assert.Equal(0, stages.ArmatureInverseWidth);
        Assert.True(stages.InverseRestWidth > 0);
        Assert.InRange(BlendArmaturePointDiagnostic.Width(stages.ReferenceAfter), 0,
            BlendArmaturePointDiagnostic.Width(stages.ReferenceBefore));
        Assert.InRange(stages.After.Low, stages.Before.Low, stages.Before.High);
        Assert.InRange(stages.After.High, stages.Before.Low, stages.Before.High);
        Assert.Equal(output[stages.Axis], stages.ModifierOutput);
        var nativeInverse = NativeInverse(x, w, refined);
        var expectedReference =
            Reference(input, BlendMatrixEnvelope.FromMatrix(nativeInverse), helper, joint, armature);
        for (var axis = 0; axis < 4; axis++)
        {
            Assert.InRange(expectedReference[axis].Low, completed[axis].Low, completed[axis].High);
            Assert.InRange(expectedReference[axis].High, completed[axis].Low, completed[axis].High);
        }

        var nativeTarget = StoredProduct(Matrix4x4.Identity, StoredProduct(helperMatrix, jointMatrix));
        var channel = StoredProduct(nativeInverse, StoredProduct(nativeTarget, armatureMatrix));
        var destination = StoredModifierPosition(point, channel);
        Assert.InRange(destination.X, output[0].Low, output[0].High);
        Assert.InRange(destination.Y, output[1].Low, output[1].High);
        Assert.InRange(destination.Z, output[2].Low, output[2].High);
        Assert.Equal(Center, source.Components[12].Low);
        Assert.Equal(w, source.Components[15].Low);
    }

    /// <summary>Subnormal numerator inputs and final flushes stay enclosed rather than becoming exact zero assumptions.</summary>
    [Fact]
    public void SubnormalTranslationIncludesRetainedAndFlushedOutputs()
    {
        var token = TestContext.Current.CancellationToken;
        var tiny = BitConverter.Int32BitsToSingle(1 << 21);
        var rest = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(tiny, 0, 0));
        var inverse = BlendMatrixInverseBounds.Enclose(rest, out var witness, token);
        Assert.NotNull(witness);
        B[] point = [B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(1)];
        var reference = Reference(point, inverse, Identity, Identity, Identity);
        witness.RefineReference(point, Identity, Identity, Identity, reference, token);
        Assert.InRange(-(double)tiny, reference[0].Low, reference[0].High);
        Assert.InRange(0d, reference[0].Low, reference[0].High);
    }

    /// <summary>Copied owners, prepaid work failures and cancellation cannot publish a different or partial proof.</summary>
    [Fact]
    public void IdentityWorkAndCancellationRemainMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        var inverse = BlendMatrixInverseBounds.Enclose(Identity, out var witness, token);
        Assert.NotNull(witness);
        var channel = A.Product(inverse, A.Product(Identity, A.Product(Identity, Identity, token), token), token);
        var copied = new BlendMatrixEnvelope(inverse.Components);
        Assert.Throws<ArgumentException>(() => BlendArmatureChannelPointBounds.TryCreate(copied,
            Identity, Identity, Identity, channel, witness, token));
        var proof = BlendArmatureChannelPointBounds.TryCreate(inverse, Identity, Identity, Identity, channel, witness,
            token);
        Assert.NotNull(proof);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([channel], Identity, Identity, token);
        var failure = new NotSupportedException("persistent common-reciprocal work allowance");
        var failing = palette.WithPointBounds([proof], _ => throw failure, token);
        B[] input = [B.Exact(1), B.Exact(2), B.Exact(3)];
        B[] destination = [B.Exact(17), B.Exact(17), B.Exact(17)];
        var diagnostic = new BlendArmaturePointDiagnostic { Joint = 19 };
        Assert.Same(failure,
            Assert.Throws<NotSupportedException>(() =>
                failing.RefinePoint(0, input, destination, out diagnostic, token)));
        Assert.Equal(19, diagnostic.Joint);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        var canceling = palette.WithPointBounds([proof], count =>
        {
            charged += count;
            canceled.Cancel();
        }, token);
        Assert.Throws<OperationCanceledException>(() =>
            canceling.RefinePoint(0, input, destination, out diagnostic, canceled.Token));
        Assert.Equal(19, diagnostic.Joint);
        Assert.Equal(2, charged);
        Assert.All(destination, value =>
        {
            Assert.Equal(17, value.Low);
            Assert.Equal(17, value.High);
        });
        Assert.Throws<OperationCanceledException>(() =>
            BlendMatrixInverseBounds.Enclose(Identity, out _, canceled.Token));
    }

    /// <summary>Original singular returns and uncertain or overflowing graph refusals precede optional evidence.</summary>
    [Fact]
    public void OriginalInversePolicyRemainsAuthoritative()
    {
        var token = TestContext.Current.CancellationToken;
        var singular =
            BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromMatrix(default), out var witness, token);
        Assert.Null(witness);
        Assert.All(singular.Components, lane =>
        {
            Assert.Equal(0, lane.Low);
            Assert.Equal(0, lane.High);
        });
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.FromBounds(-1, 1);
        Assert.Throws<NotSupportedException>(() =>
            BlendMatrixInverseBounds.Enclose(new BlendMatrixEnvelope(lanes), out _, token));
        var huge = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue));
        Assert.Throws<NotSupportedException>(() => BlendMatrixInverseBounds.Enclose(huge, out _, token));
    }

    /// <summary>
    ///     Every positive or negative stored reciprocal is included in ascending Float32 order, with no omitted output
    ///     endpoints.
    /// </summary>
    /// <param name="x">Signed first diagonal gives the reciprocal its required sign.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void StoredReciprocalCoverIncludesEveryFloatAndFullInverseLane(float x)
    {
        var token = TestContext.Current.CancellationToken;
        var source = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(x, 1, 1));
        var inverse = BlendMatrixInverseBounds.EncloseObjectWorld(source, out var witness, token);
        Assert.NotNull(witness);
        Assert.Same(source, witness.Source);
        Assert.Same(inverse, witness.Inverse);
        Assert.Equal(BlendMatrixInverseBounds.EncloseObjectWorld(source, token).Components, inverse.Components);
        Span<float> values = stackalloc float[BlendArmatureInputPointBounds.MaximumBranches];
        Assert.True(witness.TryGetReciprocals(values, out var count, token));
        Assert.InRange(count, 2, values.Length);
        var union = new B[16];
        for (var index = 0; index < count; index++)
        {
            Assert.True(x > 0 ? values[index] > 0 : values[index] < 0);
            if (index > 0)
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(MathF.BitIncrement(values[index - 1])),
                    BitConverter.SingleToInt32Bits(values[index]));
            }

            var branch = witness.EncloseAtReciprocal(values[index], token);
            for (var lane = 0; lane < 16; lane++)
            {
                union[lane] = index == 0 ? branch.Components[lane] : A.Union(union[lane], branch.Components[lane]);
            }
        }

        Assert.Equal(inverse.Components, union);
        Assert.False(witness.TryGetReciprocals(values[..1], out var partialCount, token));
        Assert.Equal(0, partialCount);
        var omitted = MathF.BitDecrement(values[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => witness.EncloseAtReciprocal(omitted, token));
    }

    /// <summary>Large reciprocal domains and object-safe retry results cannot acquire a truncated or different-source cover.</summary>
    [Fact]
    public void OversizedReciprocalAndSafeRetryKeepOriginalPolicies()
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.FromBounds(.99, 1.01);
        var source = new BlendMatrixEnvelope(lanes);
        var inverse = BlendMatrixInverseBounds.EncloseObjectWorld(source, out var witness, token);
        Assert.NotNull(witness);
        Span<float> values = stackalloc float[BlendArmatureInputPointBounds.MaximumBranches];
        Assert.False(witness.TryGetReciprocals(values, out var count, token));
        Assert.Equal(0, count);
        Assert.Equal(BlendMatrixInverseBounds.EncloseObjectWorld(source, token).Components, inverse.Components);
        var singular = BlendMatrixEnvelope.FromMatrix(default);
        var fallback = BlendMatrixInverseBounds.EncloseObjectWorld(singular, out var fallbackWitness, token);
        Assert.Null(fallbackWitness);
        Assert.Equal(BlendMatrixInverseBounds.EncloseObjectWorld(singular, token).Components, fallback.Components);
    }

    /// <summary>Evaluates the sparse packet numerator and each of the admitted reciprocal schedules independently.</summary>
    private static Matrix4x4 NativeInverse(float x, float w, bool refined)
    {
        var first = x * 5;
        var second = 7 * w;
        var determinant = first * second;
        var reciprocal = 1f / determinant;
        if (refined)
        {
            var seed = Sse.Reciprocal(Vector128.Create(determinant)).GetElement(0);
            var residual = MathF.FusedMultiplyAdd(-determinant, seed, 1);
            reciprocal = MathF.FusedMultiplyAdd(seed, residual, seed);
        }

        return new Matrix4x4(5 * second * reciprocal, 0, 0, 0,
            0, x * second * reciprocal, 0, 0, 0, 0, w * first * reciprocal, 0,
            -(Center * 5 * 7) * reciprocal, 0, 0, 7 * first * reciprocal);
    }

    /// <summary>Retains every mandatory Float32 product and pairwise addition in an independent runtime evaluation.</summary>
    private static Matrix4x4 StoredProduct(Matrix4x4 left, Matrix4x4 right)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var first = left[row, 0] * right[0, column] + left[row, 1] * right[1, column];
            var second = left[row, 2] * right[2, column] + left[row, 3] * right[3, column];
            result[row, column] = first + second;
        }

        return result;
    }

    /// <summary>Retains both object transforms and the one-weight modifier's stored displacement round trip.</summary>
    private static Vector3 StoredModifierPosition(Vector3 point, Matrix4x4 channel)
    {
        var armaturePoint = StoredTransform(point, Matrix4x4.Identity);
        var transformed = StoredTransform(armaturePoint, channel);
        // Weight and normalized contribution are exactly one, but subtraction and addition still store Float32.
        var delta = transformed - armaturePoint;
        var moved = armaturePoint + delta;
        return StoredTransform(moved, Matrix4x4.Identity);
    }

    /// <summary>Uses the admitted ordered scalar transform with each product and sum stored independently.</summary>
    private static Vector3 StoredTransform(Vector3 point, Matrix4x4 matrix)
    {
        return new Vector3(
            StoredCoordinate(point, matrix, 0), StoredCoordinate(point, matrix, 1), StoredCoordinate(point, matrix, 2));
    }

    /// <summary>Retains the zero-started three-term reduction followed by the translation store.</summary>
    private static float StoredCoordinate(Vector3 point, Matrix4x4 matrix, int axis)
    {
        var value = 0f;
        value += point.X * matrix[0, axis];
        value += point.Y * matrix[1, axis];
        value += point.Z * matrix[2, axis];
        return value + matrix[3, axis];
    }

    /// <summary>Computes the exact-real four-coordinate reference separately from later runtime store losses.</summary>
    private static B[] Reference(B[] point, params BlendMatrixEnvelope[] factors)
    {
        var result = (B[])point.Clone();
        foreach (var factor in factors)
        {
            var next = new B[4];
            for (var column = 0; column < 4; column++)
            {
                var value = B.Exact(0);
                for (var row = 0; row < 4; row++)
                {
                    value += result[row] * factor.Components[row * 4 + column];
                }

                next[column] = value;
            }

            result = next;
        }

        return result;
    }

    /// <summary>Compares total widths without imposing a desired numerical acceptance threshold.</summary>
    private static double Width(B[] values)
    {
        return values.Sum(static value => value.High - value.Low);
    }
}
