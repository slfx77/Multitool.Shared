// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact ideal axis transport and bounded general-map reuse through both writers' public certificates.</summary>
public sealed class SceneSignedPermutationNormalTests
{
    private static readonly SceneAffineMatrixEnvelope Identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private static readonly Bound[] UnitX = [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)];

    /// <summary>All 48 orthogonal signed permutations preserve row-vector orientation and independent runtime evidence.</summary>
    /// <param name="permutation">One of the six axis orders; each is exercised with all eight reflection combinations.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void EverySignedPermutationTransportsTheActualStoredDirection(int permutation)
    {
        var token = TestContext.Current.CancellationToken;
        var input = new Vector3(2, -3, 5);
        var source = Box(input);
        for (var mask = 0; mask < 8; mask++)
        {
            var matrix = Matrix4x4.CreateScale((mask & 1) == 0 ? 1 : -1,
                (mask & 2) == 0 ? 1 : -1, (mask & 4) == 0 ? 1 : -1) * Permutation(permutation);
            var mapped = Box(Vector3.TransformNormal(input, matrix));
            var reference = SceneAffineMatrixEnvelope.FromMatrix(matrix);
            var first = SceneDirectionTransportCertificate.EncloseStoredNormalPair(source, mapped,
                sourceToComparison: reference, cancellationToken: token);
            var last = SceneDirectionTransportCertificate.EncloseStoredNormalPair(mapped, source,
                destinationToComparison: reference, cancellationToken: token);
            var runtime = SceneDirectionTransportCertificate.EncloseStoredNormalRange(mapped, reference,
                new double[16], source, cancellationToken: token);

            Assert.InRange(first.MaximumErrorDegrees, 0, .01);
            Assert.InRange(last.MaximumErrorDegrees, 0, .01);
            Assert.InRange(runtime.MaximumErrorDegrees, 0, .01);
            Assert.True(runtime.DestinationArithmeticErrorDegrees > 0);
            Assert.Equal(Math.Sign(matrix.GetDeterminant()), runtime.DestinationDeterminantSign);
            Assert.InRange(Math.Sqrt(38), first.SourceDocumentLength.Low, first.SourceDocumentLength.High);
            Assert.Equal(source, first.SourceDocumentNormal);
            Assert.Equal(mapped, first.DestinationObjectNormal);
        }
    }

    /// <summary>Reflected interval endpoints incur no extra widening on either pair side or the range API's ideal paths.</summary>
    [Fact]
    public void ReflectedBoxesMatchExplicitlyTransportedBoxesExactly()
    {
        var token = TestContext.Current.CancellationToken;
        Bound[] source = [Bound.FromBounds(1, 1.01), Bound.FromBounds(-2, -1.99), Bound.FromBounds(3, 3.01)];
        // This row-vector map sends (x,y,z) to (-z,x,-y), including both interval endpoints.
        var matrix = new Matrix4x4(0, 1, 0, 0, 0, 0, -1, 0, -1, 0, 0, 0, 17, -23, 45, 1);
        var reference = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        Bound[] mapped = [Bound.FromBounds(-3.01, -3), Bound.FromBounds(1, 1.01), Bound.FromBounds(1.99, 2)];
        var baseline = SceneDirectionTransportCertificate.EncloseStoredNormalPair(mapped, mapped, cancellationToken: token);
        var first = SceneDirectionTransportCertificate.EncloseStoredNormalPair(source, mapped,
            sourceToComparison: reference, cancellationToken: token);
        var last = SceneDirectionTransportCertificate.EncloseStoredNormalPair(mapped, source,
            destinationToComparison: reference, cancellationToken: token);
        var range = SceneDirectionTransportCertificate.EncloseStoredNormalRange(mapped, reference,
            new double[16], source, cancellationToken: token);
        var output = new SceneHierarchyOutputTransform(reference, reference, new double[16]);
        var converted = SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, Identity,
            new double[16], mapped, output, cancellationToken: token);

        EqualBits(baseline.MaximumErrorDegrees, first.MaximumErrorDegrees);
        EqualBits(baseline.MaximumErrorDegrees, last.MaximumErrorDegrees);
        EqualBits(baseline.MaximumErrorDegrees, range.IdealDirectionErrorDegrees);
        EqualBits(baseline.MaximumErrorDegrees, converted.IdealDirectionErrorDegrees);
        Assert.True(range.DestinationArithmeticErrorDegrees > 0);
        Assert.True(converted.DestinationArithmeticErrorDegrees > 0);
    }

    /// <summary>Nearby scale, shear and nonsingleton entries retain general inverse-transpose angular coverage.</summary>
    /// <param name="variant">Singleton scale, singleton shear, varying scale or varying shear.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NearPermutationsDoNotBecomeExactAxisMaps(int variant)
    {
        const double delta = 1d / 1024;
        var components = Identity.Components.ToArray();
        var scale = (variant & 1) == 0;
        components[scale ? 0 : 4] = variant < 2
            ? Bound.Exact(scale ? 1 + delta : delta)
            : Bound.FromBounds(scale ? 1 : 0, scale ? 1 + delta : delta);
        var reference = new SceneAffineMatrixEnvelope(components);
        Bound[] diagonal = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(0)];
        // Independent literal inverse-transpose evaluation at the nonidentity endpoint.
        var actual = scale ? Math.Atan2(1, 1 / (1 + delta)) : Math.Atan2(1 - delta, 1);
        var degrees = Math.Abs(actual - Math.PI / 4) * 180 / Math.PI;
        var token = TestContext.Current.CancellationToken;
        var first = SceneDirectionTransportCertificate.EncloseStoredNormalPair(diagonal, diagonal,
            sourceToComparison: reference, cancellationToken: token);
        var last = SceneDirectionTransportCertificate.EncloseStoredNormalPair(diagonal, diagonal,
            destinationToComparison: reference, cancellationToken: token);
        Assert.InRange(degrees, 0, first.MaximumErrorDegrees);
        Assert.InRange(degrees, 0, last.MaximumErrorDegrees);
        Assert.True(first.MaximumErrorDegrees > .01);
        Assert.True(last.MaximumErrorDegrees > .01);
    }

    /// <summary>Finite translation, even at the binary64 limit, never enters ideal normal transport.</summary>
    [Fact]
    public void ExtremeTranslationDoesNotAlterDirectionEvidence()
    {
        var components = Identity.Components.ToArray();
        components[12] = Bound.Exact(double.MaxValue);
        components[13] = Bound.Exact(-double.MaxValue);
        components[14] = Bound.FromBounds(-double.MaxValue, double.MaxValue);
        var translated = new SceneAffineMatrixEnvelope(components);
        var token = TestContext.Current.CancellationToken;
        var baseline = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, UnitX, cancellationToken: token);
        var proof = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, UnitX,
            translated, translated, token);
        EqualBits(baseline.MaximumErrorDegrees, proof.MaximumErrorDegrees);
    }

    /// <summary>Large nonpermutation linear entries still reach the general path's finite-intermediate refusal.</summary>
    [Fact]
    public void ExtremeLinearEntriesStillRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var magnitude in new[] { double.MaxValue, Math.BitDecrement(double.MaxValue) })
        {
            var components = Identity.Components.ToArray();
            components[10] = Bound.Exact(magnitude);
            var reference = new SceneAffineMatrixEnvelope(components);
            Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                UnitX, UnitX, sourceToComparison: reference, cancellationToken: token));
            Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                UnitX, UnitX, destinationToComparison: reference, cancellationToken: token));
        }
    }

    /// <summary>Missing or duplicate axes remain singular, including the otherwise valid both-zero convention.</summary>
    [Fact]
    public void SingularMapsAndUndefinedInputDirectionsRemainRejected()
    {
        var token = TestContext.Current.CancellationToken;
        Bound[] zero = [Bound.Exact(-0d), Bound.Exact(0), Bound.Exact(-0d)];
        foreach (var matrix in new[] { Matrix4x4.CreateScale(1, 1, 0),
                     new Matrix4x4(1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1) })
        {
            var reference = SceneAffineMatrixEnvelope.FromMatrix(matrix);
            Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                zero, zero, sourceToComparison: reference, cancellationToken: token));
            Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                UnitX, UnitX, destinationToComparison: reference, cancellationToken: token));
        }
        var reflection = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-1, 1, 1));
        var both = SceneDirectionTransportCertificate.EncloseStoredNormalPair(zero, zero, reflection, Identity, token);
        Assert.True(both.BothZero);
        Assert.Equal(0, both.MaximumErrorDegrees);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(both.SourceDocumentNormal[0].Low));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
            zero, UnitX, reflection, Identity, token));
    }

    /// <summary>Exact ideal transport does not bypass destination conditioning, runtime overflow or stored-input validation.</summary>
    [Fact]
    public void RuntimeAndStoredDomainGuardsRemainIndependent()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            UnitX, Identity, new double[16], UnitX, minimumReciprocalCondition: Math.BitDecrement(1), cancellationToken: token));
        Bound[] maximumFloat = [Bound.Exact(float.MaxValue), Bound.Exact(0), Bound.Exact(0)];
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            maximumFloat, Identity, new double[16], maximumFloat, cancellationToken: token));
        Bound[] maximumDouble = [Bound.Exact(double.MaxValue), Bound.Exact(0), Bound.Exact(0)];
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
            maximumDouble, UnitX, Identity, Identity, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalRange(
            UnitX, Identity, new double[16], maximumDouble, cancellationToken: token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, UnitX, Identity, Identity, canceled)).CancellationToken);
    }

    /// <summary>Repeated reflected general maps transport each new normal, including equal-valued independent owners.</summary>
    [Fact]
    public void GeneralMapReuseRetainsEachNormalAndCallerContract()
    {
        var token = TestContext.Current.CancellationToken;
        // Independent inverse-transpose direction is (-z/4,x/2,y/3).
        var matrix = new Matrix4x4(0, 2, 0, 0, 0, 0, 3, 0, -4, 0, 0, 0, 17, -23, 45, 1);
        var reference = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        Vector3[] inputs = [new(2, 0, 0), new(0, 3, 0), new(0, 0, -4), new(2, -3, 4)];
        for (var pass = 0; pass < 3; pass++)
        {
            foreach (var input in inputs)
            {
                var source = Box(input);
                var mapped = Box(new Vector3(-input.Z / 4, input.X / 2, input.Y / 3));
                var independent = new SceneAffineMatrixEnvelope(reference.Components);
                Assert.NotSame(reference, independent);
                var cold = SceneDirectionTransportCertificate.EncloseStoredNormalPair(source, mapped,
                    sourceToComparison: independent, cancellationToken: token);
                var first = SceneDirectionTransportCertificate.EncloseStoredNormalPair(source, mapped,
                    sourceToComparison: reference, cancellationToken: token);
                var last = SceneDirectionTransportCertificate.EncloseStoredNormalPair(mapped, source,
                    destinationToComparison: reference, cancellationToken: token);
                var range = SceneDirectionTransportCertificate.EncloseStoredNormalRange(mapped, reference,
                    new double[16], source, cancellationToken: token);
                EqualBits(cold.MaximumErrorDegrees, first.MaximumErrorDegrees);
                EqualBits(first.MaximumErrorDegrees, last.MaximumErrorDegrees);
                EqualBits(last.MaximumErrorDegrees, range.IdealDirectionErrorDegrees);
                Assert.InRange(range.MaximumErrorDegrees, 0, .01);
                Assert.True(range.DestinationArithmeticErrorDegrees > 0);
                Assert.Equal(-1, range.DestinationDeterminantSign);
            }
        }
    }

    /// <summary>More live owners than cache slots may collide and race without exchanging their matrix evidence.</summary>
    [Fact]
    public void ConcurrentGeneralMapOwnersRemainIndependent()
    {
        var token = TestContext.Current.CancellationToken;
        var owners = new SceneAffineMatrixEnvelope[128];
        Vector3[] inputs = [new(1, .125f, .25f), new(1, .25f, .375f), new(1, .5f, .125f)];
        var expected = new double[owners.Length * inputs.Length];
        for (var index = 0; index < owners.Length; index++)
        {
            var matrix = Matrix4x4.CreateScale(2 + index / 16f, 3 + index / 32f, -4 - index / 64f);
            owners[index] = SceneAffineMatrixEnvelope.FromMatrix(matrix);
            for (var normal = 0; normal < inputs.Length; normal++)
            {
                var independent = SceneAffineMatrixEnvelope.FromMatrix(matrix);
                expected[index * inputs.Length + normal] = SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                    Box(inputs[normal]), UnitX, sourceToComparison: independent, cancellationToken: token).MaximumErrorDegrees;
            }
        }
        Parallel.For(0, expected.Length * 2, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 4 }, iteration =>
        {
            var item = iteration % expected.Length;
            var actual = SceneDirectionTransportCertificate.EncloseStoredNormalPair(Box(inputs[item % inputs.Length]),
                UnitX, sourceToComparison: owners[item / inputs.Length], cancellationToken: token);
            EqualBits(expected[item], actual.MaximumErrorDegrees);
        });
    }

    /// <summary>Matrix failures and later per-normal overflow remain refusals, never reusable normal results.</summary>
    [Fact]
    public void GeneralMapReusePreservesRefusalAndRecovery()
    {
        var token = TestContext.Current.CancellationToken;
        var components = Identity.Components.ToArray();
        components[0] = Bound.Exact(1e145);
        components[5] = Bound.Exact(1e145);
        var large = new SceneAffineMatrixEnvelope(components);
        var singular = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 3, 0));
        components[10] = Bound.Exact(double.MaxValue);
        var overflowing = new SceneAffineMatrixEnvelope(components);
        Bound[] overflowingNormal = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(float.MaxValue)];
        for (var pass = 0; pass < 3; pass++)
        {
            Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                UnitX, UnitX, sourceToComparison: singular, cancellationToken: token));
            Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                UnitX, UnitX, sourceToComparison: overflowing, cancellationToken: token));
            // The matrix alone is finite/admissible; this normal overflows its otherwise reusable cofactor transport.
            Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseStoredNormalPair(
                overflowingNormal, UnitX, sourceToComparison: large, cancellationToken: token));
            var recovered = SceneDirectionTransportCertificate.EncloseStoredNormalPair(UnitX, UnitX,
                sourceToComparison: large, cancellationToken: token);
            Assert.InRange(recovered.MaximumErrorDegrees, 0, .01);
        }
    }

    /// <summary>Supplies each distinct axis ordering independently of the production classifier.</summary>
    private static Matrix4x4 Permutation(int index) => index switch
    {
        0 => Matrix4x4.Identity,
        1 => new(0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1),
        2 => new(0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1),
        3 => new(1, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 1),
        4 => new(0, 1, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 1),
        _ => new(0, 0, 1, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1)
    };

    /// <summary>Retains the exact three Float32 input stores without applying a transform or normalization.</summary>
    private static Bound[] Box(Vector3 value) => [Bound.Exact(value.X), Bound.Exact(value.Y), Bound.Exact(value.Z)];

    /// <summary>Compares the complete binary64 bound rather than hiding widening behind a tolerance.</summary>
    private static void EqualBits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
