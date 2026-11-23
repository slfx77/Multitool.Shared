// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks independently retained rest-pose errors against actual encoded local and helper transforms.</summary>
public sealed class ModelGltfHierarchyRestComponentErrorTests
{
    /// <summary>Encoded near-identity rest factors retain exact destination images instead of symmetric reconstruction noise.</summary>
    [Fact]
    public void RestKeepsTheActualHeldDiagonalImageThroughEncoding()
    {
        var token = TestContext.Current.CancellationToken;
        var trs = new SceneTrs(new Vector3(1.25f, -4, 8), new Quaternion(-3e-14f, 2e-14f, -4e-14f, 1),
            new Vector3(-1, .99999994f, .5f));
        var node = new SceneNode("held image", trs);
        var local = ModelGltfHierarchyLocals.Rest(node, null, null, token);
        var factor = Assert.Single(local.DestinationFactors);
        var actual = Encode(Document(node), token).LogicalNodes[0].LocalMatrix;
        AssertLocalDifference(actual, node.LocalTransform, local.MaximumLocalComponentErrors);
        for (var row = 0; row < 3; row++)
        {
            var lane = row * 5;
            Assert.Equal(actual[row, row], factor.Components[lane].Low);
            Assert.Equal(actual[row, row], factor.Components[lane].High);
            Assert.InRange(local.MaximumLocalComponentErrors[lane], 0, 1e-20);
        }

        Assert.Equal(trs, node.LocalTrs);
        Assert.Equal(trs.ToMatrix(), node.LocalTransform);
    }

    /// <summary>Rotation construction retains its allowance without spreading it into unchanged translation components.</summary>
    /// <param name="middleScale">An ordinary or singular authored scale; reflection remains on the first axis.</param>
    [Theory]
    [InlineData(3f)]
    [InlineData(0f)]
    public void EncodedTrsRestKeepsCopiedTranslationBoundsIndependent(float middleScale)
    {
        var token = TestContext.Current.CancellationToken;
        var trs = new SceneTrs(new Vector3(1.25f, -4, 8),
            Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), .7f),
            new Vector3(-2, middleScale, .5f));
        var node = new SceneNode("authored rest", trs);
        var local = ModelGltfHierarchyLocals.Rest(node, null, null, token);
        var model = Encode(Document(node), token);
        var actual = model.LogicalNodes[0].LocalMatrix;
        Assert.Equal(trs.Translation, actual.Translation);
        AssertLocalDifference(actual, node.LocalTransform, local.MaximumLocalComponentErrors);
        Assert.True(local.MaximumLocalComponentError > 1e-12);
        Assert.Equal(local.MaximumLocalComponentErrors.Max(), local.MaximumLocalComponentError);
        for (var lane = 12; lane < 15; lane++)
        {
            // The existing outward subtraction may contribute binary64 enclosure width, but no rotation allowance.
            Assert.InRange(local.MaximumLocalComponentErrors[lane], 0, 1e-12);
        }

        AssertAffineBorder(local.MaximumLocalComponentErrors);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([local], token));
        AssertLocalDifference(actual, node.LocalTransform, hierarchy.DestinationErrors);
        for (var lane = 12; lane < 15; lane++)
        {
            Assert.InRange(hierarchy.DestinationErrors[lane], 0, 1e-12);
        }

        Assert.Equal(trs, node.LocalTrs);
        Assert.Equal(trs.ToMatrix(), node.LocalTransform);
    }

    /// <summary>
    ///     Each helper-product component encloses real reconstruction while hierarchy arithmetic remains separately
    ///     charged.
    /// </summary>
    [Fact]
    public void EncodedShearHelpersRetainIndependentReconstructionAndRuntimeBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity with
        {
            M11 = -2, M22 = 3, M12 = .75f, M23 = -.5f, M41 = 17, M42 = -4, M43 = 8
        };
        var node = new SceneNode("reflected shear", matrix);
        Assert.True(ModelGltfAffineFactorization.TryFactor(matrix, out var child, out var parent, out var measured));
        var recipe = new ModelGltfAffineNode(1, child, parent, measured, measured / 3);
        var local = ModelGltfHierarchyLocals.Rest(node, recipe, null, token);
        var source = Document(node);
        var lowered =
            ModelGltfAffineLowering.Apply(source, new Dictionary<int, ModelGltfAffineNode> { [0] = recipe }, token);
        var model = Encode(lowered, token);
        var actualChild = model.LogicalNodes[0].LocalMatrix;
        var actualParent = model.LogicalNodes[1].LocalMatrix;
        Assert.Equal(2, local.DestinationFactors.Count);
        Assert.True(local.MaximumLocalComponentError > 1e-12);
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                double product = 0;
                for (var inner = 0; inner < 4; inner++)
                {
                    product += (double)actualChild[row, inner] * actualParent[inner, column];
                }

                Assert.InRange(Math.Abs(product - matrix[row, column]), 0,
                    local.MaximumLocalComponentErrors[row * 4 + column]);
            }
        }

        for (var lane = 12; lane < 15; lane++)
        {
            Assert.InRange(local.MaximumLocalComponentErrors[lane], 0, 1e-12);
        }

        AssertAffineBorder(local.MaximumLocalComponentErrors);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([local], token));
        Assert.All(hierarchy.SourceArithmeticErrors, static error => Assert.Equal(0d, error));
        AssertLocalDifference(model.LogicalNodes[0].WorldMatrix, matrix, hierarchy.DestinationErrors);
        // The child's affine translation row copies the stored normal parent translation exactly.
        // Retaining that actual image removes the earlier artificial positive rounding floor.
        Assert.Equal(Vector3.Zero, actualChild.Translation);
        Assert.Equal(matrix.Translation, actualParent.Translation);
        Assert.Equal(matrix.Translation, model.LogicalNodes[0].WorldMatrix.Translation);
        Assert.InRange(hierarchy.DestinationErrors[12], 0, 1e-12);
        Assert.Equal(matrix, source.Nodes[0].LocalTransform);
        Assert.Null(source.Nodes[0].LocalTrs);
        Assert.Single(source.Nodes);
    }

    /// <summary>An unchanged matrix remains exact in every component and never gains a TRS construction allowance.</summary>
    [Fact]
    public void RetainedMatrixHasZeroComponentErrors()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity with { M12 = .001f, M41 = 3, M42 = 4, M43 = 5 };
        var node = new SceneNode("stored matrix", matrix);
        var local = ModelGltfHierarchyLocals.Rest(node, null, null, token);
        Assert.All(local.MaximumLocalComponentErrors, static error => Assert.Equal(0d, error));
        Assert.Equal(0d, local.MaximumLocalComponentError);
        Assert.Single(local.DestinationFactors);
        Assert.Equal(matrix, Encode(Document(node), token).LogicalNodes[0].LocalMatrix);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([local], token));
        Assert.All(hierarchy.DestinationErrors, static error => Assert.Equal(0d, error));
        Assert.Null(node.LocalTrs);
    }

    /// <summary>Creates one source root without changing its original representation.</summary>
    /// <param name="node">Immutable source node.</param>
    /// <returns>A minimal document for production encoding.</returns>
    private static ModelDocument Document(SceneNode node)
    {
        return new ModelDocument("fixture", "rest component bounds", [new SceneDefinition("scene", [0])], [node], []);
    }

    /// <summary>Runs the production scene builder and binary encoder before reading the actual pinned destination matrices.</summary>
    /// <param name="document">Ordinary or helper-lowered graph.</param>
    /// <param name="token">Cancels production preparation.</param>
    /// <returns>The decoded GLB graph.</returns>
    private static ModelRoot Encode(ModelDocument document, CancellationToken token)
    {
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        return ModelRoot.ReadGLB(stream);
    }

    /// <summary>Checks each actual runtime difference against its own allowance, including exact structural lanes.</summary>
    /// <param name="actual">Destination matrix.</param>
    /// <param name="source">Unchanged stored source matrix.</param>
    /// <param name="errors">Sixteen finite row-major component allowances.</param>
    private static void AssertLocalDifference(Matrix4x4 actual, Matrix4x4 source, IReadOnlyList<double> errors)
    {
        Assert.Equal(16, errors.Count);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.True(double.IsFinite(errors[lane]));
            Assert.InRange(Math.Abs((double)actual[lane / 4, lane % 4] - source[lane / 4, lane % 4]), 0, errors[lane]);
        }
    }

    /// <summary>Requires exact zero error on all four affine-border components.</summary>
    /// <param name="errors">Row-major local evidence.</param>
    private static void AssertAffineBorder(IReadOnlyList<double> errors)
    {
        for (var lane = 3; lane < 16; lane += 4)
        {
            Assert.Equal(0d, errors[lane]);
        }
    }
}
