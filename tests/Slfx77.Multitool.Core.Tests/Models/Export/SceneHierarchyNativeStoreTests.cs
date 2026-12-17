// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks tighter native stores against the qualified runtime, retained inherited errors and original finite
///     admission.
/// </summary>
public sealed class SceneHierarchyNativeStoreTests
{
    private const double DoubleRoundoff = 1d / 9007199254740992;

    /// <summary>
    ///     A moving parent and canceling translation retain exact runtime outcomes without demanding gain from a
    ///     saturated store.
    /// </summary>
    [Fact]
    public void NarrowMovingParentAndCancellationTightenNativeStores()
    {
        var localMatrix = Matrix4x4.Identity with { M41 = 1_000_000, M42 = 1, M43 = -1_000_000 };
        var parentMatrix = Matrix4x4.Identity with { M11 = 1.5f, M21 = 1.5f, M31 = 1.5f, M41 = 1.5f };
        var parent = Nodes(parentMatrix);
        var middle = MathF.BitIncrement(parentMatrix.M41);
        var last = MathF.BitIncrement(middle);
        parent[12] = Scalar.Parameter(Bound.FromBounds(parentMatrix.M41, last), 0);
        var local = Nodes(localMatrix);
        var legacy = LegacyNativeProduct(local, parent);
        var actual = SceneHierarchyArithmetic.NativeProduct(local, parent);
        AssertPreservedAndNoWorse(legacy, actual);
        Assert.Equal(legacy[0].Error, actual[0].Error);
        Assert.True(actual[12].Error >= Math.ScaleB(1d, -23));
        float[] translations = [parentMatrix.M41, middle, last];
        float[] expectedTranslations = [3, 3, 3 + MathF.ScaleB(1, -22)];
        double[] expectedErrors = [0, Math.ScaleB(1d, -23), 0];
        for (var sample = 0; sample < translations.Length; sample++)
        {
            var sampledParent = parentMatrix with { M41 = translations[sample] };
            var runtime = SceneGrannySrtMath.ComposeWorld(localMatrix, sampledParent);
            // The local translation first stores exactly as 1.5; the middle final sum ties to even at 3.
            Assert.Equal(1.5f, runtime.M11);
            Assert.Equal(expectedTranslations[sample], runtime.M41);
            Assert.Equal(expectedErrors[sample], Math.Abs(runtime.M41 - (1.5 + translations[sample])));
            AssertRuntimeEnclosed(actual, runtime, localMatrix, sampledParent);
        }
    }

    /// <summary>
    ///     Refining stores preserves declared local and parent errors as well as the original value and derivative
    ///     fields.
    /// </summary>
    [Fact]
    public void InheritedErrorsSurviveTheIndependentStoreRefinement()
    {
        var localMatrix = Matrix4x4.Identity with { M41 = 1024, M42 = .75f, M43 = -1024 };
        var parentMatrix = Matrix4x4.Identity with { M21 = 1, M31 = 1, M41 = 1.5f };
        var local = Nodes(localMatrix);
        var parent = Nodes(parentMatrix);
        local[12] = new Scalar(local[12].Value, Bound.FromBounds(-.25, .25), Bound.FromBounds(-.5, .5), .125);
        parent[0] = new Scalar(parent[0].Value, Bound.Exact(0), Bound.Exact(0), Math.ScaleB(1d, -20));
        var legacy = LegacyNativeProduct(local, parent);
        var actual = SceneHierarchyArithmetic.NativeProduct(local, parent);
        AssertPreservedAndNoWorse(legacy, actual);
        Assert.True(actual[12].Error >= .125);
        int[] directions = [-1, 0, 1];
        foreach (var localDirection in directions)
        {
            foreach (var parentDirection in directions)
            {
                var sampledLocal = localMatrix with { M41 = localMatrix.M41 + localDirection * .125f };
                var sampledParent = parentMatrix with
                {
                    M11 = parentMatrix.M11 + parentDirection * MathF.ScaleB(1, -20)
                };
                AssertRuntimeEnclosed(actual, SceneGrannySrtMath.ComposeWorld(sampledLocal, sampledParent),
                    localMatrix, parentMatrix);
            }
        }
    }

    /// <summary>Native stores keep gradual subnormals and round the local translation before adding the parent translation.</summary>
    [Fact]
    public void GradualSubnormalsAndIntermediateTranslationStoreRemainVisible()
    {
        var localMatrix = Matrix4x4.Identity with
        {
            M11 = 3 * float.Epsilon, M22 = -5 * float.Epsilon, M33 = 7 * float.Epsilon,
            M41 = 3 * float.Epsilon, M42 = -5 * float.Epsilon, M43 = 7 * float.Epsilon
        };
        var parentMatrix = Matrix4x4.CreateScale(.5f, .25f, 2) with
        {
            M41 = float.Epsilon, M42 = -float.Epsilon, M43 = float.Epsilon
        };
        var local = Nodes(localMatrix);
        var parent = Nodes(parentMatrix);
        var proof = SceneHierarchyArithmetic.NativeProduct(local, parent);
        var runtime = SceneGrannySrtMath.ComposeWorld(localMatrix, parentMatrix);
        AssertPreservedAndNoWorse(LegacyNativeProduct(local, parent), proof);
        Assert.Equal(2 * float.Epsilon, runtime.M11);
        Assert.Equal(-float.Epsilon, runtime.M22);
        Assert.Equal(14 * float.Epsilon, runtime.M33);
        Assert.Equal(3 * float.Epsilon, runtime.M41);
        Assert.Equal(-2 * float.Epsilon, runtime.M42);
        Assert.Equal(15 * float.Epsilon, runtime.M43);
        AssertRuntimeEnclosed(proof, runtime, localMatrix, parentMatrix);
        Assert.True(proof[0].Error >= .5 * float.Epsilon);
        Assert.True(proof[12].Error >= .5 * float.Epsilon);
    }

    /// <summary>
    ///     Even an exactly finite copy cannot bypass the original conservative overflow check; true overflow also
    ///     refuses.
    /// </summary>
    [Fact]
    public void OriginalFiniteAdmissionStillPrecedesOptionalRefinement()
    {
        var localMatrix = Matrix4x4.Identity with { M11 = float.MaxValue };
        var local = Nodes(localMatrix);
        var identity = Nodes(Matrix4x4.Identity);
        Assert.Equal(float.MaxValue, SceneGrannySrtMath.ComposeWorld(localMatrix, Matrix4x4.Identity).M11);
        Assert.Throws<NotSupportedException>(() => LegacyNativeProduct(local, identity));
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.NativeProduct(local, identity));
        var scale = Nodes(Matrix4x4.CreateScale(2));
        Assert.Throws<NotSupportedException>(() => LegacyNativeProduct(local, scale));
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.NativeProduct(local, scale));
    }

    /// <summary>Creates exact stored affine operands without executing hierarchy arithmetic.</summary>
    /// <param name="matrix">The finite fixture matrix.</param>
    /// <returns>Sixteen independent scalar references with no inherited error.</returns>
    private static Scalar[] Nodes(Matrix4x4 matrix)
    {
        return SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(matrix));
    }

    /// <summary>Reconstructs the previous native certificate using the exact generic store from frozen commit 2ab113f2.</summary>
    /// <param name="local">Original local values, derivatives and inherited errors.</param>
    /// <param name="parent">Original parent values, derivatives and inherited errors.</param>
    /// <returns>The legacy scheduled reference and complete error before the new optional store refinement.</returns>
    /// <exception cref="NotSupportedException">The established finite Float32 admission fails.</exception>
    private static Scalar[] LegacyNativeProduct(Scalar[] local, Scalar[] parent)
    {
        ReadOnlySpan<int> order = [1, 2, 0, 2, 1, 0, 1, 0, 2, 2, 1, 0];
        var result = Nodes(Matrix4x4.Identity);
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var first = order[row * 3];
                var value = local[row * 4 + first].Multiply(parent[first * 4 + column])
                    .Round(DoubleRoundoff, double.Epsilon);
                for (var term = 1; term < 3; term++)
                {
                    var lane = order[row * 3 + term];
                    var product = local[row * 4 + lane].Multiply(parent[lane * 4 + column])
                        .Round(DoubleRoundoff, double.Epsilon);
                    value = value.Add(product).Round(DoubleRoundoff, double.Epsilon);
                }

                value = FrozenStoreFloat32(value);
                if (row == 3)
                {
                    value = FrozenStoreFloat32(value.Add(parent[12 + column]).Round(DoubleRoundoff, double.Epsilon));
                }

                value.RequireFinite();
                var magnitude = (Bound.Exact(value.Value.Magnitude()) + Bound.Exact(value.Error)).High;
                if (!double.IsFinite(magnitude) || magnitude > float.MaxValue)
                {
                    throw new NotSupportedException("The legacy native fixture has no finite Float32 enclosure.");
                }

                result[row * 4 + column] = value;
            }
        }

        return result;
    }

    /// <summary>
    ///     Reproduces the complete generic Float32 store from frozen commit 2ab113f2, including its stored-image
    ///     contraction.
    /// </summary>
    /// <param name="value">The original reference, derivative and complete incoming-error node.</param>
    /// <returns>The historical enclosure using the unchanged coarse half-spacing API.</returns>
    private static Scalar FrozenStoreFloat32(Scalar value)
    {
        if (!value.IsFinite || !float.IsFinite((float)value.LowInclusive) ||
            !float.IsFinite((float)value.HighInclusive))
        {
            return new Scalar(Bound.Around(0, double.PositiveInfinity), Bound.Around(0, double.PositiveInfinity),
                Bound.Around(0, double.PositiveInfinity), double.PositiveInfinity);
        }

        var original = value.Round(Scalar.Float32RoundingUnit, Scalar.Float32SubnormalUnit);
        var stored = Bound.FromBounds((float)value.LowInclusive, (float)value.HighInclusive);
        var error = (stored - value.Value).Magnitude();
        var spacingError = (Bound.Exact(value.Error) +
                            Bound.Exact(Float32RoundingBound.MaximumRoundoff(value.LowInclusive, value.HighInclusive)))
            .High;
        return new Scalar(value.Value, value.First, value.Second,
            Math.Min(original.Error, Math.Min(error, spacingError)));
    }

    /// <summary>Checks that optional error tightening never changes the original Taylor fields or increases any allowance.</summary>
    /// <param name="legacy">The independently reconstructed original schedule.</param>
    /// <param name="actual">The complete current certificate for identical inputs.</param>
    private static void AssertPreservedAndNoWorse(Scalar[] legacy, Scalar[] actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(legacy[lane].Value, actual[lane].Value);
            Assert.Equal(legacy[lane].First, actual[lane].First);
            Assert.Equal(legacy[lane].Second, actual[lane].Second);
            Assert.InRange(actual[lane].Error, 0, legacy[lane].Error);
        }
    }

    /// <summary>
    ///     Compares the actual native composition to a separately evaluated exact-real product for these binary-rational
    ///     fixtures.
    /// </summary>
    /// <param name="proof">Certified reference and runtime deviations over the admitted input domain.</param>
    /// <param name="runtime">The actual qualified native execution, including its intermediate translation store.</param>
    /// <param name="referenceLocal">Unperturbed local reference at the selected parameter.</param>
    /// <param name="referenceParent">Unperturbed parent reference at that same parameter.</param>
    /// <remarks>
    ///     Every fixture product and exact sum fits binary64, including gradual Float32 subnormals. No native runtime
    ///     result is used as its own reference.
    /// </remarks>
    private static void AssertRuntimeEnclosed(Scalar[] proof, Matrix4x4 runtime,
        Matrix4x4 referenceLocal, Matrix4x4 referenceParent)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                double reference = 0;
                for (var term = 0; term < 4; term++)
                {
                    reference += (double)referenceLocal[row, term] * referenceParent[term, column];
                }

                var scalar = proof[row * 4 + column];
                Assert.InRange(reference, scalar.Value.Low, scalar.Value.High);
                Assert.InRange(runtime[row, column], scalar.LowInclusive, scalar.HighInclusive);
                Assert.InRange(Math.Abs(runtime[row, column] - reference), 0, scalar.Error);
            }
        }
    }
}
