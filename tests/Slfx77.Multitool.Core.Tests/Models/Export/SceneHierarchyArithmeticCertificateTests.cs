// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks hierarchy error propagation against independent arithmetic and actual qualified parent composition.</summary>
public sealed class SceneHierarchyArithmeticCertificateTests
{
    /// <summary>
    ///     Deep sheared affine chains enclose independent decimal products, actual native source stores and target matrix
    ///     arithmetic.
    /// </summary>
    [Fact]
    public void DeepHierarchyEnclosesIndependentReferenceAndBothRuntimeProfiles()
    {
        const int count = 48;
        var token = TestContext.Current.CancellationToken;
        var nodes = new SceneHierarchyConversionNode[count];
        var sourceWorlds = new Matrix4x4[count];
        var targetWorlds = new Matrix4x4[count];
        var references = new decimal[count][];
        for (var index = 0; index < count; index++)
        {
            var local = new Matrix4x4(
                1.03125f, .0625f, -.03125f, 0,
                -.0625f, .96875f, .015625f, 0,
                .03125f, -.015625f, 1, 0,
                index % 2 == 0 ? .125f : -.25f, .5f, -.125f, 1);
            var envelope = SceneAffineMatrixEnvelope.FromMatrix(local);
            nodes[index] = new SceneHierarchyConversionNode(index == 0 ? null : index - 1, envelope, 0,
                [envelope], SceneWorldComposition.Granny1Pc53);
            sourceWorlds[index] = index == 0 ? local : SceneGrannySrtMath.ComposeWorld(local, sourceWorlds[index - 1]);
            targetWorlds[index] = index == 0 ? local : local * targetWorlds[index - 1];
            var independentLocal = Components(local).Select(static value => (decimal)value).ToArray();
            references[index] =
                index == 0 ? independentLocal : MultiplyDecimal(independentLocal, references[index - 1]);
        }

        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, token);
        Assert.Equal(count, proof.Count);
        Assert.All(proof[0].SourceArithmeticErrors, error => Assert.Equal(0d, error));
        Assert.All(proof[0].DestinationErrors, error => Assert.Equal(0d, error));
        for (var node = 0; node < count; node++)
        {
            var source = Components(sourceWorlds[node]);
            var target = Components(targetWorlds[node]);
            for (var lane = 0; lane < 16; lane++)
            {
                var reference = proof[node].ReferenceWorld.Components[lane];
                Assert.InRange((double)references[node][lane], reference.Low, reference.High);
                AssertContained(source[lane], reference, proof[node].SourceArithmeticErrors[lane]);
                AssertContained(target[lane], reference, proof[node].DestinationErrors[lane]);
                Assert.InRange(Math.Abs((double)source[lane] - target[lane]), 0,
                    proof[node].MaximumAbsoluteComponentError);
            }
        }

        Assert.True(proof[^1].MaximumAbsoluteComponentError > proof[1].MaximumAbsoluteComponentError);
    }

    /// <summary>A small local translation loss is amplified by the parent's scale instead of remaining a local-only bound.</summary>
    [Fact]
    public void ParentScaleAmplifiesDeclaredLocalError()
    {
        var parent = Matrix4x4.CreateScale(1024, 1, 1);
        var sourceLocal = Matrix4x4.CreateTranslation(2, 0, 0);
        var targetLocal = Matrix4x4.CreateTranslation(2.125f, 0, 0);
        var parentEnvelope = SceneAffineMatrixEnvelope.FromMatrix(parent);
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, parentEnvelope, 0, [parentEnvelope]),
            new(0, SceneAffineMatrixEnvelope.FromMatrix(sourceLocal), .125,
                [SceneAffineMatrixEnvelope.FromMatrix(targetLocal)], SceneWorldComposition.Granny1Pc53)
        ];
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, TestContext.Current.CancellationToken);
        var source = SceneGrannySrtMath.ComposeWorld(sourceLocal, parent);
        var target = targetLocal * parent;
        Assert.Equal(128f, target.M41 - source.M41);
        Assert.True(proof[1].DestinationErrors[12] >= 128);
        Assert.True(proof[1].MaximumAbsoluteComponentError >= 128);
        AssertContained(target.M41, proof[1].ReferenceWorld.Components[12], proof[1].DestinationErrors[12]);
    }

    /// <summary>
    ///     Extra target factors can lose a small translation through large cancellation even with exact local
    ///     reconstruction.
    /// </summary>
    [Fact]
    public void RootFactorChainChargesIntermediateCancellation()
    {
        var first = Matrix4x4.CreateTranslation(100_000_000, 0, 0);
        var second = Matrix4x4.CreateTranslation(.25f, 0, 0);
        var third = Matrix4x4.CreateTranslation(-100_000_000, 0, 0);
        var sourceLocal = Matrix4x4.CreateTranslation(.25f, 0, 0);
        var node = new SceneHierarchyConversionNode(null, SceneAffineMatrixEnvelope.FromMatrix(sourceLocal), 0,
        [
            SceneAffineMatrixEnvelope.FromMatrix(first), SceneAffineMatrixEnvelope.FromMatrix(second),
            SceneAffineMatrixEnvelope.FromMatrix(third)
        ], SceneWorldComposition.Granny1Pc53);
        var proof = Assert.Single(
            SceneHierarchyArithmeticCertificate.Enclose([node], TestContext.Current.CancellationToken));
        var actualTarget = first * second * third;
        Assert.Equal(0f, actualTarget.M41);
        Assert.All(proof.SourceArithmeticErrors, error => Assert.Equal(0d, error));
        Assert.InRange(.25, proof.ReferenceWorld.Components[12].Low, proof.ReferenceWorld.Components[12].High);
        Assert.True(proof.DestinationErrors[12] >= .25);
        Assert.True(proof.MaximumAbsoluteComponentError >= .25);
        AssertContained(actualTarget.M41, proof.ReferenceWorld.Components[12], proof.DestinationErrors[12]);
    }

    /// <summary>
    ///     Noncommuting child-to-parent factors must retain their declared order before the separate parent
    ///     multiplication.
    /// </summary>
    [Fact]
    public void DestinationFactorOrderIsChildToParent()
    {
        var scale = Matrix4x4.CreateScale(2, 3, 4);
        var translation = Matrix4x4.CreateTranslation(5, 6, 7);
        var parent = Matrix4x4.CreateTranslation(11, 13, 17);
        var sourceLocal = scale * translation;
        var parentEnvelope = SceneAffineMatrixEnvelope.FromMatrix(parent);
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, parentEnvelope, 0, [parentEnvelope]),
            new(0, SceneAffineMatrixEnvelope.FromMatrix(sourceLocal), 0,
                [SceneAffineMatrixEnvelope.FromMatrix(scale), SceneAffineMatrixEnvelope.FromMatrix(translation)])
        ];
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, TestContext.Current.CancellationToken);
        var expected = sourceLocal * parent;
        var reversed = translation * scale * parent;
        Assert.Equal(16f, expected.M41);
        Assert.Equal(21f, reversed.M41);
        AssertContained(expected.M41, proof[1].ReferenceWorld.Components[12], proof[1].DestinationErrors[12]);
        Assert.True(proof[1].DestinationErrors[12] < 1);
    }

    /// <summary>
    ///     The standard target profile includes legal denormal flushing without pretending it occurs in the current test
    ///     process.
    /// </summary>
    [Fact]
    public void DestinationDenormalFlushIsCoveredWithoutFlushingSourceRoot()
    {
        var local = Matrix4x4.Identity with { M11 = float.Epsilon };
        var node = new SceneHierarchyConversionNode(null, SceneAffineMatrixEnvelope.FromMatrix(local), 0,
            [SceneAffineMatrixEnvelope.FromMatrix(local), SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)],
            SceneWorldComposition.Granny1Pc53);
        var proof = Assert.Single(
            SceneHierarchyArithmeticCertificate.Enclose([node], TestContext.Current.CancellationToken));
        Assert.Equal(0d, proof.SourceArithmeticErrors[0]);
        Assert.InRange(float.Epsilon, proof.ReferenceWorld.Components[0].Low, proof.ReferenceWorld.Components[0].High);
        Assert.True(proof.DestinationErrors[0] >= float.Epsilon);
        AssertContained(0, proof.ReferenceWorld.Components[0], proof.DestinationErrors[0]);
    }

    /// <summary>Forward parents, independent roots and a permuted node list produce identical per-node evidence.</summary>
    [Fact]
    public void ForwardParentsAndForestsAreIndependentOfInputOrder()
    {
        var parent = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 3, 4));
        var child = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1, 2, 3));
        var leaf = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M12 = .125f });
        var unrelated = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(19, 23, 29));
        SceneHierarchyConversionNode[] forward =
        [
            new(2, child, .0001, [child], SceneWorldComposition.Granny1Pc53),
            new(null, unrelated, 0, [unrelated]),
            new(null, parent, 0, [parent]),
            new(0, leaf, 0, [leaf], SceneWorldComposition.Granny1Pc53)
        ];
        SceneHierarchyConversionNode[] ordered =
        [
            new(null, parent, 0, [parent]),
            new(0, child, .0001, [child], SceneWorldComposition.Granny1Pc53),
            new(1, leaf, 0, [leaf], SceneWorldComposition.Granny1Pc53),
            new(null, unrelated, 0, [unrelated])
        ];
        var actual = SceneHierarchyArithmeticCertificate.Enclose(forward, TestContext.Current.CancellationToken);
        var expected = SceneHierarchyArithmeticCertificate.Enclose(ordered, TestContext.Current.CancellationToken);
        int[] corresponding = [1, 3, 0, 2];
        for (var index = 0; index < corresponding.Length; index++)
        {
            var before = expected[corresponding[index]];
            var after = actual[index];
            Assert.Equal(before.MaximumAbsoluteComponentError, after.MaximumAbsoluteComponentError);
            Assert.Equal(before.SourceArithmeticErrors, after.SourceArithmeticErrors);
            Assert.Equal(before.DestinationErrors, after.DestinationErrors);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.Equal(before.ReferenceWorld.Components[lane].Low, after.ReferenceWorld.Components[lane].Low);
                Assert.Equal(before.ReferenceWorld.Components[lane].High, after.ReferenceWorld.Components[lane].High);
            }
        }
    }

    /// <summary>Envelope and factor inputs are copied, and completed evidence cannot be changed through collection aliases.</summary>
    [Fact]
    public void InputsAndPublishedEvidenceHaveIndependentImmutableOwnership()
    {
        var raw = Components(Matrix4x4.CreateTranslation(1, 2, 3)).Select(static value => Bound.Exact(value)).ToArray();
        var envelope = new SceneAffineMatrixEnvelope(raw);
        raw[12] = Bound.Exact(99);
        SceneAffineMatrixEnvelope[] factors = [envelope];
        var node = new SceneHierarchyConversionNode(null, envelope, 0, factors);
        factors[0] = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(100, 0, 0));
        SceneHierarchyConversionNode[] nodes = [node];
        var result = SceneHierarchyArithmeticCertificate.Enclose(nodes, TestContext.Current.CancellationToken);
        var proof = Assert.Single(result);
        nodes[0] = new SceneHierarchyConversionNode(null, factors[0], 0, factors);
        Assert.Equal(1d, envelope.Components[12].Low);
        Assert.Equal(1d, proof.ReferenceWorld.Components[12].Low);
        Assert.Equal(0d, proof.DestinationErrors[12]);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<Bound>>(envelope.Components)[12] = Bound.Exact(17));
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(proof.SourceArithmeticErrors)[0] = 1);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(proof.DestinationErrors)[0] = 1);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneHierarchyNodeError>>(result).Clear());
    }

    /// <summary>Malformed intervals and nonaffine borders cannot authorize a hierarchy proof.</summary>
    [Fact]
    public void MalformedEnvelopesAndConversionClaimsAreRejected()
    {
        var valid = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Throws<ArgumentNullException>(() => new SceneAffineMatrixEnvelope(null!));
        Assert.Throws<ArgumentException>(() => new SceneAffineMatrixEnvelope(new Bound[15]));
        Assert.Throws<ArgumentException>(() => new SceneAffineMatrixEnvelope(new Bound[17]));
        foreach (var invalid in new[]
                     { Bound.Exact(double.NaN), Bound.Exact(double.PositiveInfinity), Bound.Around(0, -1) })
        {
            var components = valid.Components.ToArray();
            components[0] = invalid;
            Assert.Throws<ArgumentException>(() => new SceneAffineMatrixEnvelope(components));
        }

        var perspective = valid.Components.ToArray();
        perspective[3] = Bound.Exact(float.Epsilon);
        Assert.Throws<ArgumentException>(() => new SceneAffineMatrixEnvelope(perspective));
        var uncertainBorder = valid.Components.ToArray();
        uncertainBorder[15] = Bound.Around(1, double.Epsilon);
        Assert.Throws<ArgumentException>(() => new SceneAffineMatrixEnvelope(uncertainBorder));
        Assert.Throws<ArgumentException>(() =>
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M41 = float.NaN }));
        Assert.Throws<ArgumentNullException>(() => new SceneHierarchyConversionNode(null, null!, 0, [valid]));
        Assert.Throws<ArgumentNullException>(() => new SceneHierarchyConversionNode(null, valid, 0, null!));
        foreach (var error in new[] { -1d, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneHierarchyConversionNode(null, valid, error, [valid]));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneHierarchyConversionNode(null, valid, 0, []));
        Assert.Throws<ArgumentException>(() => new SceneHierarchyConversionNode(null, valid, 0, [null!]));
        Assert.Throws<ArgumentException>(() =>
            new SceneHierarchyConversionNode(null, valid, 0, [valid], (SceneWorldComposition)999));
    }

    /// <summary>Bad identities, cycles and both allocation limits refuse the complete graph before publishing evidence.</summary>
    [Fact]
    public void InvalidHierarchyAndBudgetsRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Empty(SceneHierarchyArithmeticCertificate.Enclose([], token));
        Assert.Throws<ArgumentNullException>(() => SceneHierarchyArithmeticCertificate.Enclose(null!, token));
        Assert.Throws<ArgumentException>(() => SceneHierarchyArithmeticCertificate.Enclose([null!], token));
        foreach (var parent in new[] { -1, 0, 1 })
        {
            var node = new SceneHierarchyConversionNode(parent, envelope, 0, [envelope]);
            Assert.Throws<ArgumentException>(() => SceneHierarchyArithmeticCertificate.Enclose([node], token));
        }

        SceneHierarchyConversionNode[] cycle = [new(1, envelope, 0, [envelope]), new(0, envelope, 0, [envelope])];
        Assert.Throws<ArgumentException>(() => SceneHierarchyArithmeticCertificate.Enclose(cycle, token));
        Assert.Equal(1, cycle[0].ParentIndex);
        Assert.Equal(0, cycle[1].ParentIndex);
        var tooManyNodes = new SceneHierarchyConversionNode[SceneHierarchyArithmeticCertificate.MaximumNodes + 1];
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmeticCertificate.Enclose(tooManyNodes, token));
        var tooManyFactors = Enumerable.Repeat(envelope, SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode + 1)
            .ToArray();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneHierarchyConversionNode(null, envelope, 0, tooManyFactors));
    }

    /// <summary>
    ///     Finite local inputs whose executed parent multiplication can overflow do not receive a finite-error
    ///     certificate.
    /// </summary>
    [Fact]
    public void NonfiniteRuntimeProductsAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var parent = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue / 4, 1, 1));
        var child = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(8, 1, 1));
        SceneHierarchyConversionNode[] sourceOverflow =
        [
            new(null, parent, 0, [parent]),
            new(0, child, 0, [child], SceneWorldComposition.Granny1Pc53)
        ];
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmeticCertificate.Enclose(sourceOverflow, token));
        var factor = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue, 1, 1));
        var inverse = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1 / float.MaxValue, 1, 1));
        var doubling = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 1, 1));
        var exactLocal = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 1, 1));
        // The exact factor product is approximately two, but helper times parent overflows before the inverse applies.
        var targetOverflow = new SceneHierarchyConversionNode(null, exactLocal, .000001,
            [inverse, factor, doubling]);
        Assert.Throws<NotSupportedException>(() =>
            SceneHierarchyArithmeticCertificate.Enclose([targetOverflow], token));
    }

    /// <summary>Cancellation is observed without changing source parents, factors or envelopes.</summary>
    [Fact]
    public void CancellationPreservesCompleteInputOwnership()
    {
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1, 2, 3));
        var root = new SceneHierarchyConversionNode(null, envelope, 0, [envelope]);
        var child = new SceneHierarchyConversionNode(0, envelope, 0, [envelope], SceneWorldComposition.Granny1Pc53);
        SceneHierarchyConversionNode[] nodes = [root, child];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyArithmeticCertificate.Enclose(nodes, cancellation.Token)).CancellationToken);
        Assert.Same(root, nodes[0]);
        Assert.Same(child, nodes[1]);
        Assert.Same(envelope, Assert.Single(child.DestinationFactors));
        Assert.Equal(1d, envelope.Components[12].Low);
    }

    /// <summary>Multiplies row-major matrices independently at decimal precision using generic four-by-four dot products.</summary>
    /// <param name="local">Exact dyadic source coefficients or preceding high-precision products.</param>
    /// <param name="parent">An independently accumulated parent matrix.</param>
    /// <returns>The high-precision product, without source-runtime spills or certificate arithmetic.</returns>
    private static decimal[] MultiplyDecimal(decimal[] local, decimal[] parent)
    {
        var result = new decimal[16];
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                for (var inner = 0; inner < 4; inner++)
                {
                    result[row * 4 + column] += local[row * 4 + inner] * parent[inner * 4 + column];
                }
            }
        }

        return result;
    }

    /// <summary>Tests a runtime value against the analytic reference widened by its separately returned error.</summary>
    /// <param name="actual">The independent source or target result.</param>
    /// <param name="reference">Its analytic interval.</param>
    /// <param name="error">The corresponding nonnegative arithmetic and carried-input bound.</param>
    private static void AssertContained(double actual, Bound reference, double error)
    {
        Assert.True(double.IsFinite(error));
        Assert.True(error >= 0);
        Assert.InRange(actual, Math.BitDecrement(reference.Low - error), Math.BitIncrement(reference.High + error));
    }

    /// <summary>Reads row-major values without reproducing any hierarchy multiplication or source reduction order.</summary>
    /// <param name="matrix">An independently prepared or evaluated affine matrix.</param>
    /// <returns>Its sixteen source lanes.</returns>
    private static float[] Components(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
