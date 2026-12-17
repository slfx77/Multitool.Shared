// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks direct joint comparison after bind-space cancellation without weakening independent execution losses.</summary>
public sealed class SceneSkinBindComparisonTests
{
    private const float Delta = 1f / 1024;
    private static readonly float Tiny = 32 * float.Epsilon;
    private static readonly float NegativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
    private static readonly Vector3 Point = new(1024.25f, -255.5f, 63.75f);

    /// <summary>A moving joint's small direct difference contracts through the near-bind point before absolute bounds.</summary>
    /// <param name="converted">Whether comparison uses a signed axis permutation with nonunit output scales.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CorrelatedBindComparisonTightensOnlyCombinedDisplacement(bool converted)
    {
        var token = TestContext.Current.CancellationToken;
        var (palette, control, bind, output) = Prepare(converted);
        int[] indices = [0, 0, 0, 0];
        float[] weights = [0, 1, NegativeZero, 0];
        var proof = SceneSkinPositionCertificate.Enclose(palette, indices, weights, weights, Point, token);
        var previous = SceneSkinPositionCertificate.Enclose(control, indices, weights, weights, Point, token);
        Assert.True(proof.MaximumEuclideanDisplacement < previous.MaximumEuclideanDisplacement / 10,
            $"Direct bind bound {proof.MaximumEuclideanDisplacement:R}; unchanged generic evidence {previous.MaximumEuclideanDisplacement:R}.");
        AssertReportingUnchanged(previous, proof);
        Assert.All(proof.WeightConversionAxisErrors, static error => Assert.Equal(0, error));

        foreach (var value in new[] { 1f, 1.125f, 1.5f, 1.875f, 2f })
        {
            var sourceWorld = World(value);
            var destinationWorld = World(value + Delta) * output;
            for (var profile = 0; profile < 4; profile++)
            {
                foreach (var fused in new[] { false, true })
                {
                    // Source palette evaluation and destination palette/point evaluation are independent schedules.
                    var sourcePalette = Product(bind, sourceWorld, false, profile);
                    var source = ScenePositionDeformation.Skin(Point,
                        new SceneSkinInfluences(4, indices, weights), 0, [sourcePalette], token);
                    var destinationPalette = Product(bind, destinationWorld, fused, profile);
                    var expected = IdealOutput(source, output);
                    Check(proof, expected, Skin(Point, destinationPalette, weights, false, fused, profile));
                    Check(proof, expected, Skin(Point, destinationPalette, weights, true, fused, profile));
                }
            }
        }
    }

    /// <summary>Nonunit, changed and multiple active slots cannot use the single unchanged positive-unit premise.</summary>
    [Fact]
    public void OtherInfluenceShapesRetainTheIdenticalGenericProof()
    {
        var token = TestContext.Current.CancellationToken;
        var (palette, control, _, _) = Prepare(true);
        int[] indices = [0, 0, 0, 0];
        (float[] Source, float[] Written)[] cases =
        [
            ([.5f, 0, 0, 0], [.5f, 0, 0, 0]),
            ([-1, 0, 0, 0], [-1, 0, 0, 0]),
            ([.5f, .5f, 0, 0], [.5f, .5f, 0, 0]),
            ([1, 0, 0, 0], [MathF.BitIncrement(1), 0, 0, 0]),
            ([1, 0, 0, 0], [0, 0, 0, 0])
        ];
        foreach (var (source, written) in cases)
        {
            var proof = SceneSkinPositionCertificate.Enclose(palette, indices, source, written, Point, token);
            var previous = SceneSkinPositionCertificate.Enclose(control, indices, source, written, Point, token);
            AssertReportingUnchanged(previous, proof);
            Assert.Equal(previous.Position.MaximumAbsoluteAxisErrors, proof.Position.MaximumAbsoluteAxisErrors);
            Assert.Equal(previous.MaximumEuclideanDisplacement, proof.MaximumEuclideanDisplacement);
            if (!source.SequenceEqual(written))
            {
                Assert.Contains(proof.WeightConversionAxisErrors, static error => error > 0);
            }
        }
    }

    /// <summary>The optional correlation cannot bypass a zero-slot point overflow or canceled point evaluation.</summary>
    [Fact]
    public void OriginalInactiveSlotAndCancellationAdmissionRemainRequired()
    {
        var token = TestContext.Current.CancellationToken;
        var (palette, _, _, _) = Prepare(false);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0, 0], [1, 0], [1, 0], Point, canceled.Token));

        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(4));
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
        [
            new SceneHierarchyConversionNode(null, identity, new double[16], [identity]),
            new SceneHierarchyConversionNode(null, scale, new double[16], [scale])
        ], token);
        var large = SceneSkinPositionCertificate.Prepare(hierarchy,
            [Matrix4x4.Identity, Matrix4x4.Identity], cancellationToken: token);
        var point = new Vector3(float.MaxValue / 2, 0, 0);
        _ = SceneSkinPositionCertificate.Enclose(large, [0], [1], [1], point, token);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Enclose(large,
            [0, 1], [1, 0], [1, 0], point, token));
    }

    /// <summary>Builds truthful correlated moving-world evidence and a control changing only bind comparison authority.</summary>
    /// <param name="converted">Whether to include the exact signed linear output transform.</param>
    /// <returns>Two palettes sharing all original arrays/images/direct palette evidence, plus actual bind and output matrices.</returns>
    private static (SceneSkinPositionPalette Palette, SceneSkinPositionPalette Control, Matrix4x4 Bind, Matrix4x4 Output
        )
        Prepare(bool converted)
    {
        var outputMatrix = converted
            ? new Matrix4x4(0, .5f, 0, 0, 0, 0, -.25f, 0, 2, 0, 0, 0, 0, 0, 0, 1)
            : Matrix4x4.Identity;
        var outputEnvelope = SceneAffineMatrixEnvelope.FromMatrix(outputMatrix);
        var output = converted
            ? new SceneHierarchyOutputTransform(outputEnvelope, outputEnvelope, new double[16])
            : null;
        var reference = Range(.75, 1.75);
        var sourceRuntime = Range(1, 2);
        var destinationRuntime = ConvertEnvelope(Range(1 + Delta, 2 + Delta), output);
        var sourceErrors = new double[16];
        sourceErrors[0] = .25;
        var comparisonSource = new double[16];
        var destinationErrors = new double[16];
        var difference = new double[16];
        for (var axis = 0; axis < 3; axis++)
        {
            var scale = Math.Abs((double)outputMatrix[0, axis]);
            comparisonSource[axis] = .25 * scale;
            destinationErrors[axis] = (.25 + Delta) * scale;
            difference[axis] = Delta * scale;
        }

        var convertedReference = ConvertEnvelope(reference, output);
        var joint = new SceneHierarchyNodeError(convertedReference, comparisonSource, destinationErrors,
            reference, sourceErrors, sourceRuntime, destinationRuntime, difference);
        var genericJoint = new SceneHierarchyNodeError(convertedReference, comparisonSource, destinationErrors,
            reference, sourceErrors, sourceRuntime, destinationRuntime);
        var bind = Matrix4x4.CreateTranslation(-1024, 256, -64);
        var palette =
            SceneSkinPositionCertificate.Prepare([joint], [bind], output, TestContext.Current.CancellationToken);
        Assert.True(SceneSkinBindError.TryCreate(SceneAffineMatrixEnvelope.FromMatrix(bind), genericJoint,
            out var genericBind));
        var original = palette.Joint(0);
        var controlled = new SceneSkinPositionJoint(original.Source, original.Destination, original.SourceRuntime,
            original.DestinationRuntime, genericBind, original.RuntimeComparisonErrors?.ToArray());
        return (palette, new SceneSkinPositionPalette([controlled], output), bind, outputMatrix);
    }

    /// <summary>Creates a moving first scale lane while retaining an exact subnormal second scale.</summary>
    /// <param name="first">Inclusive lower first scale.</param>
    /// <param name="last">Inclusive upper first scale.</param>
    /// <returns>The unchanged affine shape with one bounded moving component.</returns>
    private static SceneAffineMatrixEnvelope Range(double first, double last)
    {
        var values = SceneAffineMatrixEnvelope.FromMatrix(World(1)).Components.ToArray();
        values[0] = Bound.FromBounds(first, last);
        return new SceneAffineMatrixEnvelope(values);
    }

    /// <summary>Creates an actual stored world sample within the declared interval.</summary>
    /// <param name="scale">First scale component.</param>
    /// <returns>The exact stored affine world matrix.</returns>
    private static Matrix4x4 World(float scale)
    {
        return Matrix4x4.Identity with { M11 = scale, M22 = Tiny };
    }

    /// <summary>Uses the established exact-real output order to construct the matching certificate reference.</summary>
    /// <param name="source">Document-space envelope.</param>
    /// <param name="output">Optional ideal linear transform.</param>
    /// <returns>The reference post-transform, or the unchanged document-space envelope.</returns>
    private static SceneAffineMatrixEnvelope ConvertEnvelope(SceneAffineMatrixEnvelope source,
        SceneHierarchyOutputTransform? output)
    {
        return output is null
            ? source
            : SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
                SceneHierarchyArithmetic.Nodes(source), SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform)));
    }

    /// <summary>Checks that comparison-only refinement preserves every separately reported original quantity.</summary>
    /// <param name="expected">Control retaining the old bind comparison.</param>
    /// <param name="actual">New optional comparison.</param>
    private static void AssertReportingUnchanged(SceneSkinPositionError expected, SceneSkinPositionError actual)
    {
        Assert.Equal(expected.Position.ReferencePosition, actual.Position.ReferencePosition);
        Assert.Equal(expected.Position.SourceArithmeticErrors, actual.Position.SourceArithmeticErrors);
        Assert.Equal(expected.Position.DestinationErrors, actual.Position.DestinationErrors);
        Assert.Equal(expected.WeightConversionAxisErrors, actual.WeightConversionAxisErrors);
    }

    /// <summary>Executes a complete Float32 palette multiplication with independent fusion and flushing choices.</summary>
    /// <param name="left">Stored inverse bind.</param>
    /// <param name="right">Stored world.</param>
    /// <param name="fused">Whether each accumulation is one FMA.</param>
    /// <param name="profile">DAZ/FTZ bit flags.</param>
    /// <returns>The actually rounded palette.</returns>
    private static Matrix4x4 Product(Matrix4x4 left, Matrix4x4 right, bool fused, int profile)
    {
        var result = new Matrix4x4();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        for (var lane = 0; lane < 4; lane++)
        {
            result[row, column] = Accumulate(result[row, column], left[row, lane], right[lane, column], fused, profile);
        }

        return result;
    }

    /// <summary>Runs four retained influence slots using either point blending or matrix blending.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="palette">Shared actual palette entry.</param>
    /// <param name="weights">Every original slot, including zeros.</param>
    /// <param name="grouped">Whether matrices blend first.</param>
    /// <param name="fused">Whether accumulation uses FMA.</param>
    /// <param name="profile">DAZ/FTZ flags.</param>
    /// <returns>The actual stored skin result.</returns>
    private static Vector3 Skin(Vector3 point, Matrix4x4 palette, float[] weights, bool grouped, bool fused,
        int profile)
    {
        var matrix = palette;
        if (grouped)
        {
            matrix = new Matrix4x4();
            foreach (var weight in weights)
            {
                for (var row = 0; row < 4; row++)
                for (var axis = 0; axis < 3; axis++)
                {
                    matrix[row, axis] = Accumulate(matrix[row, axis], palette[row, axis], weight, fused, profile);
                }
            }
        }

        var result = Vector3.Zero;
        for (var axis = 0; axis < 3; axis++)
        {
            var dot = 0f;
            for (var lane = 0; lane < 4; lane++)
            {
                dot = Accumulate(dot, lane < 3 ? point[lane] : 1, matrix[lane, axis], fused, profile);
            }

            if (grouped)
            {
                result[axis] = dot;
            }
            else
            {
                foreach (var weight in weights)
                {
                    result[axis] = Accumulate(result[axis], dot, weight, fused, profile);
                }
            }
        }

        return result;
    }

    /// <summary>Executes separately rounded or fused multiplication/addition with explicit subnormal behavior.</summary>
    /// <param name="sum">Previous stored accumulation.</param>
    /// <param name="left">First factor.</param>
    /// <param name="right">Second factor.</param>
    /// <param name="fused">Selects FMA instead of a stored intermediate product.</param>
    /// <param name="profile">Bit zero is DAZ; bit one is FTZ.</param>
    /// <returns>The newly stored sum.</returns>
    private static float Accumulate(float sum, float left, float right, bool fused, int profile)
    {
        var daz = (profile & 1) != 0;
        var ftz = (profile & 2) != 0;
        sum = Flush(sum, daz);
        left = Flush(left, daz);
        right = Flush(right, daz);
        if (fused)
        {
            return Flush(MathF.FusedMultiplyAdd(left, right, sum), ftz);
        }

        var product = Flush(left * right, ftz);
        return Flush(sum + Flush(product, daz), ftz);
    }

    /// <summary>Models only explicit subnormal flushing without perturbing normal or zero values.</summary>
    /// <param name="value">Stored operand or result.</param>
    /// <param name="enabled">Whether flushing applies.</param>
    /// <returns>Zero for a flushed subnormal, otherwise the unchanged value.</returns>
    private static float Flush(float value, bool enabled)
    {
        return enabled && float.IsSubnormal(value) ? 0 : value;
    }

    /// <summary>Applies the ideal linear output after the source's final Float32 point storage.</summary>
    /// <param name="source">Stored source point.</param>
    /// <param name="output">Signed power-of-two axis permutation.</param>
    /// <returns>Exact binary64 comparison coordinates for this fixture.</returns>
    private static double[] IdealOutput(Vector3 source, Matrix4x4 output)
    {
        return Enumerable.Range(0, 3).Select(axis => (double)source.X * output[0, axis] +
                                                     (double)source.Y * output[1, axis] +
                                                     (double)source.Z * output[2, axis]).ToArray();
    }

    /// <summary>Requires every independent actual coordinate difference to lie within the published combined proof.</summary>
    /// <param name="proof">Complete skin certificate.</param>
    /// <param name="source">Ideally transformed source result.</param>
    /// <param name="destination">Independently executed destination result.</param>
    private static void Check(SceneSkinPositionError proof, double[] source, Vector3 destination)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(Math.Abs(source[axis] - destination[axis]), 0,
                proof.Position.MaximumAbsoluteAxisErrors[axis]);
        }
    }
}
