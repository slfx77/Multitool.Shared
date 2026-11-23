// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained actual matrix images without replacing the original hierarchy reference or finite admission.</summary>
public sealed class SceneHierarchyRuntimeImageTests
{
    /// <summary>
    ///     Several hierarchy edges and an exact stored bind retain asymmetric runtime information and original Taylor
    ///     fields.
    /// </summary>
    [Fact]
    public void StoredImagesSurviveMultipleEdgesAndAnInverseBindProduct()
    {
        var actual = Matrix4x4.CreateTranslation(.25f, -.5f, 1);
        var reference = actual with { M41 = actual.M41 + MathF.ScaleB(1, -16) };
        var errors = new double[16];
        errors[12] = Math.ScaleB(1d, -14);
        var parent = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(reference), errors);
        var parentImage = SceneAffineMatrixEnvelope.FromMatrix(actual);
        Matrix4x4[] factors =
        [
            Matrix4x4.CreateScale(1.5f, .5f, 2) * Matrix4x4.CreateTranslation(.1f, -.25f, .125f),
            Matrix4x4.Identity with { M12 = .25f, M23 = -.5f, M41 = 2 },
            Matrix4x4.CreateTranslation(-2, 1, -.5f)
        ];
        var tightened = false;
        foreach (var factor in factors)
        {
            var localImage = SceneAffineMatrixEnvelope.FromMatrix(factor);
            var local = SceneHierarchyArithmetic.Nodes(localImage);
            var inputParent = parent;
            var oldParent = parent.ToArray();
            var original = SceneHierarchyArithmetic.FloatProduct(local, parent);
            parent = SceneHierarchyArithmetic.FloatProduct(local, parent, localImage, parentImage, out var image);
            Assert.Equal(oldParent, inputParent);
            var originalRuntime = SceneHierarchyArithmetic.RuntimeEnvelope(original);
            for (var lane = 0; lane < 16; lane++)
            {
                AssertTaylor(original[lane], parent[lane]);
                Assert.InRange(parent[lane].Error, 0, original[lane].Error);
                tightened |= parent[lane].Error < original[lane].Error;
                var fallback = originalRuntime.Components[lane];
                Assert.InRange(image.Components[lane].Low, fallback.Low, fallback.High);
                Assert.InRange(image.Components[lane].High, fallback.Low, fallback.High);
            }

            actual = factor * actual;
            AssertContains(image, actual);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(actual[lane / 4, lane % 4], parent[lane].LowInclusive, parent[lane].HighInclusive);
            }

            parentImage = image;
        }

        Assert.True(tightened);
    }

    /// <summary>
    ///     Native image propagation preserves its PC53 cancellation instead of adopting arbitrary binary32 reduction
    ///     images.
    /// </summary>
    [Fact]
    public void NativeImagesUseTheirOwnOrderedDoubleReduction()
    {
        var localMatrix = Matrix4x4.Identity with { M41 = 100_000_000, M42 = 1, M43 = -100_000_000 };
        var parentMatrix = Matrix4x4.Identity with { M21 = 1, M31 = 1 };
        var localImage = SceneAffineMatrixEnvelope.FromMatrix(localMatrix);
        var parentImage = SceneAffineMatrixEnvelope.FromMatrix(parentMatrix);
        var local = SceneHierarchyArithmetic.Nodes(localImage);
        var parent = SceneHierarchyArithmetic.Nodes(parentImage);
        var old = SceneHierarchyArithmetic.NativeProduct(local, parent);
        var result =
            SceneHierarchyArithmetic.NativeProduct(local, parent, localImage, parentImage, out var nativeImage);
        _ = SceneHierarchyArithmetic.FloatProduct(local, parent, localImage, parentImage, out var standardImage);
        var actual = SceneGrannySrtMath.ComposeWorld(localMatrix, parentMatrix);
        Assert.Equal(1f, actual.M41);
        AssertContains(nativeImage, actual);
        Assert.True(nativeImage.Components[12].High - nativeImage.Components[12].Low < 1e-4);
        Assert.InRange(0d, standardImage.Components[12].Low, standardImage.Components[12].High);
        for (var lane = 0; lane < 16; lane++)
        {
            AssertTaylor(old[lane], result[lane]);
        }
    }

    /// <summary>The native translation's first Float32 store remains visible before the parent translation is added.</summary>
    [Fact]
    public void NativeTranslationRetainsItsIntermediateStore()
    {
        var localMatrix = Matrix4x4.Identity with { M41 = 16_777_216, M42 = 1 };
        var parentMatrix = Matrix4x4.Identity with { M21 = 1, M41 = -16_777_216 };
        var localImage = SceneAffineMatrixEnvelope.FromMatrix(localMatrix);
        var parentImage = SceneAffineMatrixEnvelope.FromMatrix(parentMatrix);
        var local = SceneHierarchyArithmetic.Nodes(localImage);
        var parent = SceneHierarchyArithmetic.Nodes(parentImage);
        var original = SceneHierarchyArithmetic.NativeProduct(local, parent);
        var result = SceneHierarchyArithmetic.NativeProduct(local, parent, localImage, parentImage, out var runtime);
        var actual = SceneGrannySrtMath.ComposeWorld(localMatrix, parentMatrix);
        Assert.Equal(0f, actual.M41);
        Assert.Equal(1d, (double)localMatrix.M41 + localMatrix.M42 + parentMatrix.M41);
        AssertContains(runtime, actual);
        Assert.InRange(actual.M41, result[12].LowInclusive, result[12].HighInclusive);
        Assert.True(result[12].Error >= .999999);
        for (var lane = 0; lane < 16; lane++)
        {
            AssertTaylor(original[lane], result[lane]);
        }
    }

    /// <summary>An independent one-sided image refines the runtime hull without narrowing or mutating its original reference.</summary>
    [Fact]
    public void RuntimeEnvelopeKeepsAsymmetryAndRejectsContradictoryCandidates()
    {
        var matrix = SceneHierarchyArithmetic.Identity();
        matrix[12] = new Scalar(Bound.Exact(.25), Bound.Exact(.5), Bound.Exact(-.125), .125);
        var saved = matrix.ToArray();
        var fallback = SceneHierarchyArithmetic.RuntimeEnvelope(matrix);
        var candidate = fallback.Components.ToArray();
        candidate[12] = Bound.FromBounds(.25, .375);
        var image = SceneHierarchyArithmetic.RuntimeEnvelope(matrix, new SceneAffineMatrixEnvelope(candidate));
        Assert.Equal(.25, image.Components[12].Low);
        Assert.Equal(.375, image.Components[12].High);
        Assert.Equal(saved, matrix);
        candidate[12] = Bound.Exact(2);
        Assert.Equal(fallback.Components,
            SceneHierarchyArithmetic.RuntimeEnvelope(matrix, new SceneAffineMatrixEnvelope(candidate)).Components);
        candidate[12] = Bound.Exact(double.MaxValue);
        Assert.Equal(fallback.Components,
            SceneHierarchyArithmetic.RuntimeEnvelope(matrix, new SceneAffineMatrixEnvelope(candidate)).Components);
    }

    /// <summary>A finite actual root image remains valid when its conservative reference-plus-error hull exceeds Float32.</summary>
    [Fact]
    public void RuntimeEnvelopeDoesNotInventProductAdmissionForAnUnmultipliedRoot()
    {
        var original = SceneHierarchyArithmetic.Identity();
        original[12] = new Scalar(Bound.Exact(float.MaxValue), default, default, 2d * float.MaxValue);
        var broad = SceneHierarchyArithmetic.RuntimeEnvelope(original);
        Assert.True(broad.Components[12].High > float.MaxValue);
        var actual = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(-float.MaxValue, 0, 0));
        var narrowed = SceneHierarchyArithmetic.RuntimeEnvelope(original, actual);
        Assert.Equal(Bound.Exact(-float.MaxValue), narrowed.Components[12]);
        Assert.Equal(Bound.Exact(float.MaxValue), original[12].Value);
        Assert.Equal(2d * float.MaxValue, original[12].Error);
    }

    /// <summary>Invalid optional input images retain the existing finite product rather than inventing a different source.</summary>
    /// <param name="native">Whether the source uses the qualified PC53 schedule.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContradictoryOperandImageFallsBackToTheOriginalDomain(bool native)
    {
        var actual = Matrix4x4.CreateTranslation(.125f, -.25f, .5f);
        var actualImage = SceneAffineMatrixEnvelope.FromMatrix(actual);
        var wrong = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(20, 30, 40));
        var local = SceneHierarchyArithmetic.Nodes(actualImage);
        var parent = SceneHierarchyArithmetic.Identity();
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        SceneAffineMatrixEnvelope runtime;
        var original = native
            ? SceneHierarchyArithmetic.NativeProduct(local, parent)
            : SceneHierarchyArithmetic.FloatProduct(local, parent);
        var result = native
            ? SceneHierarchyArithmetic.NativeProduct(local, parent, wrong, identity, out runtime)
            : SceneHierarchyArithmetic.FloatProduct(local, parent, wrong, identity, out runtime);
        AssertContains(runtime, actual);
        for (var lane = 0; lane < 16; lane++)
        {
            AssertTaylor(original[lane], result[lane]);
            Assert.InRange(actual[lane / 4, lane % 4], result[lane].LowInclusive, result[lane].HighInclusive);
        }
    }

    /// <summary>An apparently harmless optional image cannot bypass original nonfinite product admission.</summary>
    /// <param name="native">Whether the original product uses PC53 or binary32 arithmetic.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OriginalOverflowStillRefusesBeforeOptionalImages(bool native)
    {
        var local = SceneHierarchyArithmetic.Nodes(
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue, 1, 1)));
        var parent = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2)));
        var misleading = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        if (native)
        {
            Assert.Throws<NotSupportedException>(() =>
                SceneHierarchyArithmetic.NativeProduct(local, parent, misleading, misleading, out _));
        }
        else
        {
            Assert.Throws<NotSupportedException>(() =>
                SceneHierarchyArithmetic.FloatProduct(local, parent, misleading, misleading, out _));
        }
    }

    /// <summary>Checks the unchanged ideal value and both time derivatives independently of its tighter error.</summary>
    /// <param name="original">The established ordinary proof.</param>
    /// <param name="actual">The image-aware proof.</param>
    private static void AssertTaylor(Scalar original, Scalar actual)
    {
        Assert.Equal(original.Value, actual.Value);
        Assert.Equal(original.First, actual.First);
        Assert.Equal(original.Second, actual.Second);
    }

    /// <summary>Compares all sixteen actual matrix lanes with the independently retained runtime envelope.</summary>
    /// <param name="envelope">The analytic matrix image.</param>
    /// <param name="actual">A separately executed matrix.</param>
    private static void AssertContains(SceneAffineMatrixEnvelope envelope, Matrix4x4 actual)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(actual[lane / 4, lane % 4], envelope.Components[lane].Low, envelope.Components[lane].High);
        }
    }
}
