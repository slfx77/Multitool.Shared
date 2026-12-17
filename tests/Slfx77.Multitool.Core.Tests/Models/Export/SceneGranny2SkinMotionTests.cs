// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks same-time skin displacement using independent smooth palette graphs and complete endpoint phases.</summary>
public sealed class SceneGranny2SkinMotionTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly byte[] SourceUnit = [255, 0, 0, 0];
    private static readonly float[] WrittenUnit = [1, 0, 0, 0];
    private static readonly double Reciprocal = BitConverter.Int32BitsToSingle(0x3b808081);

    /// <summary>A common large linear movement cancels before taking magnitudes, leaving only arithmetic and byte conversion.</summary>
    [Fact]
    public void CommonLinearMovementContractsToArithmeticAllowance()
    {
        var original = Phases(static time => Palette(time.Multiply(Node.Constant(100)).Add(Node.Constant(5))));
        var written = Phases(static time => Palette(time.Multiply(Node.Constant(100)).Add(Node.Constant(5))));
        var motion = Create(original, written);
        var result = motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 500,
            TestContext.Current.CancellationToken);
        Assert.InRange(result, 0, .01);
        Assert.True(result > 0);
    }

    /// <summary>Matching endpoints cannot erase a quadratic source bow whose midpoint moves by one quarter unit.</summary>
    [Fact]
    public void QuadraticInteriorUsesSecondDerivativeRemainder()
    {
        var motion = Create(Phases(static time => Palette(Bow(time))), Phases(static _ => Palette(Node.Constant(0))));
        var result = motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 2,
            TestContext.Current.CancellationToken);
        Assert.InRange(result, .25, .251);
        var midpoint = SceneGranny2SkinMath.TransformPosition(Vector3.Zero, SameJoint, SourceUnit,
            [Matrix4x4.CreateTranslation(.25f, 0, 0)], TestContext.Current.CancellationToken);
        Assert.InRange(midpoint.X, 0, result);
    }

    /// <summary>Opposing quadratic paths require both derivative fields; their actual midpoint separation is one half unit.</summary>
    [Fact]
    public void OpposingSourceAndDestinationCurvatureCannotCancel()
    {
        var motion = Create(Phases(static time => Palette(Bow(time))),
            Phases(static time => Palette(Node.Constant(0).Subtract(Bow(time)))));
        var result = motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 2,
            TestContext.Current.CancellationToken);
        Assert.InRange(result, .5, .501);
    }

    /// <summary>The optional ideal output map carries the source's curvature and error into the destination comparison space.</summary>
    [Fact]
    public void IdealOutputTransformScalesSourceCurvature()
    {
        var matrix = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 1, 1));
        var output = new SceneHierarchyOutputTransform(matrix, matrix, new double[16]);
        var motion = Create(Phases(static time => Palette(Bow(time))),
            Phases(static _ => Palette(Node.Constant(0))), output);
        var result = motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 2,
            TestContext.Current.CancellationToken);
        Assert.InRange(result, .5, .501);
    }

    /// <summary>
    ///     Both extracted destination grouping profiles retain the literal first and second derivatives through error
    ///     refinements.
    /// </summary>
    [Fact]
    public void DestinationGroupingHelpersPreserveDerivatives()
    {
        var time = Node.Parameter(Bound.Exact(.375), 0);
        var square = time.Multiply(time);
        var matrices = Palette(square, square, square, square);
        float[] weights = [.5f, .25f, 0, .25f];
        var result = Enumerable.Repeat(Node.Constant(91), 7).ToArray();
        SceneGranny2SkinPosition.EncloseDestination(matrices, weights, Vector3.Zero, result,
            TestContext.Current.CancellationToken);
        foreach (var lane in new[] { 0, 3 })
        {
            Assert.InRange(.140625, result[lane].Value.Low, result[lane].Value.High);
            Assert.InRange(.75, result[lane].First.Low, result[lane].First.High);
            Assert.InRange(2d, result[lane].Second.Low, result[lane].Second.High);
            Assert.InRange(result[lane].First.High - result[lane].First.Low, 0, 1e-10);
            Assert.InRange(result[lane].Second.High - result[lane].Second.Low, 0, 1e-10);
        }

        Assert.Equal(Node.Constant(91), result[6]);
    }

    /// <summary>Original byte scaling and all mixed slots participate in the same-time residual without renormalization.</summary>
    [Fact]
    public void MixedFourSlotsUseOriginalBytesAndActualWrittenWeights()
    {
        int[] indices = [0, 1, 0, 2];
        byte[] sourceWeights = [3, 7, 0, 19];
        float[] writtenWeights = [.25f, .125f, 0, .0625f];
        var original = Phases(MixedPalette);
        var written = Phases(MixedPalette);
        var motion = Create(original, written);
        var token = TestContext.Current.CancellationToken;
        var result = motion.Refine(indices, sourceWeights, writtenWeights, Vector3.Zero, 4, token);
        // m0=1+t, m1=2t-1, m2=.5-t. Source reference is r*(3*m0+7*m1+19*m2).
        // Destination reference is .25*m0+.125*m1+.0625*m2; both residuals are linear.
        var start = Math.Abs(.15625 - 5.5 * Reciprocal);
        var stop = Math.Abs(.59375 - 3.5 * Reciprocal);
        var expected = Math.Max(start, stop);
        Assert.InRange(result, expected, expected + .0001);
        for (var sample = 0; sample <= 8; sample++)
        {
            var time = sample / 8f;
            Matrix4x4[] palette =
            [
                Matrix4x4.CreateTranslation(1 + time, 0, 0),
                Matrix4x4.CreateTranslation(2 * time - 1, 0, 0), Matrix4x4.CreateTranslation(.5f - time, 0, 0)
            ];
            var source = SceneGranny2SkinMath.TransformPosition(Vector3.Zero, indices, sourceWeights, palette, token);
            var destination = .25 * (1 + time) + .125 * (2 * time - 1) + .0625 * (.5 - time);
            Assert.InRange(Math.Abs(destination - source.X), 0, result);
        }
    }

    /// <summary>Whole-window runtime deviations remain charged even when both endpoint references and errors agree exactly.</summary>
    [Fact]
    public void FullWindowRuntimeErrorRemainsAnAbsoluteFloor()
    {
        var original = Phases(static _ => Palette(Node.Constant(0)));
        var written = Phases(static _ => Palette(Node.Constant(0)));
        original[0][12] = WithError(original[0][12], .125);
        written[0][12] = WithError(written[0][12], .25);
        var motion = Create(original, written);
        var result = motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 4,
            TestContext.Current.CancellationToken);
        Assert.InRange(result, .375, .38);
        // A tighter independently established original bound remains authoritative when optional error bounds are coarse.
        Assert.Equal(.001, motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, .001,
            TestContext.Current.CancellationToken));
    }

    /// <summary>The larger endpoint residual survives even for a perfectly linear reference difference.</summary>
    /// <param name="offset">The destination's start mismatch.</param>
    /// <param name="slope">Its signed rate over the window.</param>
    [Theory]
    [InlineData(2d, 3d)]
    [InlineData(5d, -3d)]
    public void EndpointMismatchIsNeverReplacedByZeroCurvature(double offset, double slope)
    {
        var original = Phases(static _ => Palette(Node.Constant(0)));
        var written = Phases(time => Palette(Node.Constant(offset).Add(time.Multiply(Node.Constant(slope)))));
        var motion = Create(original, written);
        var result = motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 10,
            TestContext.Current.CancellationToken);
        Assert.InRange(result, 5, 5.001);
    }

    /// <summary>Optional source or destination failures retain the completed original bound exactly.</summary>
    /// <param name="sourceFailure">
    ///     Whether the unsupported graph belongs to the native source rather than the written
    ///     destination.
    /// </param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnsupportedOptionalGraphsReturnOriginalBound(bool sourceFailure)
    {
        var original = Phases(static _ => Palette(Node.Constant(0)));
        var written = Phases(static _ => Palette(Node.Constant(0)));
        var selected = sourceFailure ? original : written;
        selected[0][12] = WithError(selected[0][12], double.PositiveInfinity);
        var motion = Create(original, written);
        Assert.Equal(.125, motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, .125,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation is propagated rather than converted to fallback, and the completed palette owner remains usable.</summary>
    [Fact]
    public void CancellationCannotPublishARefinedBound()
    {
        var motion = Create(Phases(static time => Palette(time)), Phases(static time => Palette(time)));
        double? result = null;
        var canceled = new CancellationToken(true);
        var error = Assert.Throws<OperationCanceledException>(() => result =
            motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 4, canceled));
        Assert.Equal(canceled, error.CancellationToken);
        Assert.Null(result);
        Assert.InRange(motion.Refine(SameJoint, SourceUnit, WrittenUnit, Vector3.Zero, 4,
            TestContext.Current.CancellationToken), 0, .001);
    }

    /// <summary>Creates one owner for synthetic full, start, and end graphs on the same inclusive output-time window.</summary>
    /// <param name="original">Three original palette phases.</param>
    /// <param name="written">Three written phases.</param>
    /// <param name="output">An optional ideal source comparison transform.</param>
    /// <returns>The internal motion fixture.</returns>
    private static SceneGranny2SkinMotion Create(Node[][] original, Node[][] written,
        SceneHierarchyOutputTransform? output = null)
    {
        var document = new ModelDocument("synthetic", "skin motion", [], [], []);
        var source = new SceneSourcePoseEnclosure(document, null, 0, 1, [], [], [], [], ReadOnlyMemory<int>.Empty);
        return new SceneGranny2SkinMotion(source, original, written, output);
    }

    /// <summary>Evaluates the same literal reference graph over the whole window and at its two endpoints.</summary>
    /// <param name="build">A synthetic palette graph in the common output-time parameter.</param>
    /// <returns>Full, start, and end phases.</returns>
    private static Node[][] Phases(Func<Node, Node[]> build)
    {
        return
        [
            build(Node.Parameter(Bound.FromBounds(0, 1), 0)),
            build(Node.Parameter(Bound.Exact(0), 0)),
            build(Node.Parameter(Bound.Exact(1), 0))
        ];
    }

    /// <summary>Defines the independent quadratic bow t*(1-t), with zero endpoints and midpoint value one quarter.</summary>
    /// <param name="time">The common output-time parameter.</param>
    /// <returns>The smooth reference bow.</returns>
    private static Node Bow(Node time)
    {
        return time.Multiply(Node.Constant(1).Subtract(time));
    }

    /// <summary>Creates three distinct literal translations for mixed original influence slots.</summary>
    /// <param name="time">The common output-time parameter.</param>
    /// <returns>The packed three-matrix palette.</returns>
    private static Node[] MixedPalette(Node time)
    {
        return Palette(Node.Constant(1).Add(time),
            Node.Constant(2).Multiply(time).Subtract(Node.Constant(1)), Node.Constant(.5).Subtract(time));
    }

    /// <summary>Packs affine identity bases with separately stored moving x translations.</summary>
    /// <param name="translations">The independent smooth translation references.</param>
    /// <returns>Consecutive sixteen-lane matrices.</returns>
    private static Node[] Palette(params Node[] translations)
    {
        var result = new Node[translations.Length * 16];
        for (var matrix = 0; matrix < translations.Length; matrix++)
        {
            for (var lane = 0; lane < 16; lane++)
            {
                result[matrix * 16 + lane] = Node.Constant(lane % 5 == 0 ? 1 : 0);
            }

            result[matrix * 16 + 12] = translations[matrix].StoreFloat32();
        }

        return result;
    }

    /// <summary>Changes only a synthetic runtime envelope while retaining the exact same smooth graph and derivatives.</summary>
    /// <param name="value">The original reference node.</param>
    /// <param name="error">The replacement nonnegative runtime bound.</param>
    /// <returns>The unchanged reference with independent execution error.</returns>
    private static Node WithError(Node value, double error)
    {
        return new Node(value.Value, value.First, value.Second, error);
    }
}
