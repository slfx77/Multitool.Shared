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
    /// <param name="first">Phase start; zero also covers the rest caller.</param><param name="last">Phase end.</param>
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
}
