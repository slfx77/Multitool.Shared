// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks stored source worlds independently of the destination's parent and helper operations.</summary>
public sealed class SceneHierarchyStoredWorldTests
{
    /// <summary>
    ///     A native no-components world cannot be replaced by the public composite without charging its actual
    ///     difference.
    /// </summary>
    /// <param name="precision">The explicit qualified Granny 2 arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void Granny2StoredWorldRemainsDistinctFromPublicComposite(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var parent = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateTranslation(5, 6, 7);
        var frame = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(7, -3, 2),
            Quaternion.Identity, Matrix4x4.Identity), SceneGranny2TransformComponents.None, precision);
        var sourceWorld = frame.ComposeWorld(parent, token);
        var publicComposite = frame.ToLocalMatrix(token);
        Assert.Equal(parent, sourceWorld);
        Assert.NotEqual(Matrix4x4.Identity, publicComposite);
        var wrongDestination = publicComposite * parent;
        var node = new SceneHierarchyDestinationNode(null, [Envelope(publicComposite), Envelope(parent)]);
        var proof = Assert.Single(SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([sourceWorld], [node],
            cancellationToken: token));

        AssertStoredSource(sourceWorld, proof);
        Assert.Equal(14f, wrongDestination.M41 - sourceWorld.M41);
        Assert.True(proof.DestinationErrors[12] >= 14);
        AssertContained(wrongDestination, Components(sourceWorld).Select(static value => (double)value).ToArray(),
            proof);
    }

    /// <summary>
    ///     Ideal output conversion follows the completed source world, while an evaluated rounded root is charged only to
    ///     the destination.
    /// </summary>
    [Fact]
    public void NonidentityOutputChargesRoundedRootWithoutChangingStoredSource()
    {
        var source = Matrix4x4.CreateTranslation(1_048_576, -8, 16);
        var ideal = Matrix4x4.CreateScale(2, -3, .5f) * Matrix4x4.CreateTranslation(3, 5, 7);
        var actualRoot = ideal with { M11 = float.BitIncrement(ideal.M11), M41 = float.BitIncrement(ideal.M41) };
        var rootErrors = new double[16];
        rootErrors[0] = (double)actualRoot.M11 - ideal.M11;
        rootErrors[12] = (double)actualRoot.M41 - ideal.M41;
        var output = new SceneHierarchyOutputTransform(Envelope(ideal), Envelope(actualRoot), rootErrors);
        var node = new SceneHierarchyDestinationNode(null, [Envelope(source)]);
        var proof = Assert.Single(SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([source], [node], output,
            TestContext.Current.CancellationToken));
        var reference = ExactProduct(source, ideal);
        var actual = source * actualRoot;

        AssertStoredSource(source, proof);
        Assert.Equal(.25, actual.M41 - reference[12]);
        Assert.True(proof.DestinationErrors[12] >= .25);
        AssertContained(actual, reference, proof);
    }

    /// <summary>Forward parents, separate roots and noncommuting helpers retain their actual reverse-executed factor chains.</summary>
    [Fact]
    public void HelpersAndForwardParentsEncloseOrdinaryDestinationSamples()
    {
        var token = TestContext.Current.CancellationToken;
        var child = Matrix4x4.CreateTranslation(1.25f, -.5f, 2);
        var childHelper = Matrix4x4.CreateScale(1.5f, .75f, 2);
        var root = Matrix4x4.CreateScale(2, 3, .5f);
        var rootHelper = Matrix4x4.CreateTranslation(5, -2, 1);
        var unrelated = Matrix4x4.CreateTranslation(-7, 11, 3);
        var leaf = Matrix4x4.Identity with { M12 = .125f, M31 = -.25f };
        var leafHelper = Matrix4x4.CreateTranslation(3, .25f, -1);
        var outputMatrix = Matrix4x4.CreateScale(.5f, 2, 1.25f) * Matrix4x4.CreateTranslation(.25f, -.5f, 2);
        var output = new SceneHierarchyOutputTransform(Envelope(outputMatrix), Envelope(outputMatrix), new double[16]);
        SceneHierarchyDestinationNode[] nodes =
        [
            new(2, [Envelope(child), Envelope(childHelper)]),
            new(null, [Envelope(unrelated)]),
            new(null, [Envelope(root), Envelope(rootHelper)]),
            new(0, [Envelope(leaf), Envelope(leafHelper)])
        ];
        var sourceRoot = root * rootHelper;
        var sourceChild = child * childHelper * sourceRoot;
        Matrix4x4[] source = [sourceChild, unrelated, sourceRoot, leaf * leafHelper * sourceChild];
        var destinationRoot = root * rootHelper * outputMatrix;
        var destinationChild = child * childHelper * destinationRoot;
        Matrix4x4[] destination =
            [destinationChild, unrelated * outputMatrix, destinationRoot, leaf * leafHelper * destinationChild];
        var proof = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(source, nodes, output, token);

        Assert.Equal(4.625f, destinationChild.M41);
        Assert.Equal(-6.75f, destinationChild.M42);
        for (var index = 0; index < source.Length; index++)
        {
            AssertStoredSource(source[index], proof[index]);
            AssertContained(destination[index], ExactProduct(source[index], outputMatrix), proof[index]);
            Assert.InRange(proof[index].MaximumAbsoluteComponentError, 0, .001);
        }

        // Reindex the same forest topologically; source snapshots remain world values, never new locals.
        SceneHierarchyDestinationNode[] ordered =
        [
            new(null, nodes[2].DestinationFactors), new(0, nodes[0].DestinationFactors),
            new(1, nodes[3].DestinationFactors), new(null, nodes[1].DestinationFactors)
        ];
        var reordered = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(
            [source[2], source[0], source[3], source[1]], ordered, output, token);
        int[] originalIndices = [2, 0, 3, 1];
        for (var index = 0; index < originalIndices.Length; index++)
        {
            var original = proof[originalIndices[index]];
            Assert.Equal(original.ReferenceWorld.Components, reordered[index].ReferenceWorld.Components);
            Assert.Equal(original.DestinationErrors, reordered[index].DestinationErrors);
        }
    }

    /// <summary>
    ///     Published evidence and copied factors outlive caller mutations, and cancellation never changes either input
    ///     domain.
    /// </summary>
    [Fact]
    public void OwnershipAndCancellationPreserveStoredInputs()
    {
        var source = Matrix4x4.CreateTranslation(1, 2, 3);
        var envelope = Envelope(source);
        SceneAffineMatrixEnvelope[] factors = [envelope];
        var node = new SceneHierarchyDestinationNode(null, factors);
        factors[0] = Envelope(Matrix4x4.CreateTranslation(99, 0, 0));
        Matrix4x4[] worlds = [source];
        SceneHierarchyDestinationNode[] nodes = [node];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(worlds, nodes,
                cancellationToken: cancellation.Token)).CancellationToken);
        Assert.Equal(source, worlds[0]);
        Assert.Same(node, nodes[0]);
        Assert.Same(envelope, Assert.Single(node.DestinationFactors));

        var result = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(worlds, nodes,
            cancellationToken: TestContext.Current.CancellationToken);
        var proof = Assert.Single(result);
        worlds[0] = Matrix4x4.CreateTranslation(-100, 0, 0);
        nodes[0] = new SceneHierarchyDestinationNode(null, factors);
        AssertStoredSource(source, proof);
        Assert.InRange(proof.MaximumAbsoluteComponentError, 0, 1e-12);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneAffineMatrixEnvelope>>(node.DestinationFactors)[0] = factors[0]);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(proof.DestinationErrors)[0] = 1);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<Bound>>(proof.SourceDocumentWorld.Components)[12] = Bound.Exact(42));
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneHierarchyNodeError>>(result).Clear());
    }

    /// <summary>Invalid snapshots, graph references, factor lists and bounded counts refuse the entire result.</summary>
    [Fact]
    public void InvalidSnapshotsGraphsAndBudgetsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = Envelope(Matrix4x4.Identity);
        var root = new SceneHierarchyDestinationNode(null, [identity]);
        Assert.Empty(SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([], [], cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(null!, [], cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([], null!, cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([Matrix4x4.Identity], [],
                cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([Matrix4x4.Identity], [null!],
                cancellationToken: token));
        foreach (var invalid in new[]
                     { Matrix4x4.Identity with { M41 = float.NaN }, Matrix4x4.Identity with { M14 = float.Epsilon } })
        {
            Assert.Throws<ArgumentException>(() =>
                SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([invalid], [root], cancellationToken: token));
        }

        ReadOnlySpan<int> parents = [-1, 0, 1];
        foreach (var parent in parents)
        {
            var node = new SceneHierarchyDestinationNode(parent, [identity]);
            Assert.Throws<ArgumentException>(() =>
                SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([Matrix4x4.Identity], [node],
                    cancellationToken: token));
        }

        SceneHierarchyDestinationNode[] cycle = [new(1, [identity]), new(0, [identity])];
        Assert.Throws<ArgumentException>(() => SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(
            [Matrix4x4.Identity, Matrix4x4.Identity], cycle, cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() => new SceneHierarchyDestinationNode(null, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneHierarchyDestinationNode(null, []));
        Assert.Throws<ArgumentException>(() => new SceneHierarchyDestinationNode(null, [null!]));
        var tooManyFactors = Enumerable.Repeat(identity, SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode + 1)
            .ToArray();
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneHierarchyDestinationNode(null, tooManyFactors));
        var tooManyWorlds = new Matrix4x4[SceneHierarchyArithmeticCertificate.MaximumNodes + 1];
        var tooManyNodes = new SceneHierarchyDestinationNode[tooManyWorlds.Length];
        Assert.Throws<NotSupportedException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(tooManyWorlds, tooManyNodes,
                cancellationToken: token));
    }

    /// <summary>A finite stored source does not make an overflowing destination helper chain certifiable.</summary>
    [Fact]
    public void OverflowingDestinationChainHasNoFiniteCertificate()
    {
        var huge = Matrix4x4.CreateScale(float.MaxValue, 1, 1);
        var reciprocal = Matrix4x4.CreateScale(1 / float.MaxValue, 1, 1);
        var doubling = Matrix4x4.CreateScale(2, 1, 1);
        var node = new SceneHierarchyDestinationNode(null, [Envelope(reciprocal), Envelope(huge), Envelope(doubling)]);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(
            [doubling], [node], cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Wraps exact stored Float32 factors without deriving them from source parent relationships.</summary>
    /// <param name="matrix">The finite affine stored matrix.</param>
    /// <returns>Its exact component envelope.</returns>
    private static SceneAffineMatrixEnvelope Envelope(Matrix4x4 matrix)
    {
        return SceneAffineMatrixEnvelope.FromMatrix(matrix);
    }

    /// <summary>Requires the supplied world snapshot and no invented source arithmetic error.</summary>
    /// <param name="source">The independently stored source world.</param>
    /// <param name="proof">The completed node evidence.</param>
    private static void AssertStoredSource(Matrix4x4 source, SceneHierarchyNodeError proof)
    {
        var values = Components(source);
        for (var lane = 0; lane < values.Length; lane++)
        {
            Assert.Equal(values[lane], proof.SourceDocumentWorld.Components[lane].Low);
            Assert.Equal(values[lane], proof.SourceDocumentWorld.Components[lane].High);
        }

        Assert.All(proof.SourceDocumentArithmeticErrors, error => Assert.Equal(0d, error));
        Assert.All(proof.SourceArithmeticErrors, error => Assert.Equal(0d, error));
    }

    /// <summary>Checks a directly executed destination against the independent exact reference and reported lane errors.</summary>
    /// <param name="destination">The sampled ordinary destination matrix.</param>
    /// <param name="reference">Exact source-times-ideal-output components.</param>
    /// <param name="proof">The completed reference and destination error bounds.</param>
    private static void AssertContained(Matrix4x4 destination, double[] reference, SceneHierarchyNodeError proof)
    {
        var actual = Components(destination);
        for (var lane = 0; lane < reference.Length; lane++)
        {
            Assert.InRange(reference[lane], proof.ReferenceWorld.Components[lane].Low,
                proof.ReferenceWorld.Components[lane].High);
            Assert.InRange(Math.Abs(actual[lane] - reference[lane]), 0, proof.DestinationErrors[lane]);
        }
    }

    /// <summary>Multiplies these bounded dyadic fixtures exactly in binary64, without a Float32 output store.</summary>
    /// <param name="left">The exact stored source world.</param>
    /// <param name="right">The ideal output transform for these bounded fixtures.</param>
    /// <returns>Sixteen exact row-major product components.</returns>
    // These small dyadic fixtures keep every exact product/sum within binary64's significand.
    // This independent four-term product therefore represents exact source * ideal output, with no Float32 store.
    private static double[] ExactProduct(Matrix4x4 left, Matrix4x4 right)
    {
        var a = Components(left);
        var b = Components(right);
        var product = new double[16];
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                for (var inner = 0; inner < 4; inner++)
                {
                    product[row * 4 + column] += (double)a[row * 4 + inner] * b[inner * 4 + column];
                }
            }
        }

        return product;
    }

    /// <summary>Copies the matrix's sixteen row-major lanes in certificate order.</summary>
    /// <param name="value">The matrix whose stored components are copied.</param>
    /// <returns>Sixteen Float32 values in M11 through M44 order.</returns>
    private static float[] Components(Matrix4x4 value)
    {
        return
        [
            value.M11, value.M12, value.M13, value.M14, value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34, value.M41, value.M42, value.M43, value.M44
        ];
    }
}
