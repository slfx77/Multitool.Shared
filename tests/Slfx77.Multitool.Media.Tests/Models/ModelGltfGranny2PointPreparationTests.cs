// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks the actual native geometry phase policy for optional point-contraction preparation.</summary>
public sealed class ModelGltfGranny2PointPreparationTests
{
    /// <summary>The witness policy uses the same stored-time identity as the native singleton refinement path.</summary>
    [Fact]
    public void SignedZeroRetainsExactSingletonPolicy()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        SceneHierarchyDestinationNode[] nodes = [new(null, [identity])];
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var mixed = Assert.Single(ModelGltfGranny2StaticEvidence.EncloseHierarchy([identity], nodes, null,
            negativeZero, 0f, true, token));
        var identical = Assert.Single(ModelGltfGranny2StaticEvidence.EncloseHierarchy([identity], nodes, null,
            negativeZero, negativeZero, true, token));
        Assert.Equal(0, mixed.DestinationPointComparisonWork);
        Assert.Equal(1, identical.DestinationPointComparisonWork);
        Assert.Equal(mixed.ReferenceWorld.Components, identical.ReferenceWorld.Components);
        Assert.Equal(mixed.DestinationErrors, identical.DestinationErrors);
    }

    /// <summary>Only genuine all-skinned intervals omit evidence their palette path never consumes.</summary>
    /// <param name="first">Phase start; zero also covers the rest caller.</param>
    /// <param name="last">Phase end.</param>
    /// <param name="allSkinned">Whether every drawn placement is skinned.</param>
    /// <param name="expectedWitness">Whether this phase's visitors need optional contraction.</param>
    [Theory]
    [InlineData(0f, 0f, true, true)]
    [InlineData(.25f, .25f, true, true)]
    [InlineData(.25f, .5f, true, false)]
    [InlineData(.25f, .25000003f, true, false)]
    [InlineData(.25f, .5f, false, true)]
    public void PhaseKeepsOnlyConsumedWitness(float first, float last, bool allSkinned, bool expectedWitness)
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        SceneHierarchyDestinationNode[] nodes = [new(null, [identity])];
        var expected = Assert.Single(SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([identity], nodes,
            cancellationToken: token));
        var actual = Assert.Single(ModelGltfGranny2StaticEvidence.EncloseHierarchy([identity], nodes, null,
            first, last, allSkinned, token));
        Assert.Equal(expectedWitness ? 1 : 0, actual.DestinationPointComparisonWork);
        Assert.Equal(expected.ReferenceWorld.Components, actual.ReferenceWorld.Components);
        Assert.Equal(expected.SourceArithmeticErrors, actual.SourceArithmeticErrors);
        Assert.Equal(expected.SourceDocumentArithmeticErrors, actual.SourceDocumentArithmeticErrors);
        Assert.Equal(expected.DestinationErrors, actual.DestinationErrors);
        Assert.Equal(expected.DestinationRuntimeWorld.Components, actual.DestinationRuntimeWorld.Components);
    }

    /// <summary>An explicit range retry retains point contraction without changing the completed matrix evidence.</summary>
    [Fact]
    public void RangeRetryKeepsContractionAndTheOriginalMatrixBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var local = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1.000125f));
        SceneHierarchyDestinationNode[] nodes = [new(null, [local]), new(0, [local])];
        SceneAffineMatrixEnvelope[] worlds = [identity, identity];
        var initial = ModelGltfGranny2StaticEvidence.EncloseHierarchy(worlds, nodes, null,
            .25f, .5f, true, token);
        var retry = ModelGltfGranny2StaticEvidence.EncloseHierarchy(worlds, nodes, null,
            .25f, .5f, true, token, true);

        for (var node = 0; node < nodes.Length; node++)
        {
            Assert.Equal(0, initial[node].DestinationPointComparisonWork);
            Assert.Equal(node + 1, retry[node].DestinationPointComparisonWork);
            Assert.Equal(initial[node].ReferenceWorld.Components, retry[node].ReferenceWorld.Components);
            Assert.Equal(initial[node].SourceArithmeticErrors, retry[node].SourceArithmeticErrors);
            Assert.Equal(initial[node].SourceDocumentArithmeticErrors, retry[node].SourceDocumentArithmeticErrors);
            Assert.Equal(initial[node].DestinationErrors, retry[node].DestinationErrors);
            Assert.Equal(initial[node].DestinationRuntimeWorld.Components,
                retry[node].DestinationRuntimeWorld.Components);
        }
    }
}
