// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks correlated normalization bounds without changing the qualified reference, derivatives or source
///     controls.
/// </summary>
public sealed class SceneGranny1SrtNormalizationTests
{
    /// <summary>Both native reduction orders preserve every original reference and derivative endpoint exactly.</summary>
    /// <param name="composed">Whether the stage uses the composed WZYX reduction rather than XYZW.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RefinedBoundRetainsOriginalReferenceAndDerivatives(bool composed)
    {
        var parameter = Node.Parameter(Node.Enclose(.24, .26), .0001);
        Node[] original =
        [
            parameter, parameter.Multiply(parameter), parameter.Multiply(Node.Constant(-.5)),
            parameter.Add(Node.Constant(.7))
        ];
        var expected = OriginalGraph(original, composed);
        var actual = original.ToArray();
        if (composed)
        {
            SceneGranny1SrtCertificateNormalization.ApplyComposed(actual);
        }
        else
        {
            SceneGranny1SrtCertificateNormalization.Apply(actual);
        }

        var tightened = false;
        for (var lane = 0; lane < 4; lane++)
        {
            SameInterval(expected[lane].Value, actual[lane].Value);
            SameInterval(expected[lane].First, actual[lane].First);
            SameInterval(expected[lane].Second, actual[lane].Second);
            Assert.InRange(actual[lane].Error, 0, expected[lane].Error);
            tightened |= actual[lane].Error < expected[lane].Error;
        }

        Assert.True(tightened);
        Assert.Contains(actual, static lane => lane.First.Magnitude() > 0);
        Assert.Contains(actual, static lane => lane.Second.Magnitude() > 0);
    }

    /// <summary>Actual qualified Float32 normalization remains enclosed for mixed signs and independently perturbed inputs.</summary>
    [Fact]
    public void RefinedBoundContainsActualNativeScheduleForInputPerturbations()
    {
        float[] reference = [.25f, -.125f, .375f, .875f];
        double[] error = [.0001, .0002, .0003, .0004];
        var proof = reference.Select((value, lane) =>
            new Node(Bound.Exact(value), Bound.Exact(0), Bound.Exact(0), error[lane])).ToArray();
        SceneGranny1SrtCertificateNormalization.Apply(proof);
        for (var corner = 0; corner < 16; corner++)
        {
            var value = new float[4];
            for (var lane = 0; lane < 4; lane++)
            {
                value[lane] = (float)(reference[lane] + (((corner >> lane) & 1) == 0 ? -.75 : .75) * error[lane]);
                Assert.InRange(Math.Abs((double)value[lane] - reference[lane]), 0, error[lane]);
            }

            var actual =
                SceneGrannySrtMath.NormalizeCurveRotation(new Quaternion(value[0], value[1], value[2], value[3]));
            double[] lanes = [actual.X, actual.Y, actual.Z, actual.W];
            for (var lane = 0; lane < 4; lane++)
            {
                Assert.InRange(lanes[lane], proof[lane].LowInclusive, proof[lane].HighInclusive);
                var outsideReference = Math.Max(0,
                    Math.Max(proof[lane].Value.Low - lanes[lane], lanes[lane] - proof[lane].Value.High));
                Assert.InRange(outsideReference, 0, proof[lane].Error);
            }
        }
    }

    /// <summary>The unchanged hierarchy parent's actual full SRT samples stay inside the refined point certificates.</summary>
    [Fact]
    public void OriginalHierarchyParentKeepsRawControlsAndContainsActualSamples()
    {
        var token = TestContext.Current.CancellationToken;
        var source = OriginalHierarchyParent(token);
        var controls = source.Rotation!.ControlPoints.ToArray();
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = sample / 32f;
            var proof = SceneGranny1SrtCertificate.Enclose(source, seconds, seconds, token);
            var actual = Components(source.Sample(seconds, token));
            for (var lane = 0; lane < 16; lane++)
            {
                var component = proof.Components[lane];
                Assert.InRange(actual[lane], component.RuntimeValue.Low, component.RuntimeValue.High);
                var outsideReference = Math.Max(0,
                    Math.Max(component.Value.Low - actual[lane], actual[lane] - component.Value.High));
                Assert.InRange(outsideReference, 0, component.MaximumRuntimeError);
            }
        }

        Assert.Equal(controls, source.Rotation.ControlPoints);
        Assert.Equal(1.1f, source.Rotation.ControlPoints[3]);
        Assert.Equal(.9f, source.Rotation.ControlPoints[7]);
    }

    /// <summary>
    ///     The original native hierarchy fixture must lower under the existing budget without altered controls or a wider
    ///     tolerance.
    /// </summary>
    [Fact]
    public void OriginalHierarchyParentMeetsUnchangedConversionBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var source = OriginalHierarchyParent(token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 1, token);
        Assert.Same(source, result.Source);
        Assert.Equal(0, result.Times[0]);
        Assert.Equal(1, result.Times[^1]);
        Assert.InRange(result.MaximumNormalizedComponentError, 0, 1e-6);
        for (var sample = 0; sample <= 64; sample++)
        {
            var seconds = sample / 64d;
            var actual = Components(source.Sample(seconds, token));
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(Math.Abs(Evaluate(result, seconds, lane) - actual[lane]), 0,
                    result.MaximumAbsoluteComponentError);
            }
        }
    }

    /// <summary>The independent GLB destination fixture receives the same source proof over its complete original interval.</summary>
    [Fact]
    public void OriginalGlbDestinationSourceMeetsUnchangedConversionBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 2, 3]),
            new SceneGrannyCurve(1, 4, [0, 1], [.05f, .02f, 0, .95f, .06f, .03f, .01f, .98f]),
            [
                new SceneGrannyCurve(1, 3, [0, 1], [2, .125f, 0, 2, .2f, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 3, 0, 0, 3, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 0, -1, 0, 0, -1])
            ], token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 1, token);
        Assert.Same(source, result.Source);
        Assert.InRange(result.MaximumNormalizedComponentError, 0, 1e-6);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = sample / 32d;
            var actual = Components(source.Sample(seconds, token));
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(Math.Abs(Evaluate(result, seconds, lane) - actual[lane]), 0,
                    result.MaximumAbsoluteComponentError);
            }
        }
    }

    /// <summary>A shared perturbation's opposite paths cancel without erasing the final native subtraction's rounding charge.</summary>
    [Fact]
    public void CorrelatedTracePreservesReferenceAndDerivativesAndRetainsFinalRounding()
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[8];
        Span<Bound> adjoints = stackalloc Bound[8];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var source = trace.Source(Node.Parameter(Node.Enclose(.25, .5), .0001));
        var squared = trace.Product(source, source, Multiply(source.Taylor, source.Taylor));
        var difference = trace.Sum(squared, squared, Subtract(squared.Taylor, squared.Taylor), true);
        var refined = trace.Refine(difference, adjoints);
        SameInterval(difference.Taylor.Value, refined.Value);
        SameInterval(difference.Taylor.First, refined.First);
        SameInterval(difference.Taylor.Second, refined.Second);
        Assert.InRange(refined.Error, double.Epsilon, difference.Taylor.Error / 1000);
        Assert.InRange(0d, refined.LowInclusive, refined.HighInclusive);
    }

    /// <summary>An exhausted optional trace retains the original complete scalar certificate exactly.</summary>
    [Fact]
    public void BoundedTraceExhaustionCannotWeakenOrRefuseTheOriginalProof()
    {
        var trace = new SceneGranny1SrtCertificateTrace([]);
        var source = trace.Source(Node.Parameter(Node.Enclose(.25, .5), .0001));
        var squared = trace.Product(source, source, Multiply(source.Taylor, source.Taylor));
        var refined = trace.Refine(squared, []);
        SameInterval(squared.Taylor.Value, refined.Value);
        SameInterval(squared.Taylor.First, refined.First);
        SameInterval(squared.Taylor.Second, refined.Second);
        Assert.Equal(squared.Taylor.Error, refined.Error);
    }

    /// <summary>
    ///     The complete unchanged parent graph retains every scalar reference and derivative enclosure over points and
    ///     intervals.
    /// </summary>
    [Fact]
    public void FullSourceTraceRetainsScalarReferenceAndDerivativeEnclosures()
    {
        var token = TestContext.Current.CancellationToken;
        var source = OriginalHierarchyParent(token);
        Span<Node> original = stackalloc Node[16];
        Span<Node> refined = stackalloc Node[16];
        (float Start, float Stop)[] windows = [(0, 0), (.25f, .75f), (1, 1)];
        var tightened = false;
        foreach (var window in windows)
        {
            SceneGranny1SrtCertificateMath.EncloseScalar(source, window.Start, window.Stop, original, token);
            SceneGranny1SrtCertificateMath.Enclose(source, window.Start, window.Stop, refined, token);
            for (var lane = 0; lane < 16; lane++)
            {
                SameInterval(original[lane].Value, refined[lane].Value);
                SameInterval(original[lane].First, refined[lane].First);
                SameInterval(original[lane].Second, refined[lane].Second);
                Assert.InRange(refined[lane].Error, 0, original[lane].Error);
                tightened |= refined[lane].Error < original[lane].Error;
            }

            for (var sample = 0; sample <= 8; sample++)
            {
                var seconds = window.Start + ((double)window.Stop - window.Start) * sample / 8;
                var actual = Components(source.Sample(seconds, token));
                for (var lane = 0; lane < 16; lane++)
                {
                    Assert.InRange(actual[lane], refined[lane].LowInclusive, refined[lane].HighInclusive);
                }
            }
        }

        Assert.True(tightened);
    }

    /// <summary>Exact endpoints do not acquire a fictitious time-store error, including signed and extreme Float32 times.</summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(-1f)]
    [InlineData(float.Epsilon)]
    [InlineData(float.MaxValue)]
    public void SingletonTimeStoresExactlyWithoutChangingReferenceOrDerivatives(float seconds)
    {
        var original = Store(Node.Parameter(Node.Enclose(seconds, seconds), 0));
        var actual = SceneGranny1SrtCertificateTime.Enclose(seconds, seconds);
        SameInterval(original.Value, actual.Value);
        SameInterval(original.First, actual.First);
        SameInterval(original.Second, actual.Second);
        Assert.Equal(0, actual.Error);
    }

    /// <summary>
    ///     Closed intervals retain the full quantization error at real interior times without importing an outside
    ///     binade.
    /// </summary>
    [Theory]
    [InlineData(0f, 1f, -25)]
    [InlineData(-1f, 0f, -25)]
    [InlineData(-2f, -1f, -24)]
    [InlineData(1f, 2f, -24)]
    [InlineData(-float.Epsilon, float.Epsilon, -150)]
    public void ContinuousTimeIncludesInteriorHalfUlpAndPreservesOriginalReference(float start, float stop,
        int radiusPower)
    {
        var original = Store(Node.Parameter(Node.Enclose(start, stop), 0));
        var actual = SceneGranny1SrtCertificateTime.Enclose(start, stop);
        SameInterval(original.Value, actual.Value);
        SameInterval(original.First, actual.First);
        SameInterval(original.Second, actual.Second);
        Assert.Equal(Math.ScaleB(1, radiusPower), actual.Error);
        double[] times =
        [
            start, stop,
            ((double)start + MathF.BitIncrement(start)) * .5,
            ((double)MathF.BitDecrement(stop) + stop) * .5,
            start + ((double)stop - start) * .3141592653589793
        ];
        foreach (var seconds in times)
        {
            Assert.InRange(seconds, start, stop);
            Assert.InRange(Math.Abs((float)seconds - seconds), 0, actual.Error);
        }
    }

    /// <summary>
    ///     Reproduces the original operation graph solely to protect reference and derivative invariance during error
    ///     refinement.
    /// </summary>
    /// <param name="source">The original nodes with nontrivial derivative and incoming error data.</param>
    /// <param name="composed">Selects the original reversed reduction used after quaternion composition.</param>
    /// <returns>The original four stored node outputs, before the new bound intersection.</returns>
    private static Node[] OriginalGraph(ReadOnlySpan<Node> source, bool composed)
    {
        Node sum;
        if (composed)
        {
            sum = Add(Add(Add(Multiply(source[3], source[3]), Multiply(source[2], source[2])),
                Multiply(source[1], source[1])), Multiply(source[0], source[0]));
        }
        else
        {
            sum = Add(Add(Add(Multiply(source[0], source[0]), Multiply(source[1], source[1])),
                Multiply(source[2], source[2])), Multiply(source[3], source[3]));
        }

        var factor = Multiply(Subtract(Node.Constant(3), sum), Node.Constant(.5));
        var result = new Node[4];
        for (var lane = 0; lane < 4; lane++)
        {
            result[lane] = Store(Multiply(source[lane], factor));
        }

        return result;
    }

    /// <summary>Requires exact enclosure preservation rather than comparing only central values or sampled derivatives.</summary>
    /// <param name="expected">The original operation graph's interval.</param>
    /// <param name="actual">The refined graph's unchanged interval.</param>
    private static void SameInterval(Bound expected, Bound actual)
    {
        Assert.Equal(expected.Low, actual.Low);
        Assert.Equal(expected.High, actual.High);
    }

    /// <summary>Retains the exact parent source from the actual Blender hierarchy integration fixture.</summary>
    /// <param name="token">Cancels ordinary immutable source preparation.</param>
    /// <returns>The original nonunit rotation, translation and asymmetric scale/shear source.</returns>
    private static SceneGranny1SrtCurve OriginalHierarchyParent(CancellationToken token)
    {
        return new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 2, -1, 4]),
            new SceneGrannyCurve(1, 4, [0, 1], [0, .1f, .2f, 1.1f, .2f, .1f, .3f, .9f]),
            [
                new SceneGrannyCurve(1, 3, [0, 1], [1, .125f, 0, 1.25f, .25f, 0]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 1, .25f, 0, .75f, .125f]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 1, 0, 0, 1])
            ], token);
    }

    /// <summary>Evaluates emitted scalar keys independently using their retained LINEAR or STEP policy.</summary>
    /// <param name="result">The complete derived source-window result.</param>
    /// <param name="seconds">An in-window source time.</param>
    /// <param name="lane">The row-major matrix component.</param>
    /// <returns>The independently interpolated scalar, without assuming destination-runtime arithmetic.</returns>
    private static double Evaluate(SceneGranny1SrtComponentConversionResult result, double seconds, int lane)
    {
        for (var key = 1; key < result.Times.Count; key++)
        {
            if (seconds >= result.Times[key])
            {
                continue;
            }

            var first = result.Values[(key - 1) * 16 + lane];
            if (result.Segments[key - 1].Interpolation == SceneInterpolation.Step)
            {
                return first;
            }

            var amount = (seconds - result.Times[key - 1]) / ((double)result.Times[key] - result.Times[key - 1]);
            return (1 - amount) * first + amount * result.Values[key * 16 + lane];
        }

        return result.Values[(result.Times.Count - 1) * 16 + lane];
    }

    /// <summary>Reads the actual qualified source's full affine output without quaternion decomposition.</summary>
    /// <param name="matrix">A matrix from the unchanged runtime source sampler.</param>
    /// <returns>Sixteen original row-major components.</returns>
    private static double[] Components(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24, matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
