// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-time derivatives and native finalization error separately from destination conversion.</summary>
public sealed class SceneGranny2SrtTaylorTests
{
    /// <summary>Translation and scale derivatives use seconds and retain complete shear without bind substitution.</summary>
    /// <param name="precision">The native sampler precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void LinearTranslationAndShearRetainAnalyticalDerivatives(SceneGranny2Precision precision)
    {
        var translation = new SceneGrannyCurve(1, 3, [0, 2], [1, -2, 3, 5, 4, 1]);
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 2], [1, 0, 0, 3, 2, 0]),
            new(1, 3, [0, 2], [0, 1, 0, -2, 1, 4]),
            new(1, 3, [0, 2], [0, 0, 1, 0, -4, -1])
        ];
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, null, rows,
            SceneGranny2Precision.Pc53, precision, TestContext.Current.CancellationToken);
        var result = Enclose(source, .25f, .75f);
        double[] slopes = [2, 3, -1, 0, 0, 0, 0, 1, 1, 0, -1, 0, 2, 0, -2, -1];
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(slopes[lane], result[lane].First.Low, result[lane].First.High);
            Assert.InRange(result[lane].First.High - result[lane].First.Low, 0, 1e-10);
            Assert.InRange(0d, result[lane].Second.Low, result[lane].Second.High);
            Assert.InRange(result[lane].Second.Magnitude(), 0, 1e-10);
        }

        AssertSamples(source, .25f, .75f, result);
    }

    /// <summary>Constant near-unit and reciprocal branches retain captured native output bits and zero reference motion.</summary>
    /// <param name="precision">The original precision.</param>
    /// <param name="value">Stored quaternion amplitude.</param>
    /// <param name="negativeRest">Whether the original contribution policy negates the stored quaternion.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, .95f, false)]
    [InlineData(SceneGranny2Precision.Pc53, .95f, true)]
    [InlineData(SceneGranny2Precision.Pc24, 2f, true)]
    [InlineData(SceneGranny2Precision.Pc53, 2f, false)]
    [InlineData(SceneGranny2Precision.Pc24, float.MaxValue, false)]
    [InlineData(SceneGranny2Precision.Pc53, float.MaxValue, true)]
    public void ConstantNormalizationKeepsNativeAmplitude(SceneGranny2Precision precision, float value,
        bool negativeRest)
    {
        var bind = new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, 0, negativeRest ? -1 : 1), Matrix4x4.Identity);
        var source = new SceneGranny2SrtCurve(bind, null, new SceneGrannyCurve(0, 4, [0], [0, 0, 0, value]),
            null, SceneGranny2Precision.Pc53, precision, TestContext.Current.CancellationToken);
        var result = Enclose(source, 0, 1);
        AssertSamples(source, 0, 1, result);
        if (value < 1)
        {
            var captured = BitConverter.Int32BitsToSingle(negativeRest ? -1082130774 : 1065352874);
            Assert.InRange(captured, result[6].LowInclusive, result[6].HighInclusive);
            Assert.NotEqual(negativeRest ? -1f : 1f, captured);
        }

        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(0d, result[lane].First.Low, result[lane].First.High);
            Assert.InRange(0d, result[lane].Second.Low, result[lane].Second.High);
        }
    }

    /// <summary>Cancellation and ambiguous contribution signs cannot partially overwrite caller-owned Taylor lanes.</summary>
    [Fact]
    public void CancellationAndAmbiguousSignsPreserveDestination()
    {
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24);
        var destination = Enumerable.Repeat(Node.Constant(73), 17).ToArray();
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2SrtTaylor.EncloseAdmitted(source, 0, 1, 1, destination, canceled)).CancellationToken);
        Assert.Throws<NotSupportedException>(() => SceneGranny2SrtTaylor.EncloseAdmitted(source, 0, 1, 3,
            destination, TestContext.Current.CancellationToken));
        Assert.All(destination, value => Assert.Equal(73d, value.Value.Low));
        SceneGranny2SrtTaylor.EncloseAdmitted(source, 0, 1, 1, destination, TestContext.Current.CancellationToken);
        Assert.Equal(73d, destination[16].Value.Low);
    }

    /// <summary>Obtains the original domain and contribution evidence before constructing the optional smooth graph.</summary>
    /// <param name="source">The unchanged original track.</param>
    /// <param name="first">Stored source start.</param>
    /// <param name="last">Stored source end.</param>
    /// <returns>Sixteen qualified reference and runtime error nodes.</returns>
    private static Node[] Enclose(SceneGranny2SrtCurve source, float first, float last)
    {
        var token = TestContext.Current.CancellationToken;
        var original = SceneGranny2SrtBounds.EncloseDefined(source, first, last, token);
        var nodes = new Node[16];
        SceneGranny2SrtTaylor.EncloseAdmitted(source, first, last, original.RotationSigns, nodes, token);
        return nodes;
    }

    /// <summary>Checks complete independent native frames against reference ranges widened only by their charged errors.</summary>
    /// <param name="source">The unchanged native source.</param>
    /// <param name="first">First stored time.</param>
    /// <param name="last">Last stored time.</param>
    /// <param name="nodes">The already qualified full-window Taylor graph.</param>
    private static void AssertSamples(SceneGranny2SrtCurve source, float first, float last, Node[] nodes)
    {
        var token = TestContext.Current.CancellationToken;
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = (float)(first + ((double)last - first) * sample / 32);
            var actual = SceneGranny2FrameBounds.FromFrame(source.SampleFrame(seconds, token), token);
            for (var lane = 0; lane < nodes.Length; lane++)
            {
                Assert.InRange(actual.Lanes[lane].Low, nodes[lane].LowInclusive, nodes[lane].HighInclusive);
            }
        }
    }
}
