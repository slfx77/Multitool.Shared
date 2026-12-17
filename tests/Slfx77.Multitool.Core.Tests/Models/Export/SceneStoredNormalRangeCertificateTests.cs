// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks completed source normal boxes against direct raw skin samples and qualified destination playback.</summary>
public sealed class SceneStoredNormalRangeCertificateTests
{
    /// <summary>Singleton ranges retain the point contract across nonunit, subnormal and extreme stored amplitudes.</summary>
    /// <param name="amplitude">The finite nonzero original source amplitude.</param>
    [Theory]
    [InlineData(float.Epsilon)]
    [InlineData(float.MaxValue)]
    [InlineData(-3f)]
    public void SingletonRangesMatchStoredPointEvidence(float amplitude)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new Vector3(amplitude, BitConverter.Int32BitsToSingle(int.MinValue), 0);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var written = new Vector3(MathF.Sign(amplitude), 0, 0);
        var point = SceneDirectionTransportCertificate.EncloseStoredNormal(source, identity, new double[16], written,
            cancellationToken: token);
        var range = SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            [Bound.Exact(source.X), Bound.Exact(source.Y), Bound.Exact(source.Z)], identity, new double[16], written,
            cancellationToken: token);

        Assert.Equal(point.SourceDocumentLength, range.SourceDocumentLength);
        Assert.Equal(point.IdealDirectionErrorDegrees, range.IdealDirectionErrorDegrees);
        Assert.Equal(point.DestinationArithmeticErrorDegrees, range.DestinationArithmeticErrorDegrees);
        Assert.Equal(point.MaximumErrorDegrees, range.MaximumErrorDegrees);
        Assert.Equal(point.MinimumDestinationReciprocalCondition, range.MinimumDestinationReciprocalCondition);
        Assert.Equal(point.DestinationDeterminantSign, range.DestinationDeterminantSign);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(range.SourceDocumentNormal[1].Low));
        Assert.InRange(Math.Abs((double)amplitude), range.SourceDocumentLength.Low, range.SourceDocumentLength.High);
        Assert.InRange(range.MaximumErrorDegrees, 0, .01);
    }

    /// <summary>Varying singular forward maps, duplicate slots and nonunit byte sums give usable completed normal ranges.</summary>
    [Fact]
    public void VaryingRawSkinRangesEncloseDirectEvaluatorAndDestinationSamples()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] starts =
        [
            Matrix4x4.CreateScale(2, 0, 3) with { M12 = .25f, M23 = .125f },
            Matrix4x4.CreateScale(1.5f, 0, 2.5f) with { M12 = .125f, M23 = .25f }
        ];
        Matrix4x4[] stops =
        [
            Matrix4x4.CreateScale(2.25f, 0, 3.5f) with { M12 = .5f, M23 = .25f },
            Matrix4x4.CreateScale(1.75f, 0, 2.75f) with { M12 = .25f, M23 = .375f }
        ];
        int[] indices = [0, 1, 0, 1];
        byte[] weights = [173, 38, 0, 19];
        var authored = new Vector3(1, 2, 3);
        var source = new Bound[3];
        SceneGranny2SkinBounds.TransformDirection(authored, indices, weights,
            [Hull(starts[0], stops[0]), Hull(starts[1], stops[1])], source, token);
        var destination = Matrix4x4.CreateScale(-2, 3, 4);
        var written = new Vector3(-4, 1, 32);
        var errors = new double[16];
        errors[1] = 1e-5;
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source,
            SceneAffineMatrixEnvelope.FromMatrix(destination), errors, written, cancellationToken: token);

        Assert.Equal(-1, proof.DestinationDeterminantSign);
        Assert.True(proof.SourceDocumentLength.Low > 1);
        Assert.InRange(proof.MaximumErrorDegrees, .1, 90);
        var idealDestination = new Vector3(2, 1f / 3, 8);
        for (var sample = 0; sample <= 32; sample++)
        {
            Matrix4x4[] palette =
            [
                Matrix4x4.Lerp(starts[0], stops[0], sample / 32f),
                Matrix4x4.Lerp(starts[1], stops[1], sample * 7 % 33 / 32f)
            ];
            var actualSource = SceneGranny2SkinMath.TransformDirection(authored, indices, weights, palette, token);
            for (var lane = 0; lane < 3; lane++)
            {
                Assert.InRange(actualSource[lane], proof.SourceDocumentNormal[lane].Low,
                    proof.SourceDocumentNormal[lane].High);
            }

            Assert.InRange(Length(actualSource), proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
            Assert.InRange(Angle(actualSource, idealDestination), 0, proof.IdealDirectionErrorDegrees);
            var actualDestination = destination with { M12 = (sample % 9 - 4) * 2e-6f };
            Assert.InRange(Angle(actualSource, TargetNormal(actualDestination, written)), 0, proof.MaximumErrorDegrees);
        }
    }

    /// <summary>Reflected ideal output transforms every source direction while retaining the preconversion amplitude range.</summary>
    [Fact]
    public void OutputReflectionRetainsNonunitDocumentLength()
    {
        Bound[] source = [Bound.FromBounds(2, 2.25), Bound.FromBounds(3, 3.25), Bound.FromBounds(4, 4.25)];
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 4));
        var output = new SceneHierarchyOutputTransform(root, root, new double[16]);
        var written = new Vector3(-1, 1, 1);
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16], written, output,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(proof.SourceDocumentLength.Low > 5);
        Assert.InRange(proof.MaximumErrorDegrees, .1, 30);
        for (var corner = 0; corner < 8; corner++)
        {
            var stored = new Vector3(2 + (corner & 1) * .25f, 3 + ((corner >> 1) & 1) * .25f,
                4 + ((corner >> 2) & 1) * .25f);
            var converted = new Vector3(stored.X / -2, stored.Y / 3, stored.Z / 4);
            Assert.InRange(Length(stored), proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
            Assert.InRange(Angle(converted, written), 0, proof.IdealDirectionErrorDegrees);
        }
    }

    /// <summary>A box admitting the zero vector cannot certify all stored normals even when its center is nonzero.</summary>
    [Fact]
    public void ZeroInclusiveRangesCannotPublishDirectionalEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            [Bound.FromBounds(-1, 3), Bound.Exact(0), Bound.Exact(0)], identity, new double[16], Vector3.UnitX,
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0)], identity, new double[16], Vector3.UnitX,
            cancellationToken: token));
        var singular = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 0, 1));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)], singular, new double[16], Vector3.UnitX,
            cancellationToken: token));
    }

    /// <summary>Sharing a completed map must still enforce each vertex's input, threshold and current map errors.</summary>
    [Fact]
    public void ReusedMapChecksTheCurrentNormalAndErrorDomain()
    {
        var token = TestContext.Current.CancellationToken;
        var reference = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 4));
        var errors = new double[16];
        Bound[] source = [Bound.Exact(0), Bound.Exact(1), Bound.Exact(0)];
        var aligned = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, errors,
            Vector3.UnitY, cancellationToken: token);
        var opposed = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, errors,
            -Vector3.UnitY, cancellationToken: token);
        Assert.InRange(aligned.MaximumErrorDegrees, 0, .01);
        Assert.Equal(180, opposed.MaximumErrorDegrees);
        Assert.Equal(-1, aligned.DestinationDeterminantSign);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            source, reference, errors, Vector3.UnitY, minimumReciprocalCondition: aligned.MinimumDestinationReciprocalCondition,
            cancellationToken: token));

        errors[0] = 3;
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            source, reference, errors, Vector3.UnitY, cancellationToken: token));
        errors[0] = 0;
        var restored = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, errors,
            Vector3.UnitY, cancellationToken: token);
        Assert.Equal(aligned.MaximumErrorDegrees, restored.MaximumErrorDegrees);
    }

    /// <summary>Malformed source bounds and destination declarations fail before producing a range certificate.</summary>
    [Fact]
    public void InvalidRangesAndDestinationInputsRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Bound[] valid = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];
        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            null!, identity, new double[16], Vector3.UnitX, cancellationToken: token));
        for (var count = 2; count <= 4; count += 2)
        {
            Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
                new Bound[count], identity, new double[16], Vector3.UnitX, cancellationToken: token));
        }

        Bound[] malformed =
        [
            Bound.Exact(double.NaN), Bound.Exact(double.PositiveInfinity),
            Bound.Exact(Math.BitIncrement(float.MaxValue)),
            Bound.Exact(Math.BitDecrement(-(double)float.MaxValue)), Bound.Around(0, -1)
        ];
        foreach (var invalid in malformed)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SceneDirectionTransportCertificate.EncloseStoredNormalRange(
                    [invalid, Bound.Exact(0), Bound.Exact(1)], identity, new double[16], Vector3.UnitX,
                    cancellationToken: token));
        }

        Assert.Throws<ArgumentNullException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, null!, new double[16], Vector3.UnitX, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[15], Vector3.UnitX, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[16], Vector3.Zero, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            valid, identity, new double[16], Vector3.UnitX, minimumReciprocalCondition: double.NaN,
            cancellationToken: token));
    }

    /// <summary>Retained source bounds survive caller mutation and cannot be replaced through a mutable collection interface.</summary>
    [Fact]
    public void PublishedSourceRangesAreIndependentAndImmutable()
    {
        Bound[] source = [Bound.FromBounds(2, 3), Bound.Exact(0), Bound.Exact(0)];
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source,
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16], Vector3.UnitX,
            cancellationToken: TestContext.Current.CancellationToken);
        source[0] = Bound.Exact(-9);
        if (proof.SourceDocumentNormal is IList<Bound> mutableView)
        {
            Assert.Throws<NotSupportedException>(() => mutableView[0] = Bound.Exact(50));
        }

        Assert.Equal(2, proof.SourceDocumentNormal[0].Low);
        Assert.Equal(3, proof.SourceDocumentNormal[0].High);
        Assert.InRange(2d, proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
        Assert.InRange(3d, proof.SourceDocumentLength.Low, proof.SourceDocumentLength.High);
    }

    /// <summary>Cancellation prevents publication for an otherwise valid completed source range.</summary>
    [Fact]
    public void CancellationPreventsRangePublication()
    {
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            SceneDirectionTransportCertificate.EncloseStoredNormalRange(
                [Bound.FromBounds(1, 2), Bound.Exact(0), Bound.Exact(0)],
                SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), new double[16], Vector3.UnitX,
                cancellationToken: canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>Forms complete component hulls for linearly varying stored palette matrices.</summary>
    /// <param name="first">First stored palette matrix.</param>
    /// <param name="last">Last stored palette matrix.</param>
    /// <returns>An affine envelope containing every component between its endpoints.</returns>
    private static SceneAffineMatrixEnvelope Hull(Matrix4x4 first, Matrix4x4 last)
    {
        var a = SceneAffineMatrixEnvelope.FromMatrix(first).Components;
        var b = SceneAffineMatrixEnvelope.FromMatrix(last).Components;
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = Bound.FromBounds(Math.Min(a[lane].Low, b[lane].Low), Math.Max(a[lane].High, b[lane].High));
        }

        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Measures a sampled document-space amplitude without Float32 length overflow or underflow.</summary>
    /// <param name="value">A finite stored source vector.</param>
    /// <returns>The binary64 Euclidean length.</returns>
    private static double Length(Vector3 value)
    {
        return Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y + (double)value.Z * value.Z);
    }

    /// <summary>
    ///     Executes the qualified destination Float32 cofactor, reflection and normalization profile using vector
    ///     operations.
    /// </summary>
    /// <param name="map">Actual finite invertible destination map.</param>
    /// <param name="normal">Written local normal.</param>
    /// <returns>The executed destination direction.</returns>
    private static Vector3 TargetNormal(Matrix4x4 map, Vector3 normal)
    {
        float maximum = 0;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                maximum = Math.Max(maximum, Math.Abs(map[row, column]));
            }
        }

        var a = new Vector3(map.M11, map.M12, map.M13) / maximum;
        var b = new Vector3(map.M21, map.M22, map.M23) / maximum;
        var c = new Vector3(map.M31, map.M32, map.M33) / maximum;
        var x = Vector3.Cross(b, c);
        var y = Vector3.Cross(c, a);
        var z = Vector3.Cross(a, b);
        var value = (normal.X * x + normal.Y * y + normal.Z * z) * MathF.Sign(Vector3.Dot(a, x));
        value /= Math.Max(Math.Abs(value.X), Math.Max(Math.Abs(value.Y), Math.Abs(value.Z)));
        return Vector3.Normalize(value);
    }

    /// <summary>Measures sample angles without assuming that Float32 normalization produced an exact unit length.</summary>
    /// <param name="first">First finite nonzero vector.</param>
    /// <param name="last">Second finite nonzero vector.</param>
    /// <returns>The observed angle in degrees.</returns>
    private static double Angle(Vector3 first, Vector3 last)
    {
        var x = (double)first.Y * last.Z - (double)first.Z * last.Y;
        var y = (double)first.Z * last.X - (double)first.X * last.Z;
        var z = (double)first.X * last.Y - (double)first.Y * last.X;
        var dot = (double)first.X * last.X + (double)first.Y * last.Y + (double)first.Z * last.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
    }
}
