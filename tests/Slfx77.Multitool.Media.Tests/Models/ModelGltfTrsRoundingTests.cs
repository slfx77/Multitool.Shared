// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks destination adoption of the shared rounding bound without changing playback arithmetic or admission.</summary>
public sealed class ModelGltfTrsRoundingTests
{
    /// <summary>The operation bound uses the complete symmetric magnitude interval and retains its existing overflow refusal.</summary>
    [Fact]
    public void OperationRoundingUsesReachedSpacingAndPreservesOverflowChecks()
    {
        Assert.Equal(Math.ScaleB(1, -25), ModelGltfTrsDestinationArithmetic.Round(1));
        Assert.Equal(Math.ScaleB(1, -24), ModelGltfTrsDestinationArithmetic.Round(Math.BitIncrement(1d)));
        Assert.Equal(float.Epsilon * .5, ModelGltfTrsDestinationArithmetic.Round(0));
        Assert.Equal(Float32RoundingBound.MaximumRoundoff(-float.MaxValue, float.MaxValue),
            ModelGltfTrsDestinationArithmetic.Round(float.MaxValue));
        // The generic conversion helper permits above-maximum values that still round finitely. This
        // destination profile deliberately preserves its stricter existing intermediate-overflow check.
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfTrsDestinationArithmetic.Round(Math.BitIncrement(float.MaxValue)));
        Assert.Throws<NotSupportedException>(() => ModelGltfTrsDestinationArithmetic.Round(double.NaN));
        Assert.Throws<NotSupportedException>(() => ModelGltfTrsDestinationArithmetic.Round(double.PositiveInfinity));
    }

    /// <summary>
    ///     A held quarter turn keeps raw Float32 amplitude and reflection while its complete diagonal bound becomes
    ///     tighter.
    /// </summary>
    [Fact]
    public void HeldQuarterTurnRetainsAmplitudeWithTighterCompleteRounding()
    {
        var component = MathF.Sqrt(.5f);
        var rotation = new Quaternion(0, 0, component, component);
        var factor = new SceneTrs(new Vector3(2, -3, 4), rotation, new Vector3(1, -1, 1));
        var errors = ModelGltfTrsDestinationArithmetic.FactorErrors(factor, factor, false, 0);
        // The previous magnitude*u allowance exceeded 1.5e-7 here. This complete bound still includes
        // the raw quaternion's amplitude deviation, all supported matrix schedules, and reflected scale.
        Assert.InRange(errors[0], double.Epsilon, .00000013);
        var actual = new AffineTransform(factor.Scale, factor.Rotation, factor.Translation);
        Assert.Equal(rotation, actual.Rotation);
        // Equal positive Z/W components have an exact normalized quarter-turn reference, independently
        // of Float32 matrix construction or the source's slightly nonunit amplitude.
        double[] ideal = [0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 2, -3, 4, 1];
        var matrix = actual.Matrix;
        for (var lane = 0; lane < ideal.Length; lane++)
        {
            Assert.InRange(Math.Abs(matrix[lane / 4, lane % 4] - ideal[lane]), 0, errors[lane]);
        }
    }
}
