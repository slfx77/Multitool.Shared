// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks affine error propagation and whole-span range admission independently of serialized material fixtures.</summary>
public sealed class ModelGltfPropertyAffineTests
{
    /// <summary>A source-layer multiplier scales prior conversion error and refuses an over-budget output certificate.</summary>
    [Fact]
    public void ModulationAmplifiesPriorErrorBeforeAdmission()
    {
        var curve = new ModelGltfNumericCurve([0, 2], [.125f, .375f], 1, SceneInterpolation.Linear);
        var proof = Proof(2, false);
        var output =
            ModelGltfPropertyAffine.Apply(curve, proof, 1e-8, TestContext.Current.CancellationToken, out var error);
        Assert.Equal([.25f, .75f], output.Values);
        Assert.InRange(error, 2e-8, ModelGltfPropertyCurves.StageAllowance);
        Assert.Throws<NotSupportedException>(() => ModelGltfPropertyAffine.Apply(curve, proof,
            3e-7, TestContext.Current.CancellationToken, out _));
        Assert.Equal([.125f, .375f], curve.Values);
    }

    /// <summary>Replacement removes all source-value and tangent dependencies, including their prior error.</summary>
    [Fact]
    public void ReplacementEliminatesPriorErrorAndCubicDerivatives()
    {
        var curve = new ModelGltfNumericCurve([0, 2],
            [float.MaxValue, -float.MaxValue, float.MaxValue, -float.MaxValue, float.MaxValue, -float.MaxValue],
            1, SceneInterpolation.CubicSpline);
        var output = ModelGltfPropertyAffine.Apply(curve, Proof(.25f, true), 1e100,
            TestContext.Current.CancellationToken, out var error);
        Assert.Equal([0f, .25f, 0, 0, .25f, 0], output.Values);
        Assert.InRange(error, 0, ModelGltfPropertyCurves.StageAllowance);
        ModelGltfPropertyRange.Require(output, 0, 1, TestContext.Current.CancellationToken);
        Assert.Equal(-float.MaxValue, curve.Values[1]);
        Assert.Equal(float.MaxValue, curve.Values[4]);
    }

    /// <summary>Signed modulation changes derivatives by the multiplier without adding the static factor to tangent slots.</summary>
    [Fact]
    public void CubicModulationPreservesScaledDerivativesAndPolynomial()
    {
        var curve = new ModelGltfNumericCurve([0, 2], [7, .125f, .25f, -.5f, .375f, 9], 1,
            SceneInterpolation.CubicSpline);
        var output = ModelGltfPropertyAffine.Apply(curve, Proof(-2, false), 0,
            TestContext.Current.CancellationToken, out var error);
        Assert.Equal([-14f, -.25f, -.5f, 1, -.75f, -18], output.Values);
        for (var index = 0; index <= 64; index++)
        {
            var u = index / 64d;
            var expected = -2 * Hermite(.125, .375, .5, -1, u);
            var actual = Hermite(output.Values[1], output.Values[4], output.Values[2] * 2d, output.Values[3] * 2d, u);
            Assert.InRange(Math.Abs(expected - actual), 0, Math.Max(error, 1e-15));
        }

        ModelGltfPropertyRange.Require(output, double.NegativeInfinity, double.PositiveInfinity,
            TestContext.Current.CancellationToken);
        Assert.Equal([7f, .125f, .25f, -.5f, .375f, 9], curve.Values);
    }

    /// <summary>Valid endpoint samples do not admit a cubic with an out-of-range interior polynomial.</summary>
    [Fact]
    public void RangeCertificationExaminesInteriorCubicControls()
    {
        var curve = new ModelGltfNumericCurve([0, 2], [0, .5f, 4, -4, .5f, 0], 1, SceneInterpolation.CubicSpline);
        Assert.InRange(curve.Values[1], 0, 1);
        Assert.InRange(curve.Values[4], 0, 1);
        Assert.True(Hermite(.5, .5, 8, -8, .5) > 1);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfPropertyRange.Require(curve, 0, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Signed UV values and nonnegative HDR values have independent target bounds.</summary>
    [Fact]
    public void RangeCertificationUsesTheDeclaredPropertyDomain()
    {
        var signed = new ModelGltfNumericCurve([0, 2], [-12, 25], 1, SceneInterpolation.Linear);
        var hdr = new ModelGltfNumericCurve([0, 2], [2, 250], 1, SceneInterpolation.Linear);
        ModelGltfPropertyRange.Require(signed, double.NegativeInfinity, double.PositiveInfinity,
            TestContext.Current.CancellationToken);
        ModelGltfPropertyRange.Require(hdr, 0, double.PositiveInfinity, TestContext.Current.CancellationToken);
        Assert.Throws<NotSupportedException>(() => ModelGltfPropertyRange.Require(signed, 0, double.PositiveInfinity,
            TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfPropertyRange.Require(hdr, 0, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation interrupts projection and certification without modifying the borrowed source curve.</summary>
    [Fact]
    public void CancellationPreservesBorrowedNumericBuffers()
    {
        float[] times = [0, 2];
        float[] values = [.125f, .375f];
        var curve = new ModelGltfNumericCurve(times, values, 1, SceneInterpolation.Linear);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfPropertyAffine.Apply(curve, Proof(2, false), 0,
            cancellation.Token, out _));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfPropertyRange.Require(curve, 0, 1, cancellation.Token));
        Assert.Equal([0f, 2], times);
        Assert.Equal([.125f, .375f], values);
    }

    /// <summary>Obtains a real layer-algebra proof for a single scalar channel, without constructing unvalidated coefficients.</summary>
    private static ModelGltfPropertyMaterialProof Proof(float multiplier, bool replacement)
    {
        var equation = new SceneBlendEquation(replacement
                ? SceneBlendTerm.One
                : new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: false);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity,
            equation, equation, Vector4.One, new Vector4(multiplier));
        Assert.True(SceneTextureLayerProjection.TryCreate(layer, 1, out var projection));
        return new ModelGltfPropertyMaterialProof(1, 0, projection, 0, SceneTextureLayerRole.BaseColor, layer.Binding);
    }

    /// <summary>Evaluates the independent cubic equation using normalized interval tangents.</summary>
    private static double Hermite(double a, double b, double outgoing, double incoming, double u)
    {
        return (2 * u * u * u - 3 * u * u + 1) * a + (u * u * u - 2 * u * u + u) * outgoing +
               (-2 * u * u * u + 3 * u * u) * b + (u * u * u - u * u) * incoming;
    }
}
