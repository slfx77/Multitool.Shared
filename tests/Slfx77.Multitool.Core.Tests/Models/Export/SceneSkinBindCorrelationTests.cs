// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bind-space error correlation without replacing executed palette, point, weight, or output arithmetic.</summary>
public sealed class SceneSkinBindCorrelationTests
{
    /// <summary>A nearby bound joint has a short error lever even when the original vertex and inverse bind are large.</summary>
    [Fact]
    public void NearJointVertexAvoidsIndependentPaletteErrorAmplification()
    {
        var token = TestContext.Current.CancellationToken;
        const float center = 262144;
        var sourceWorld = Matrix4x4.Identity;
        var targetWorld = sourceWorld with { M11 = 1.001f };
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([Node(sourceWorld, targetWorld)], token);
        var bind = Matrix4x4.CreateTranslation(-center, 0, 0);
        var point = new Vector3(center + .5f, 0, 0);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, [bind], cancellationToken: token);
        var near = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], point, token);
        var identityBind =
            SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], cancellationToken: token);
        var far = SceneSkinPositionCertificate.Enclose(identityBind, [0], [1], [1], point, token);
        var naiveInherited = ((double)point.X + center) * hierarchy[0].DestinationErrors[0];
        Assert.True(naiveInherited > 500, "The fixture must expose the independent palette sensitivity.");
        Assert.True(near.MaximumEuclideanDisplacement < naiveInherited / 10,
            $"Near-joint bound {near.MaximumEuclideanDisplacement:R} versus uncorrelated inheritance {naiveInherited:R}.");
        Assert.True(near.MaximumEuclideanDisplacement < far.MaximumEuclideanDisplacement / 10);

        Matrix4x4[] sourcePalette = [bind * sourceWorld];
        Matrix4x4[] destinationPalette = [bind * targetWorld];
        var source =
            ScenePositionDeformation.Skin(point, new SceneSkinInfluences(1, [0], [1]), 0, sourcePalette, token);
        Assert.Equal(.5f, source.X);
        AssertContained(near, [source.X, source.Y, source.Z], WeightedPoints(point, destinationPalette, [0], [1]));
        AssertContained(near, [source.X, source.Y, source.Z], WeightedMatrix(point, destinationPalette, [0], [1]));
        Assert.All(near.WeightConversionAxisErrors, static value => Assert.Equal(0d, value));
    }

    /// <summary>Bind correlation preserves every signed, repeated, zero, nonunit, and changed slot across both skin groupings.</summary>
    /// <param name="convertOutput">Whether a signed linear output root executes after the destination hierarchy.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultipleInfluencesAndLinearOutputKeepActualSkinSamplesEnclosed(bool convertOutput)
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] worlds =
        [
            Matrix4x4.Identity with { M12 = .125f, M21 = .25f, M41 = 2, M42 = -1 },
            Matrix4x4.CreateScale(.5f, 1.25f, -.75f) * Matrix4x4.CreateTranslation(3, 1, -2)
        ];
        Matrix4x4[] targets =
            [worlds[0] with { M11 = 1.001f, M22 = .9995f }, worlds[1] with { M13 = .00075f, M42 = 1.03125f }];
        Matrix4x4[] binds =
        [
            Matrix4x4.CreateTranslation(-262144, 16384, -32768), Matrix4x4.CreateTranslation(-262143, 16383, -32768.5f)
        ];
        var root = convertOutput ? Matrix4x4.CreateScale(.5f, -.25f, 2) : Matrix4x4.Identity;
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var output = convertOutput ? new SceneHierarchyOutputTransform(envelope, envelope, new double[16]) : null;
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
            [Node(worlds[0], targets[0]), Node(worlds[1], targets[1])],
            output, token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, binds, output, token);
        int[] indices = [0, 1, 0, 1, 0, 1];
        float[] original = [.75f, -.125f, .5f, 0, .125f, .25f];
        float[] written = [.625f, -.0625f, .5625f, 0, .1875f, .25f];
        var savedIndices = indices.ToArray();
        var savedOriginal = original.ToArray();
        var savedWritten = written.ToArray();
        var influences = new SceneSkinInfluences(indices.Length, indices, original);
        Matrix4x4[] sourcePalette = [binds[0] * worlds[0], binds[1] * worlds[1]];
        Matrix4x4[] destinationPalette = [binds[0] * (targets[0] * root), binds[1] * (targets[1] * root)];
        var center = new Vector3(262144, -16384, 32768);
        var minimum = center - new Vector3(.5f, 1, 2);
        var maximum = center + new Vector3(.5f, 1, 2);
        var proof = SceneSkinPositionCertificate.EncloseBox(palette, indices, original, written, minimum, maximum,
            token);
        foreach (var x in new[] { minimum.X, center.X, maximum.X })
        foreach (var y in new[] { minimum.Y, center.Y, maximum.Y })
        foreach (var z in new[] { minimum.Z, center.Z, maximum.Z })
        {
            var point = new Vector3(x, y, z);
            var source = ScenePositionDeformation.Skin(point, influences, 0, sourcePalette, token);
            double[] expected = [(double)source.X * root.M11, (double)source.Y * root.M22, (double)source.Z * root.M33];
            AssertContained(proof, expected, WeightedPoints(point, destinationPalette, indices, written));
            AssertContained(proof, expected, WeightedMatrix(point, destinationPalette, indices, written));
        }

        Assert.Contains(proof.WeightConversionAxisErrors, static value => value > 0);
        Assert.Equal(savedIndices, indices);
        Assert.Equal(savedOriginal, original);
        Assert.Equal(savedWritten, written);
    }

    /// <summary>Algebraic cancellation cannot authorize overflowing palettes, invalid zero-weight slots, or canceled requests.</summary>
    [Fact]
    public void CancellationAndInvalidDomainsRetainOriginalFiniteAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var world = Matrix4x4.CreateScale(2);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([Node(world, world)], token);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Prepare(hierarchy,
            [Matrix4x4.CreateTranslation(-float.MaxValue, 0, 0)], cancellationToken: token));
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], cancellationToken: token);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0], [1], [1], new Vector3(float.MaxValue, 0, 0), token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0, 1], [1, 0], [1, 0], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0, 0], [1, 0], [1, float.NaN], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseBox(palette,
            [0], [1], [1], Vector3.One, Vector3.Zero, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Prepare(hierarchy,
            [Matrix4x4.Identity], cancellationToken: canceled.Token));
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0], [1], [1], Vector3.Zero, canceled.Token));
    }

    /// <summary>
    ///     Stored zero and signed units avoid normal product rounding without erasing carried error, flushing, or finite
    ///     admission.
    /// </summary>
    [Fact]
    public void StoredProductsRetainTheirExactnessPremisesAndOriginalFallback()
    {
        var normal = Scalar.Constant(65536);
        var minimumNormal = (double)MathF.ScaleB(1, -126);
        foreach (var sign in new[] { -1f, 1f })
        {
            var product = SceneSkinPositionArithmetic.MultiplyStoredFloat(normal, Scalar.Constant(sign));
            Assert.InRange(65536d * sign, product.LowInclusive, product.HighInclusive);
            Assert.InRange(product.Error, 0, 3 * minimumNormal);
            var original = SceneSkinPositionArithmetic.MultiplyFloat(normal, Scalar.Constant(sign));
            Assert.True(original.Error > .001);

            var inherited = new Scalar(Bound.Exact(65536), Bound.Exact(.5), Bound.Exact(-.25), .125);
            var retained = SceneSkinPositionArithmetic.MultiplyStoredFloat(Scalar.Constant(sign), inherited);
            var originalInherited = SceneSkinPositionArithmetic.MultiplyFloat(Scalar.Constant(sign), inherited);
            Assert.InRange(retained.Error, .125, .1250000001);
            Assert.InRange((65536d - .125) * sign, retained.LowInclusive, retained.HighInclusive);
            Assert.InRange((65536d + .125) * sign, retained.LowInclusive, retained.HighInclusive);
            Assert.Equal(originalInherited.First, retained.First);
            Assert.Equal(originalInherited.Second, retained.Second);

            var tiny = 32 * float.Epsilon;
            var subnormal =
                SceneSkinPositionArithmetic.MultiplyStoredFloat(Scalar.Constant(tiny), Scalar.Constant(sign));
            Assert.InRange(tiny * sign, subnormal.LowInclusive, subnormal.HighInclusive);
            Assert.InRange(0d, subnormal.LowInclusive, subnormal.HighInclusive);
            Assert.InRange(subnormal.Error, tiny, 3 * minimumNormal);
        }

        var zero = SceneSkinPositionArithmetic.MultiplyStoredFloat(normal, Scalar.Constant(0));
        Assert.InRange(0d, zero.LowInclusive, zero.HighInclusive);
        Assert.InRange(zero.Error, 0, double.Epsilon);

        var uncertainUnit = new Scalar(Bound.Exact(1), default, default, .001);
        var changed = SceneSkinPositionArithmetic.MultiplyStoredFloat(normal, uncertainUnit);
        Assert.Equal(SceneSkinPositionArithmetic.MultiplyFloat(normal, uncertainUnit), changed);
        Assert.True(changed.Error > 65);
        var moving = Scalar.Parameter(Bound.FromBounds(.5, .75), .001);
        Assert.Equal(SceneSkinPositionArithmetic.MultiplyFloat(normal, moving),
            SceneSkinPositionArithmetic.MultiplyStoredFloat(normal, moving));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionArithmetic.MultiplyStoredFloat(
            Scalar.Constant(float.MaxValue), Scalar.Constant(2)));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionArithmetic.MultiplyStoredFloat(
            Scalar.Constant(float.MaxValue), Scalar.Constant(1)));
    }

    /// <summary>Declares each actual changed affine lane independently instead of broadcasting a uniform conversion error.</summary>
    /// <param name="source">The exact original stored joint local.</param>
    /// <param name="destination">The exact changed joint local executed by the destination.</param>
    /// <returns>A root joint with a per-component conversion contract.</returns>
    private static SceneHierarchyConversionNode Node(Matrix4x4 source, Matrix4x4 destination)
    {
        var errors = new double[16];
        for (var lane = 0; lane < errors.Length; lane++)
        {
            errors[lane] = Math.Abs((double)destination[lane / 4, lane % 4] - source[lane / 4, lane % 4]);
        }

        return new SceneHierarchyConversionNode(null, SceneAffineMatrixEnvelope.FromMatrix(source), errors,
            [SceneAffineMatrixEnvelope.FromMatrix(destination)]);
    }

    /// <summary>Executes ordered Float32 point transformation, weighting, and accumulation independently of the certificate.</summary>
    /// <param name="point">The unchanged stored vertex.</param>
    /// <param name="palette">Actual stored destination palettes.</param>
    /// <param name="indices">Every original joint slot.</param>
    /// <param name="weights">Every actual written weight.</param>
    /// <returns>The destination position with no weight normalization or mesh transform.</returns>
    private static Vector3 WeightedPoints(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights)
    {
        var result = Vector3.Zero;
        for (var slot = 0; slot < indices.Length; slot++)
        for (var axis = 0; axis < 3; axis++)
        {
            var matrix = palette[indices[slot]];
            var x = point.X * matrix[0, axis];
            var y = point.Y * matrix[1, axis];
            var z = point.Z * matrix[2, axis];
            var transformed = x + y + z + matrix[3, axis];
            result[axis] += weights[slot] * transformed;
        }

        return result;
    }

    /// <summary>Executes Float32 weighted matrix accumulation before the independent destination point transformation.</summary>
    /// <param name="point">The unchanged stored vertex.</param>
    /// <param name="palette">Actual stored destination palettes.</param>
    /// <param name="indices">Every original joint slot.</param>
    /// <param name="weights">Every actual written weight.</param>
    /// <returns>The destination position under the matrix-weighted grouping.</returns>
    private static Vector3 WeightedMatrix(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights)
    {
        var matrix = new Matrix4x4();
        for (var slot = 0; slot < indices.Length; slot++)
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            matrix[row, axis] += weights[slot] * palette[indices[slot]][row, axis];
        }

        return Vector3.Transform(point, matrix);
    }

    /// <summary>Checks separate reference errors and complete displacement against actual source and destination outputs.</summary>
    /// <param name="result">The final public skin certificate.</param>
    /// <param name="source">Actual source Float32 skinning followed by ideal linear output conversion.</param>
    /// <param name="destination">An independently executed destination skin result.</param>
    private static void AssertContained(SceneSkinPositionError result, double[] source, Vector3 destination)
    {
        var proof = result.Position;
        var squared = 0d;
        for (var axis = 0; axis < 3; axis++)
        {
            var reference = proof.ReferencePosition[axis];
            Assert.InRange(source[axis], Math.BitDecrement(reference.Low - proof.SourceArithmeticErrors[axis]),
                Math.BitIncrement(reference.High + proof.SourceArithmeticErrors[axis]));
            Assert.InRange(destination[axis], Math.BitDecrement(reference.Low - proof.DestinationErrors[axis]),
                Math.BitIncrement(reference.High + proof.DestinationErrors[axis]));
            var difference = source[axis] - destination[axis];
            Assert.InRange(Math.Abs(difference), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.InRange(Math.Sqrt(squared), 0, result.MaximumEuclideanDisplacement);
    }
}
