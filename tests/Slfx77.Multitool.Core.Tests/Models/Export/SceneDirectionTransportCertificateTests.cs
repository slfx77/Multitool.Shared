// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks correlated direction bounds against independent linear solves and actual Float32 cofactor playback.</summary>
public sealed class SceneDirectionTransportCertificateTests
{
    /// <summary>One animated reflected/sheared envelope covers all samples without treating their motion as conversion loss.</summary>
    [Fact]
    public void AnimatedReflectedShearPreservesNormalizedWrittenDirections()
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = SceneAffineMatrixEnvelope.FromMatrix(Shear(0)).Components.ToArray();
        lanes[0] = Bound.Around(2, .25);
        lanes[1] = Bound.Around(.1875, .0625);
        var reference = new SceneAffineMatrixEnvelope(lanes);
        var targetErrors = new double[16];
        targetErrors[0] = 4e-6;
        targetErrors[6] = 4e-6;
        var normal = new Vector3(2, 3, 1);
        var tangent = new Vector4(1, -.25f, .25f, -1);
        var writtenNormal = Vector3.Normalize(normal);
        var writtenTangent = new Vector4(Vector3.Normalize(new Vector3(tangent.X, tangent.Y, tangent.Z)), tangent.W);
        var proof = SceneDirectionTransportCertificate.Enclose(reference, new double[16], targetErrors, normal,
            tangent, writtenNormal, writtenTangent, cancellationToken: token);
        Assert.Equal(-1, proof.SourceDeterminantSign);
        Assert.Equal(-1, proof.DestinationDeterminantSign);
        Assert.InRange(proof.Normal.MaximumErrorDegrees, 0, .1);
        Assert.InRange(proof.Tangent!.MaximumErrorDegrees, 0, .1);
        Assert.InRange(proof.Bitangent!.MaximumErrorDegrees, 0, .1);
        for (var index = 0; index <= 64; index++)
        {
            var source = Shear(index / 64f);
            var destination = source with { M11 = source.M11 + 2e-6f, M23 = source.M23 - 2e-6f };
            Assert.InRange(Angle(SourceNormal(source, normal), TargetNormal(destination, writtenNormal)), 0,
                proof.Normal.MaximumErrorDegrees);
            var originalTangent = new Vector3(tangent.X, tangent.Y, tangent.Z);
            var targetTangent = new Vector3(writtenTangent.X, writtenTangent.Y, writtenTangent.Z);
            Assert.InRange(
                Angle(ForwardDouble(source, originalTangent), Vector3.TransformNormal(targetTangent, destination)),
                0, proof.Tangent.MaximumErrorDegrees);
            var sourceCross = CrossDouble(normal, originalTangent, tangent.W);
            var targetCross = Vector3.Cross(writtenNormal, targetTangent) * writtenTangent.W;
            Assert.InRange(Angle(ForwardDouble(source, sourceCross), Vector3.TransformNormal(targetCross, destination)),
                0, proof.Bitangent.MaximumErrorDegrees);
        }

        // Mutating caller buffers after the completed proof cannot alter retained evidence.
        Array.Fill(targetErrors, 1d);
        lanes[0] = Bound.Exact(0);
        Assert.InRange(proof.Normal.MaximumErrorDegrees, 0, .1);
    }

    /// <summary>Source normalization precedes a noncommuting reflected output basis, including original tangent amplitudes.</summary>
    [Fact]
    public void OutputConversionPreservesSourceDirectionStorageOrder()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Shear(.5f);
        var outputMatrix = Matrix4x4.CreateScale(.5f, -1.5f, 2) * Matrix4x4.CreateRotationZ(.25f);
        var local = SceneAffineMatrixEnvelope.FromMatrix(source);
        var outputEnvelope = SceneAffineMatrixEnvelope.FromMatrix(outputMatrix);
        var output = new SceneHierarchyOutputTransform(outputEnvelope, outputEnvelope, new double[16]);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local], SceneWorldComposition.Granny1Pc53)], output,
            token));
        var normal = new Vector3(1, 2, 3);
        var tangent = new Vector4(2, 1, -.5f, 1);
        var proof = SceneDirectionTransportCertificate.Enclose(hierarchy, normal, tangent, output,
            cancellationToken: token);
        var destination = source * outputMatrix;
        var sourceStored = SourceNormal(source, normal);
        var sourceOutput = SourceNormal(outputMatrix, sourceStored);
        Assert.InRange(Angle(sourceOutput, TargetNormal(destination, normal)), 0, proof.Normal.MaximumErrorDegrees);
        Assert.Equal(-proof.SourceDeterminantSign, proof.DestinationDeterminantSign);
        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.Enclose(hierarchy, normal,
            tangent, cancellationToken: token));
    }

    /// <summary>The actual written direction change is charged; handedness reversal cannot masquerade as normalization.</summary>
    [Fact]
    public void WrittenDirectionAndHandednessChangesAreNotDiscarded()
    {
        var token = TestContext.Current.CancellationToken;
        var reference = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var normal = Vector3.UnitZ;
        var tangent = new Vector4(1, 0, 0, 1);
        var changed = SceneDirectionTransportCertificate.Enclose(reference, new double[16], new double[16], normal,
            tangent, new Vector3(.01f, 0, 1), tangent with { W = -1 }, cancellationToken: token);
        Assert.True(changed.Normal.MaximumErrorDegrees > .1);
        Assert.Equal(180, changed.Bitangent!.MaximumErrorDegrees);
        Assert.InRange(changed.Tangent!.MaximumErrorDegrees, 0, .1);
    }

    /// <summary>Singular, uncertain and below-policy maps stay explicit; a narrow invertible window is independently admitted.</summary>
    [Fact]
    public void UnresolvedDeterminantAndConditionRequireANarrowerWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var singular = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 0, 1));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.Enclose(singular,
            new double[16], new double[16], Vector3.UnitY, cancellationToken: token));
        var uncertain = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        uncertain[0] = Bound.Around(0, 1);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.Enclose(
            new SceneAffineMatrixEnvelope(uncertain),
            new double[16], new double[16], Vector3.UnitY, cancellationToken: token));
        var conditioned = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, .001f, 1));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.Enclose(conditioned,
            new double[16], new double[16], Vector3.UnitY, minimumReciprocalCondition: .01, cancellationToken: token));
        var narrow = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.75f, 1, 1));
        Assert.InRange(SceneDirectionTransportCertificate.Enclose(narrow, new double[16], new double[16],
            Vector3.UnitY, cancellationToken: token).Normal.MaximumErrorDegrees, 0, .1);
    }

    /// <summary>All-slot map consumers retain the document/comparison split, with no invented Float32 blended-map store.</summary>
    [Fact]
    public void GeneralizedMapAndSkinConvenienceEvidenceAgree()
    {
        var token = TestContext.Current.CancellationToken;
        var map = SceneAffineMatrixEnvelope.FromMatrix(Shear(.25f));
        var sourceErrors = new double[16];
        var destinationErrors = new double[16];
        sourceErrors[5] = 1e-12;
        destinationErrors[5] = 2e-6;
        var evidence = new SceneSkinLinearMapEvidence(map, sourceErrors, map, sourceErrors, destinationErrors);
        var normal = new Vector3(2, 1, 3);
        var generic = SceneDirectionTransportCertificate.Enclose(map, sourceErrors, destinationErrors, normal,
            cancellationToken: token);
        var skin = SceneDirectionTransportCertificate.Enclose(evidence, normal, cancellationToken: token);
        Assert.Equal(generic.Normal.MaximumErrorDegrees, skin.Normal.MaximumErrorDegrees);
        Assert.Equal(generic.MinimumSourceReciprocalCondition, skin.MinimumSourceReciprocalCondition);
        Assert.True(skin.Normal.DestinationErrorDegrees > skin.Normal.SourceErrorDegrees);
    }

    /// <summary>Actual weighted-map publication preserves the common output recipe's exact interval construction.</summary>
    [Fact]
    public void PreparedSkinMapRetainsOutputReferenceProvenance()
    {
        var token = TestContext.Current.CancellationToken;
        var local = SceneAffineMatrixEnvelope.FromMatrix(Shear(.375f));
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f, .25f, .75f) *
                                                        Matrix4x4.CreateRotationZ(.125f));
        var output = new SceneHierarchyOutputTransform(root, root, new double[16]);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local])], output, token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], output, token);
        var skin = SceneSkinPositionCertificate.EncloseBox(palette, [0, 0], [.75f, .25f], [.75f, .25f],
            Vector3.Zero, Vector3.One, token);
        var proof = SceneDirectionTransportCertificate.Enclose(skin.LinearMap, new Vector3(1, 2, 3),
            output: output, cancellationToken: token);
        Assert.InRange(proof.Normal.MaximumErrorDegrees, 0, .1);
        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.Enclose(skin.LinearMap,
            Vector3.UnitY, cancellationToken: token));
    }

    /// <summary>Invalid vectors, incomplete errors, zero raw crosses and cancellation never produce partial evidence.</summary>
    [Fact]
    public void MalformedInputsAndCancellationRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var map = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.Enclose(map,
            new double[15], new double[16], Vector3.UnitZ, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.Enclose(map,
            new double[16], new double[16], Vector3.Zero, cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.Enclose(map,
            new double[16], new double[16], Vector3.UnitZ, new Vector4(0, 0, 2, 1), cancellationToken: token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneDirectionTransportCertificate.Enclose(map,
            new double[16], new double[16], Vector3.UnitZ, cancellationToken: canceled.Token));
    }

    /// <summary>
    ///     Exact completed input boxes preserve the existing vector profile, including output order and condition
    ///     evidence.
    /// </summary>
    [Fact]
    public void ExactStoredNormalBoxAgreesWithWrittenVector()
    {
        var token = TestContext.Current.CancellationToken;
        var local = SceneAffineMatrixEnvelope.FromMatrix(Shear(.5f));
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f, -1.5f, 2));
        var output = new SceneHierarchyOutputTransform(root, root, new double[16]);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local])], output, token));
        var source = new Vector3(1, 2, 3);
        var written = Vector3.Normalize(source);
        var exact = SceneDirectionTransportCertificate.Enclose(hierarchy, source, output: output,
            destinationNormal: written, cancellationToken: token);
        var stored = SceneDirectionTransportCertificate.EncloseWithStoredNormal(hierarchy, source,
            [Bound.Exact(written.X), Bound.Exact(written.Y), Bound.Exact(written.Z)], output, cancellationToken: token);
        Assert.Equal(exact.Normal.SourceErrorDegrees, stored.Normal.SourceErrorDegrees);
        Assert.Equal(exact.Normal.DestinationErrorDegrees, stored.Normal.DestinationErrorDegrees);
        Assert.Equal(exact.MinimumSourceReciprocalCondition, stored.MinimumSourceReciprocalCondition);
        Assert.Equal(exact.MinimumDestinationReciprocalCondition, stored.MinimumDestinationReciprocalCondition);
        Assert.Equal(exact.SourceDeterminantSign, stored.SourceDeterminantSign);
        Assert.Equal(exact.DestinationDeterminantSign, stored.DestinationDeterminantSign);
        Assert.Null(stored.Tangent);
        Assert.Null(stored.Bitangent);
    }

    /// <summary>Independent stored components cover corners and interior execution through reflected nonuniform output maps.</summary>
    [Fact]
    public void StoredNormalBoxCoversChangedDirectionsThroughOutput()
    {
        var token = TestContext.Current.CancellationToken;
        var map = Shear(.5f);
        var local = SceneAffineMatrixEnvelope.FromMatrix(map);
        var rootMatrix = Matrix4x4.CreateScale(.5f, -1.5f, 2) * Matrix4x4.CreateRotationZ(.25f);
        var root = SceneAffineMatrixEnvelope.FromMatrix(rootMatrix);
        var output = new SceneHierarchyOutputTransform(root, root, new double[16]);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local])], output, token));
        var source = new Vector3(1, 2, 3);
        var center = Vector3.Normalize(source);
        Bound[] stored = [Bound.Around(center.X, .002), Bound.Around(center.Y, .001), Bound.Around(center.Z, .003)];
        var proof = SceneDirectionTransportCertificate.EncloseWithStoredNormal(hierarchy, source, stored,
            output, cancellationToken: token);
        var exact = SceneDirectionTransportCertificate.Enclose(hierarchy, source, output: output,
            destinationNormal: center, cancellationToken: token);
        Assert.True(proof.Normal.MaximumErrorDegrees > exact.Normal.MaximumErrorDegrees);
        Assert.InRange(proof.Normal.MaximumErrorDegrees, 0, 30);
        var original = SourceNormal(rootMatrix, SourceNormal(map, source));
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                for (var z = -1; z <= 1; z++)
                {
                    var written = center + new Vector3(x * .0019f, y * .0009f, z * .0029f);
                    Assert.InRange(Angle(original, TargetNormal(map * rootMatrix, written)),
                        0, proof.Normal.MaximumErrorDegrees);
                }
            }
        }

        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, source, stored, cancellationToken: token));
        var retained = proof.Normal.MaximumErrorDegrees;
        stored[0] = Bound.Exact(100);
        Assert.Equal(retained, proof.Normal.MaximumErrorDegrees);
    }

    /// <summary>Nonzero endpoints cannot admit a box containing zero; zero and singular execution remain unsupported.</summary>
    [Fact]
    public void StoredNormalBoxesRefuseZeroInteriorAndSingularMaps()
    {
        var token = TestContext.Current.CancellationToken;
        var local = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local])], token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.UnitX, [Bound.Around(0, 1), Bound.Exact(0), Bound.Exact(0)], cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.UnitX, [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0)], cancellationToken: token));
        var singular = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 0, 1));
        var singularHierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, singular, 0, [singular])], token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            singularHierarchy, Vector3.UnitX, [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)],
            cancellationToken: token));
    }

    /// <summary>Malformed boxes, overflowing stored input, invalid source direction and cancellation cannot publish evidence.</summary>
    [Fact]
    public void StoredNormalBoxValidationAndCancellationRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var local = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local])], token));
        Assert.Throws<ArgumentException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.UnitX, [Bound.Exact(1), Bound.Exact(0)], cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.UnitX, [Bound.Exact(double.MaxValue), Bound.Exact(0), Bound.Exact(0)],
            cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.Zero, [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)], cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.UnitX, [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)], minimumReciprocalCondition: 1,
            cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.UnitX, [Bound.Exact(float.MaxValue), Bound.Exact(0), Bound.Exact(0)],
            cancellationToken: token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneDirectionTransportCertificate.EncloseWithStoredNormal(
            hierarchy, Vector3.UnitX, [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)],
            cancellationToken: canceled.Token));
    }

    /// <summary>Constructs finite reflected nonuniform shear with two continuously varying entries.</summary>
    private static Matrix4x4 Shear(float amount)
    {
        return Matrix4x4.Identity with
        {
            M11 = 1.75f + amount * .5f, M12 = .125f + amount * .125f,
            M22 = -1, M23 = .125f, M33 = .75f
        };
    }

    /// <summary>Independently solves A*x=n by pivoted double elimination instead of reproducing source cofactors.</summary>
    private static Vector3 SourceNormal(Matrix4x4 map, Vector3 normal)
    {
        var values = new double[3, 4];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                values[row, column] = map[row, column];
            }

            values[row, 3] = normal[row];
        }

        for (var column = 0; column < 3; column++)
        {
            var pivot = column;
            for (var row = column + 1; row < 3; row++)
            {
                if (Math.Abs(values[row, column]) > Math.Abs(values[pivot, column]))
                {
                    pivot = row;
                }
            }

            for (var entry = column; entry < 4; entry++)
            {
                (values[column, entry], values[pivot, entry]) = (values[pivot, entry], values[column, entry]);
            }

            var divisor = values[column, column];
            for (var entry = column; entry < 4; entry++)
            {
                values[column, entry] /= divisor;
            }

            for (var row = 0; row < 3; row++)
            {
                if (row == column)
                {
                    continue;
                }

                var factor = values[row, column];
                for (var entry = column; entry < 4; entry++)
                {
                    values[row, entry] -= factor * values[column, entry];
                }
            }
        }

        var length = Math.Sqrt(values[0, 3] * values[0, 3] + values[1, 3] * values[1, 3] + values[2, 3] * values[2, 3]);
        return new Vector3((float)(values[0, 3] / length), (float)(values[1, 3] / length),
            (float)(values[2, 3] / length));
    }

    /// <summary>Executes the declared binary32 cofactor/sign profile using independent vector cross products.</summary>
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

    /// <summary>Retains the source's raw double forward map and final Float32 store.</summary>
    private static Vector3 ForwardDouble(Matrix4x4 map, Vector3 value)
    {
        return ForwardDouble(map, (value.X, value.Y, value.Z));
    }

    /// <summary>Transforms a cross product whose double components have not been prematurely stored or normalized.</summary>
    private static Vector3 ForwardDouble(Matrix4x4 map, (double X, double Y, double Z) value)
    {
        return new Vector3(
            (float)(value.X * map.M11 + value.Y * map.M21 + value.Z * map.M31),
            (float)(value.X * map.M12 + value.Y * map.M22 + value.Z * map.M32),
            (float)(value.X * map.M13 + value.Y * map.M23 + value.Z * map.M33));
    }

    /// <summary>Computes the source signed raw cross in double without inventing a unit tangent frame.</summary>
    private static (double X, double Y, double Z) CrossDouble(Vector3 normal, Vector3 tangent, float sign)
    {
        return (((double)normal.Y * tangent.Z - (double)normal.Z * tangent.Y) * sign,
            ((double)normal.Z * tangent.X - (double)normal.X * tangent.Z) * sign,
            ((double)normal.X * tangent.Y - (double)normal.Y * tangent.X) * sign);
    }

    /// <summary>Measures a stable double atan2 angle without treating rounded Float32 unit lengths as exactly one.</summary>
    private static double Angle(Vector3 first, Vector3 last)
    {
        var x = (double)first.Y * last.Z - (double)first.Z * last.Y;
        var y = (double)first.Z * last.X - (double)first.X * last.Z;
        var z = (double)first.X * last.Y - (double)first.Y * last.X;
        var dot = (double)first.X * last.X + (double)first.Y * last.Y + (double)first.Z * last.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
    }
}
