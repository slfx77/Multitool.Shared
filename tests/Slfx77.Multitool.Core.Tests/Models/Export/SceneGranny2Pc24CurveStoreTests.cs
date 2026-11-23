// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks rounded-register storage through original numeric curves and complete native SRT images.</summary>
public sealed class SceneGranny2Pc24CurveStoreTests
{
    /// <summary>PC24 avoids a redundant output-store loss while PC53 retains its required Float32 rounding.</summary>
    /// <param name="precision">The original source arithmetic schedule.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void LinearCurveRetainsReferenceAndQualifiedStoreBudget(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(1, 1, [0, 1], [0, 1]);
        var nodes = new Node[1];
        var token = TestContext.Current.CancellationToken;
        SceneGranny2CurveTaylor.Enclose(curve, .25f, .5f, precision, false, nodes, token);
        if (precision == SceneGranny2Precision.Pc24)
        {
            // f(t)=t: four nonzero PC24 operation allowances total less than 1.3e-7.
            // Recharging the final store's 2^-25 half-spacing exceeds this budget.
            Assert.InRange(nodes[0].Error, 0, 1.3e-7);
        }
        else
        {
            // Since 40489b0a the store charges the attained 2^-25 spacing below .5 (half: 2^-26), not the
            // unattained larger spacing above it; the remainder is the carried binary64 operation allowance.
            Assert.InRange(nodes[0].Error, Math.ScaleB(1d, -26), Math.ScaleB(1d, -26) + 1e-15);
        }

        Assert.InRange(1d, nodes[0].First.Low, nodes[0].First.High);
        Assert.InRange(0d, nodes[0].Second.Low, nodes[0].Second.High);
        var sampled = new float[1];
        for (var step = 0; step <= 32; step++)
        {
            var seconds = .25f + .25f * step / 32;
            SceneGranny2NumericSampler.Sample(curve, seconds, precision, sampled, token);
            Assert.Equal(seconds, sampled[0]);
            Assert.InRange(seconds, nodes[0].Value.Low, nodes[0].Value.High);
            Assert.InRange(sampled[0], nodes[0].LowInclusive, nodes[0].HighInclusive);
        }
    }

    /// <summary>A PC24 register below the normal Float32 range still needs its actual underflow store.</summary>
    /// <param name="precision">Either admitted source precision with its original exponent range.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SubnormalCurveOutputRetainsRequiredStoreLoss(SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(1, 1, [0, 1], [0, float.Epsilon]);
        var nodes = new Node[1];
        var token = TestContext.Current.CancellationToken;
        SceneGranny2CurveTaylor.Enclose(curve, .75f, .75f, precision, false, nodes, token);
        var sampled = new float[1];
        SceneGranny2NumericSampler.Sample(curve, .75f, precision, sampled, token);
        Assert.Equal(1, BitConverter.SingleToInt32Bits(sampled[0]));
        Assert.InRange(.75 * float.Epsilon, nodes[0].Value.Low, nodes[0].Value.High);
        Assert.True(nodes[0].Error >= .24 * float.Epsilon);
        Assert.InRange(sampled[0], nodes[0].LowInclusive, nodes[0].HighInclusive);
    }

    /// <summary>Quadratic curve stores and pose finalization feed actual SRT image contraction without changing source frames.</summary>
    /// <param name="precision">The unchanged curve and finalizer arithmetic schedule.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void QuadraticSrtImageEnclosesNativeFramesAndRetainsMetadata(SceneGranny2Precision precision)
    {
        var translation = new SceneGrannyCurve(2, 3, [0, 1, 2, 3],
        [
            1024, -1024, 0, 1024.25f, -1024.25f, .25f,
            1024.5f, -1024.5f, .5f, 1024.75f, -1024.75f, .75f
        ], 3);
        var rotation = new SceneGrannyCurve(2, 4, [0, 1, 2, 3],
            [0, 0, 0, .95f, 0, 0, 0, .951f, 0, 0, 0, .952f, 0, 0, 0, .953f], 3);
        var controls = rotation.ControlPoints.ToArray();
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, null,
            SceneGranny2Precision.Pc53, precision, token);
        const float start = .25f;
        const float stop = .2501f;
        var original = SceneGranny2SrtBounds.Enclose(source, start, stop, token);
        var admitted = SceneGranny2SrtBounds.EncloseDefined(source, start, stop, token);
        var image = original.Lanes.ToArray();
        SceneGranny2SrtImages.TryContract(source, start, stop, admitted.RotationSigns, image, token);
        for (var lane = 0; lane < image.Length; lane++)
        {
            Assert.InRange(image[lane].Low, original.Lanes[lane].Low, original.Lanes[lane].High);
            Assert.InRange(image[lane].High, original.Lanes[lane].Low, original.Lanes[lane].High);
        }

        var nodes = new Node[16];
        SceneGranny2SrtTaylor.EncloseAdmitted(source, start, stop, admitted.RotationSigns, nodes, token);
        for (var step = 0; step <= 32; step++)
        {
            var seconds = (float)(start + ((double)stop - start) * step / 32);
            // The repeated first control gives x(t)=1024+t²/8 before original native rounding.
            Assert.InRange(1024 + (double)seconds * seconds / 8, nodes[0].Value.Low, nodes[0].Value.High);
            Assert.InRange(seconds / 4d, nodes[0].First.Low, nodes[0].First.High);
            Assert.InRange(.25, nodes[0].Second.Low, nodes[0].Second.High);
            var frame = SceneGranny2FrameBounds.FromFrame(source.SampleFrame(seconds, token), token);
            for (var lane = 0; lane < nodes.Length; lane++)
            {
                Assert.InRange(frame.Lanes[lane].Low, image[lane].Low, image[lane].High);
                Assert.InRange(frame.Lanes[lane].Low, admitted.Lanes[lane].Low, admitted.Lanes[lane].High);
                Assert.InRange(frame.Lanes[lane].Low, nodes[lane].LowInclusive, nodes[lane].HighInclusive);
            }
        }

        Assert.Equal(controls, rotation.ControlPoints);
        Assert.Same(translation, source.Translation);
        Assert.Same(rotation, source.Rotation);
        Assert.Equal(precision, admitted.Precision);
        Assert.Equal(source.Components, admitted.Components);
    }
}
