// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks immutable per-component local evidence and its original hierarchy propagation.</summary>
public sealed class SceneHierarchyComponentErrorTests
{
    /// <summary>A local loss affects only its declared lane when no parent or helper arithmetic is executed.</summary>
    [Fact]
    public void UnaffectedRootComponentsDoNotReceiveAnotherLanesAllowance()
    {
        var original = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var destination = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(.125f, 0, 0));
        var errors = new double[16];
        errors[12] = .125;
        var node = new SceneHierarchyConversionNode(null, original, errors, [destination]);
        errors[12] = 9;
        Assert.Equal(.125, node.MaximumLocalComponentError);
        Assert.Equal(.125, node.MaximumLocalComponentErrors[12]);
        Assert.Throws<NotSupportedException>(() => ((IList<double>)node.MaximumLocalComponentErrors)[12] = 4);
        var proof = Assert.Single(
            SceneHierarchyArithmeticCertificate.Enclose([node], TestContext.Current.CancellationToken));
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(lane == 12 ? .125 : 0d, proof.DestinationErrors[lane]);
        }

        Assert.All(proof.SourceArithmeticErrors, static error => Assert.Equal(0d, error));
    }

    /// <summary>The unchanged scalar constructor still supplies one allowance to all twelve nonconstant lanes.</summary>
    [Fact]
    public void ExistingScalarContractMatchesItsExplicitLaneEquivalent()
    {
        var source = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(2, 3, 4));
        var errors = Enumerable.Range(0, 16).Select(static lane => (lane & 3) == 3 ? 0d : .125).ToArray();
        var scalar = new SceneHierarchyConversionNode(null, source, .125, [source]);
        var lanes = new SceneHierarchyConversionNode(null, source, errors, [source]);
        Assert.Equal(scalar.MaximumLocalComponentError, lanes.MaximumLocalComponentError);
        Assert.Equal(scalar.MaximumLocalComponentErrors, lanes.MaximumLocalComponentErrors);
        var token = TestContext.Current.CancellationToken;
        var a = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([scalar], token));
        var b = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([lanes], token));
        Assert.Equal(a.DestinationErrors, b.DestinationErrors);
        Assert.Equal(a.SourceArithmeticErrors, b.SourceArithmeticErrors);
    }

    /// <summary>Exact node identities and amplified translation differences remain enclosed under a non-topological parent.</summary>
    [Fact]
    public void ParentPropagationRetainsActualAmplificationWithoutUniformLanePollution()
    {
        var token = TestContext.Current.CancellationToken;
        var parent = Matrix4x4.CreateScale(1024, 2, 3) * Matrix4x4.CreateTranslation(10, 20, 30);
        var source = Matrix4x4.CreateTranslation(2, 4, 6);
        var destination = Matrix4x4.CreateTranslation(2.125f, 4, 6);
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(parent);
        var errors = new double[16];
        errors[12] = .125;
        SceneHierarchyConversionNode[] nodes =
        [
            new(1, SceneAffineMatrixEnvelope.FromMatrix(source), errors,
                [SceneAffineMatrixEnvelope.FromMatrix(destination)]),
            new(null, envelope, 0, [envelope])
        ];
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, token);
        var sourceWorld = source * parent;
        var targetWorld = destination * parent;
        Assert.Equal(128f, targetWorld.M41 - sourceWorld.M41);
        Assert.True(proof[0].DestinationErrors[12] >= 128);
        Assert.InRange(proof[0].DestinationErrors[13], 0, .001);
        Assert.InRange(proof[0].DestinationErrors[14], 0, .001);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(Math.Abs((double)sourceWorld[lane / 4, lane % 4] - targetWorld[lane / 4, lane % 4]),
                0, proof[0].SourceArithmeticErrors[lane] + proof[0].DestinationErrors[lane]);
        }

        var position = new Vector3(1, -2, 3);
        var points = SceneHierarchyPositionCertificate.Enclose(proof[0], position, cancellationToken: token);
        var actual = Vector3.Distance(Vector3.Transform(position, sourceWorld),
            Vector3.Transform(position, targetWorld));
        Assert.InRange(actual, 0, points.MaximumEuclideanDisplacement);
    }

    /// <summary>Finite copied evidence requires all sixteen lanes and exactly zero structural affine-border errors.</summary>
    [Fact]
    public void MalformedLaneContractsAreRejectedBeforePublication()
    {
        var source = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<ArgumentNullException>(() => new SceneHierarchyConversionNode(null, source,
            null!, [source]));
        foreach (var count in new[] { 15, 17 })
        {
            Assert.Throws<ArgumentException>(() =>
                new SceneHierarchyConversionNode(null, source, new double[count], [source]));
        }

        foreach (var value in new[] { -1d, double.NaN, double.PositiveInfinity })
        {
            var errors = new double[16];
            errors[0] = value;
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneHierarchyConversionNode(null, source, errors, [source]));
        }

        foreach (var border in new[] { 3, 7, 11, 15 })
        {
            var errors = new double[16];
            errors[border] = double.Epsilon;
            Assert.Throws<ArgumentException>(() => new SceneHierarchyConversionNode(null, source, errors, [source]));
        }
    }
}
