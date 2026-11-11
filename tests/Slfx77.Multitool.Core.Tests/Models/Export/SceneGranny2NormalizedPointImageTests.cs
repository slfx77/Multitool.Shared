// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks raw-normalization correlation across complete native SSE point coordinates.</summary>
public sealed class SceneGranny2NormalizedPointImageTests
{
    /// <summary>The root-shaped box contracts a point near a rotation extremum beyond the existing normalized basis image.</summary>
    /// <param name="precision">Original source finalization precision.</param><param name="negate">The fixed global contribution sign.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void RootNormalizationContractsTheCompletePointAndContainsNativeSamples(SceneGranny2Precision precision, bool negate)
    {
        var token = TestContext.Current.CancellationToken;
        var raw = RootBox();
        var (plain, tagged) = Frames(raw, precision, negate);
        var center = NativeMatrix(new Quaternion(0, 0, -.6787619f, .7343584f), precision, negate);
        var point = new Vector3(center.M11, center.M21, .25f);
        var coefficients = Point(point);
        var original = Original(plain, coefficients);
        var baseline = original.ToArray();
        var result = original.ToArray();
        var evidence = Assert.IsType<SceneGranny2NormalizedRotationEvidence>(tagged.NormalizedRotationEvidence);
        Assert.True(evidence.HasSeparatedErrors);
        var legacyFrame = new SceneGranny2FrameBounds(tagged.Lanes, tagged.Components, tagged.Precision,
            tagged.RotationSigns, [], tagged.SseRotationImage!.ToArray(),
            new SceneGranny2NormalizedRotationEvidence(evidence.Raw, evidence.SseErrors));
        var legacy = original.ToArray();
        Assert.True(SceneGranny2SsePointImages.TryContract(plain, coefficients, baseline, token));
        Assert.True(SceneGranny2SsePointImages.TryContract(legacyFrame, coefficients, legacy, token));
        Assert.True(SceneGranny2SsePointImages.TryContract(tagged, coefficients, result, token));
        Assert.True(Width(result[0]) < .8 * Width(baseline[0]),
            $"Complete normalized point width {Width(result[0]):R} must improve prior point width {Width(baseline[0]):R}.");
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(result[axis].Low >= baseline[axis].Low);
            Assert.True(result[axis].High <= baseline[axis].High);
            Assert.True(result[axis].Low >= legacy[axis].Low);
            Assert.True(result[axis].High <= legacy[axis].High);
        }
        foreach (var z in Samples(raw[2]))
            foreach (var w in Samples(raw[3]))
                AssertPoint(NativeMatrix(new Quaternion(0, 0, z, w), precision, negate), point, result);
        Assert.Equal(plain.Lanes, tagged.Lanes);
        Assert.Equal(plain.SseRotationImage, tagged.SseRotationImage);
        Assert.Null(plain.NormalizedRotationEvidence);
        Assert.NotNull(tagged.NormalizedRotationEvidence);
    }

    /// <summary>A point on the raw rotation axis cancels a common radial error without erasing its off-axis effect.</summary>
    [Fact]
    public void CommonFactorResidualCancelsForAnAxialPoint()
    {
        Bound[] raw = [Bound.Exact(.5), Bound.Exact(.5), Bound.Exact(.5), Bound.Exact(.5)];
        const double factorError = 1d / 1024;
        var evidence = new SceneGranny2NormalizedRotationEvidence(raw, new double[9], factorError,
            new double[4], new double[9]);
        var token = TestContext.Current.CancellationToken;
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence,
                Point(new Vector3(.5f)), axis, [], out var radial, token));
            Assert.InRange(0, radial.Low, radial.High);
            Assert.True(radial.Magnitude() < 1e-14,
                "The common factor must cancel on the rotation axis before independent errors are charged.");
        }

        Assert.True(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence,
            Point(Vector3.UnitX), 0, [], out var offAxis, token));
        // Exact diagonal is 1 - (1+e)^2 here; the ideal normalized diagonal is zero.
        Assert.InRange(-2 * factorError - factorError * factorError, offAxis.Low, offAxis.High);
        Assert.InRange(2 * factorError - factorError * factorError, offAxis.Low, offAxis.High);
    }

    /// <summary>Independent stores and SSE execution remain bounded after radial cancellation and linear projection.</summary>
    /// <param name="negate">Global raw sign; symmetric component residuals must remain valid for both signs.</param>
    /// <param name="projected">Whether to retain a non-orthonormal stored Float32 output transform.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void IndependentResidualsSurviveRadialCancellation(bool negate, bool projected)
    {
        var sign = negate ? -1d : 1d;
        var raw = Enumerable.Repeat(Bound.Exact(sign * .5), 4).ToArray();
        const double factorError = 1d / 1024;
        var point = Point(new Vector3(.5f));
        // Actual stored output coefficients are not replaced by their nearby exact axis permutation.
        double[] projection = [1, 0, 0, 0, -1.3435885648505064e-7, 1.0000001192092896,
            0, -1.0000001192092896, -1.3435885648505064e-7];
        for (var errorCase = 0; errorCase < 3; errorCase++)
        {
            double[] componentErrors = errorCase == 1 ? new double[4] : [1d / 4096, 1d / 8192, 1d / 16384, 1d / 32768];
            var sseErrors = new double[9];
            if (errorCase != 0) sseErrors[3] = 1d / 33554432;
            var evidence = new SceneGranny2NormalizedRotationEvidence(raw, new double[9], factorError,
                componentErrors, sseErrors);
            for (var axis = 0; axis < 3; axis++)
            {
                Bound[] column = projected
                    ? [Bound.Exact(projection[axis]), Bound.Exact(projection[3 + axis]), Bound.Exact(projection[6 + axis])]
                    : [];
                Assert.True(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence, point, axis,
                    column, out var residual, TestContext.Current.CancellationToken));
                foreach (var factorSign in new[] { -1, 1 })
                for (var corner = 0; corner < 16; corner++)
                foreach (var sseSign in new[] { -1, 1 })
                {
                    var q = new double[4];
                    for (var lane = 0; lane < 4; lane++)
                        q[lane] = sign * .5 * (1 + factorSign * factorError) +
                                  ((corner & (1 << lane)) == 0 ? -1 : 1) * componentErrors[lane];
                    // Independent ordinary matrix polynomial, rather than the residual's factored expression.
                    var actual = MatrixPointCoordinate(q, axis, column);
                    var reference = projected ? .5 * (column[0].Low + column[1].Low + column[2].Low) : .5;
                    var sseLoss = .5 * sseSign * sseErrors[3] * (projected ? column[0].Low : axis == 0 ? 1 : 0);
                    Assert.InRange(actual - reference + sseLoss, residual.Low, residual.High);
                }
            }
        }
    }

    /// <summary>Missing or invalid optional separation never fabricates evidence or escapes its immutable owner.</summary>
    [Fact]
    public void SeparatedResidualEvidenceRejectsUnsupportedInputsAndOwnsItsErrors()
    {
        var raw = RootBox();
        var point = Point(Vector3.UnitX);
        var token = TestContext.Current.CancellationToken;
        var legacy = new SceneGranny2NormalizedRotationEvidence(raw, new double[9]);
        Assert.False(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(legacy, point, 0, [], out _, token));
        var components = new double[4];
        var sse = new double[9];
        sse[0] = .001;
        var evidence = new SceneGranny2NormalizedRotationEvidence(raw, new double[9], 0, components, sse);
        Assert.True(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence, point, 0, [],
            out var before, token));
        components[0] = double.NaN;
        sse[0] = double.NaN;
        raw[0] = Bound.Exact(double.NaN);
        Assert.True(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence, point, 0, [],
            out var after, token));
        Assert.Equal(before, after);
        Assert.InRange(-.001, after.Low, after.High);
        Assert.InRange(.001, after.Low, after.High);
        Assert.False(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence, [], 0, [], out _, token));
        Assert.False(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence, point, 3, [], out _, token));
        Assert.False(SceneGranny2SsePointImages.TryEncloseNormalizationResidual(evidence, point, 0,
            [Bound.Exact(double.NaN), Bound.Exact(0), Bound.Exact(0)], out _, token));
        Assert.Throws<ArgumentException>(() => new SceneGranny2NormalizedRotationEvidence(RootBox(), new double[9],
            -1, new double[4], new double[9]));
        Assert.Throws<ArgumentException>(() => new SceneGranny2NormalizedRotationEvidence(RootBox(), new double[9],
            0, components, new double[9]));
        Assert.Throws<ArgumentException>(() => new SceneGranny2NormalizedRotationEvidence(RootBox(), new double[9],
            0, new double[4], sse));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2SsePointImages.TryEncloseNormalizationResidual(
            evidence, point, 0, [], out _, new CancellationToken(true)));
    }

    /// <summary>Evaluates an ordinary quaternion matrix at the fixed axial point (.5,.5,.5) in double arithmetic.</summary>
    /// <param name="q">One quaternion, including the chosen independent residual values.</param>
    /// <param name="axis">Local output axis when no projection is supplied.</param>
    /// <param name="column">Optional exact stored output column.</param>
    /// <returns>The exact polynomial's floating evaluation, independent of the residual-bound factoring.</returns>
    private static double MatrixPointCoordinate(double[] q, int axis, Bound[] column)
    {
        var x = q[0];
        var y = q[1];
        var z = q[2];
        var w = q[3];
        double[] matrix = [1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w),
            2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w),
            2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y)];
        var result = 0d;
        for (var component = 0; component < 3; component++)
        {
            var coefficient = column.Length == 0 ? component == axis ? 1 : 0 : column[component].Low;
            result += .5 * (matrix[component] + matrix[3 + component] + matrix[6 + component]) * coefficient;
        }

        return result;
    }

    /// <summary>The native polynomial's retained nonunit amplitude remains distinct from an exact unit projection.</summary>
    /// <param name="precision">The original source policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonunitAmplitudeAndGlobalSignsRemainNative(SceneGranny2Precision precision)
    {
        Bound[] raw = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(.95f), Bound.Exact(0)];
        foreach (var negate in new[] { false, true })
        {
            var (_, tagged) = Frames(raw, precision, negate);
            var result = Original(tagged, Point(Vector3.UnitX));
            Assert.True(SceneGranny2SsePointImages.TryContract(tagged, Point(Vector3.UnitX), result, TestContext.Current.CancellationToken));
            AssertPoint(NativeMatrix(new Quaternion(0, 0, .95f, 0), precision, negate), Vector3.UnitX, result);
            Assert.True(result[0].Low > -1,
                "Replacing the original polynomial finalizer by exact normalization would produce minus one.");
        }
    }

    /// <summary>Only a complete admitted source phase transports raw point evidence; public copies, singleton time and successful-output bounds do not.</summary>
    /// <param name="precision">The unchanged source policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void DefinedSourceOwnsEvidenceAndPublicCopiesDoNot(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Curve(RootBox(), precision);
        var controls = source.Rotation!.ControlPoints.ToArray();
        var frame = SceneGranny2SrtBounds.EncloseDefined(source, .25f, .75f, token);
        Assert.NotNull(frame.NormalizedRotationEvidence);
        var copy = new SceneGranny2FrameBounds(frame.Lanes, frame.Components, frame.Precision);
        Assert.Null(copy.NormalizedRotationEvidence);
        Assert.Equal(frame.Lanes, copy.Lanes);
        Assert.Null(SceneGranny2SrtBounds.EncloseDefined(source, .5f, .5f, token).NormalizedRotationEvidence);
        Assert.Null(SceneGranny2SrtBounds.Enclose(source, .25f, .75f, token).NormalizedRotationEvidence);
        var point = new Vector3(.25f, -1, 2);
        var result = Original(frame, Point(point));
        Assert.True(SceneGranny2SsePointImages.TryContract(frame, Point(point), result, token));
        foreach (var time in new[] { .25, .5, .75 })
            AssertPoint(source.SampleFrame(time, token).ComposeWorld(Matrix4x4.Identity, token), point, result);
        Assert.Equal(controls, source.Rotation.ControlPoints);
    }

    /// <summary>Crossing either polynomial threshold or lacking a stable source sign cannot publish raw normalization evidence.</summary>
    [Fact]
    public void PolynomialBoundariesAndUnsupportedEvidenceRetainBothOutputs()
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var (threshold, first, last) in new[] { (.9f, .8f, .82f), (1.1f, 2f, 2.02f) })
        {
            // Degree-one quaternion sampling already applies q*(3-|q|²)/2. These controls cross
            // the pose-finalizer threshold after that original sampler stage, not before it.
            Bound[] controls = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.FromBounds(first, last)];
            var source = Curve(controls, SceneGranny2Precision.Pc24);
            var arithmetic = new SceneGrannyCurveArithmetic(true);
            var firstSample = SceneGranny2QuaternionSampler.Sample(source.Rotation!, 0, source.SamplingPrecision, token);
            var lastSample = SceneGranny2QuaternionSampler.Sample(source.Rotation!, 1, source.SamplingPrecision, token);
            var firstNorm = (float)arithmetic.Multiply(firstSample.W, firstSample.W);
            var lastNorm = (float)arithmetic.Multiply(lastSample.W, lastSample.W);
            Assert.True(firstNorm < threshold);
            Assert.True(lastNorm > threshold);
            Assert.Null(SceneGranny2SrtBounds.EncloseDefined(source, 0, 1, token).NormalizedRotationEvidence);
        }
        for (var failure = 0; failure < 4; failure++)
        {
            var raw = RootBox();
            var precision = SceneGranny2Precision.Pc24;
            var signs = SceneGranny2FrameBounds.KeepRotationSign;
            if (failure == 0) raw = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.FromBounds(1.2f, 1.3f)];
            if (failure == 1) signs |= SceneGranny2FrameBounds.NegateRotationSign;
            if (failure == 2) precision = (SceneGranny2Precision)(-1);
            if (failure == 3) raw[3] = Bound.Exact(double.NaN);
            var components = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
            var basis = Enumerable.Repeat(Bound.Exact(123), 9).ToArray();
            var retained = components.ToArray();
            var retainedBasis = basis.ToArray();
            Assert.False(SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(raw, precision, signs,
                components, basis, out var evidence, TestContext.Current.CancellationToken));
            Assert.Null(evidence);
            Assert.Equal(retained, components);
            Assert.Equal(retainedBasis, basis);
        }
    }

    /// <summary>Cancellation, late disjoint point lanes and x87 dispatch never publish partial point contractions.</summary>
    [Fact]
    public void CanceledDisjointAndUnsupportedPointsPreserveAllLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var (_, tagged) = Frames(RootBox(), SceneGranny2Precision.Pc24, false);
        var point = Point(new Vector3(.25f, -1, 2));
        var result = Original(tagged, point);
        var retained = result.ToArray();
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2SsePointImages.TryContract(tagged, point, result, canceled)).CancellationToken);
        Assert.Equal(retained, result);
        result[2] = Bound.Exact(1000);
        retained = result.ToArray();
        Assert.False(SceneGranny2SsePointImages.TryContract(tagged, point, result, token));
        Assert.Equal(retained, result);
        Assert.Throws<ArgumentException>(() => new SceneGranny2FrameBounds(tagged.Lanes,
            tagged.Components | SceneGranny2TransformComponents.ScaleShear, tagged.Precision, tagged.RotationSigns,
            [], tagged.SseRotationImage!.ToArray(), tagged.NormalizedRotationEvidence));
        var x87 = new SceneGranny2FrameBounds(tagged.Lanes,
            tagged.Components | SceneGranny2TransformComponents.ScaleShear, tagged.Precision);
        Assert.False(SceneGranny2SsePointImages.TryContract(x87, point, result, token));
        Assert.Equal(retained, result);
        var components = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
        var basis = Enumerable.Repeat(Bound.Exact(123), 9).ToArray();
        var retainedComponents = components.ToArray();
        var retainedBasis = basis.ToArray();
        Assert.Throws<OperationCanceledException>(() => SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(
            RootBox(), SceneGranny2Precision.Pc24, SceneGranny2FrameBounds.KeepRotationSign, components, basis, out _, canceled));
        Assert.Equal(retainedComponents, components);
        Assert.Equal(retainedBasis, basis);
    }

    /// <summary>Prepares identical admitted component and basis images with and without the new raw point evidence.</summary>
    /// <param name="raw">The complete raw box.</param><param name="precision">Original source policy.</param><param name="negate">Fixed contribution sign.</param>
    /// <returns>Two immutable frames differing only in their raw point evidence.</returns>
    private static (SceneGranny2FrameBounds Plain, SceneGranny2FrameBounds Tagged) Frames(Bound[] raw,
        SceneGranny2Precision precision, bool negate)
    {
        var arithmetic = new SceneGranny2DomainArithmetic(precision, true);
        var q = raw.Select(Domain.FromStoredRange).ToArray();
        var norm = arithmetic.Add(arithmetic.Square(q[2]), arithmetic.Square(q[1]));
        norm = arithmetic.Add(norm, arithmetic.Square(q[0]));
        norm = arithmetic.Add(norm, arithmetic.Square(q[3]));
        var stored = SceneGranny2DomainArithmetic.Store(norm);
        var residual = arithmetic.Subtract(Domain.Exact(3), stored);
        var factor = arithmetic.Multiply(arithmetic.Multiply(arithmetic.Subtract(Domain.Exact(12),
            arithmetic.Multiply(arithmetic.Square(residual), stored)), residual), Domain.Exact(.0625));
        var components = q.Select(component => SceneGranny2DomainArithmetic.Store(arithmetic.Multiply(factor,
            negate ? SceneGranny2DomainArithmetic.Negate(component) : component)).Range).ToArray();
        var basis = new Bound[9];
        var signs = negate ? SceneGranny2FrameBounds.NegateRotationSign : SceneGranny2FrameBounds.KeepRotationSign;
        Assert.True(SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(raw, precision, signs,
            components, basis, out var evidence, TestContext.Current.CancellationToken));
        Assert.NotNull(evidence);
        var lanes = new Bound[16];
        components.CopyTo(lanes, 3);
        lanes[7] = lanes[11] = lanes[15] = Bound.Exact(1);
        return (new SceneGranny2FrameBounds(lanes, SceneGranny2TransformComponents.Rotation, precision, signs, [], basis),
            new SceneGranny2FrameBounds(lanes, SceneGranny2TransformComponents.Rotation, precision, signs, [], basis, evidence));
    }

    /// <summary>Constructs a real source curve over the supplied raw endpoints.</summary>
    /// <param name="raw">The four raw component intervals.</param><param name="precision">Original source policy.</param><returns>The retained source track.</returns>
    private static SceneGranny2SrtCurve Curve(Bound[] raw, SceneGranny2Precision precision) => new(SceneGrannySrt.Identity, null,
        new SceneGrannyCurve(1, 4, [0, 1], raw.Select(static lane => (float)lane.Low).Concat(raw.Select(static lane => (float)lane.High)).ToArray()),
        null, precision, precision, TestContext.Current.CancellationToken);

    /// <summary>Runs the actual source finalizer followed by the actual stored SSE world matrix.</summary>
    /// <param name="raw">One stored raw tuple.</param><param name="precision">Original source policy.</param><param name="negate">Fixed contribution sign.</param>
    /// <returns>The native stored world matrix.</returns>
    private static Matrix4x4 NativeMatrix(Quaternion raw, SceneGranny2Precision precision, bool negate)
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = SceneGranny2PoseMath.NormalizeAccumulatedRotation(negate ? -raw : raw, precision, token);
        return SceneGranny2TransformMath.ComposeWorld(new SceneGrannySrt(Vector3.Zero, rotation, Matrix4x4.Identity),
            Matrix4x4.Identity, SceneGranny2TransformComponents.Rotation, precision, token);
    }

    /// <summary>Computes the independently admitted point image using the existing stored basis coefficients.</summary>
    /// <param name="frame">The complete frame.</param><param name="point">Three exact-real point coefficients.</param><returns>The admitted point image.</returns>
    private static Bound[] Original(SceneGranny2FrameBounds frame, Bound[] point)
    {
        var basis = new Bound[9];
        SceneGranny2TransformBounds.CopySseRotationBounds(frame, basis, TestContext.Current.CancellationToken);
        var result = new Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            result[axis] = frame.Translation[axis];
            for (var row = 0; row < 3; row++) result[axis] += point[row] * basis[row * 3 + axis];
        }
        return result;
    }

    /// <summary>Checks the exact-real point dot against an independently executed stored native matrix.</summary>
    /// <param name="matrix">Actual native world.</param><param name="point">Stored point coefficients.</param><param name="image">Complete point image.</param>
    private static void AssertPoint(Matrix4x4 matrix, Vector3 point, Bound[] image)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var actual = (double)point.X * matrix[0, axis] + (double)point.Y * matrix[1, axis] +
                (double)point.Z * matrix[2, axis] + matrix[3, axis];
            Assert.InRange(actual, image[axis].Low, image[axis].High);
        }
    }

    /// <summary>Retains the captured root shape as a complete independent raw box.</summary>
    /// <returns>Four stored component ranges.</returns>
    private static Bound[] RootBox() => [Bound.Exact(0), Bound.Exact(0), Expand(-.6787619f, 16), Expand(.7343584f, 16)];
    /// <summary>Copies three stored coefficients without adding a point operation.</summary>
    private static Bound[] Point(Vector3 point) => [Bound.Exact(point.X), Bound.Exact(point.Y), Bound.Exact(point.Z)];
    /// <summary>Returns the two stored endpoints and a stored midpoint.</summary>
    private static float[] Samples(Bound value) => [(float)value.Low, (float)value.Center(), (float)value.High];
    /// <summary>Measures one completed image's width.</summary>
    private static double Width(Bound value) => value.High - value.Low;
    /// <summary>Expands a stored value by a bounded number of adjacent Float32 values.</summary>
    private static Bound Expand(float value, int count)
    {
        var low = value;
        var high = value;
        for (var index = 0; index < count; index++)
        {
            low = MathF.BitDecrement(low);
            high = MathF.BitIncrement(high);
        }
        return Bound.FromBounds(low, high);
    }
}
