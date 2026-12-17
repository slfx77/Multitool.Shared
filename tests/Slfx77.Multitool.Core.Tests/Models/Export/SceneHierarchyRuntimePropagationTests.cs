// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained runtime images through actual hierarchy and skin-palette consumers.</summary>
public sealed class SceneHierarchyRuntimePropagationTests
{
    /// <summary>Source images stay in document space while destination images include the executed output root.</summary>
    /// <param name="native">Whether source ancestry uses the qualified PC53 schedule.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeepImagesEncloseExecutedParentsInTheirRespectiveCoordinateSpaces(bool native)
    {
        const int count = 24;
        var source = new Matrix4x4[count];
        var destination = new Matrix4x4[count];
        var nodes = new SceneHierarchyConversionNode[count];
        var root = Matrix4x4.CreateScale(2, .5f, -1);
        var rootEnvelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var output = new SceneHierarchyOutputTransform(rootEnvelope, rootEnvelope, new double[16]);
        for (var index = 0; index < count; index++)
        {
            var local = Matrix4x4.CreateRotationZ(.005f + index * .001f) *
                        Matrix4x4.CreateScale(1.01f, .99f, 1) * Matrix4x4.CreateTranslation(.1f, -.25f, .5f);
            var envelope = SceneAffineMatrixEnvelope.FromMatrix(local);
            nodes[index] = new SceneHierarchyConversionNode(index == 0 ? null : index - 1,
                envelope, 0, [envelope], native ? SceneWorldComposition.Granny1Pc53 : SceneWorldComposition.Standard);
            if (index == 0)
            {
                source[index] = local;
            }
            else
            {
                source[index] = native
                    ? SceneGrannySrtMath.ComposeWorld(local, source[index - 1])
                    : local * source[index - 1];
            }

            destination[index] = local * (index == 0 ? root : destination[index - 1]);
        }

        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, TestContext.Current.CancellationToken);
        for (var index = 0; index < count; index++)
        {
            AssertContains(proof[index].SourceDocumentRuntimeWorld, source[index]);
            AssertContains(proof[index].DestinationRuntimeWorld, destination[index]);
            var bind = Matrix4x4.CreateRotationX(.1f) * Matrix4x4.CreateTranslation(-2, 3, -1);
            var palette = SceneSkinPositionCertificate.Prepare([proof[index]], [bind], output,
                TestContext.Current.CancellationToken).Joint(0);
            var actualSource = SceneAffineMatrixEnvelope.FromMatrix(bind * source[index]);
            var actualDestination = SceneAffineMatrixEnvelope.FromMatrix(bind * destination[index]);
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(actualSource.Components[lane].Low, palette.Source[lane].LowInclusive,
                    palette.Source[lane].HighInclusive);
                Assert.InRange(actualDestination.Components[lane].Low, palette.Destination[lane].LowInclusive,
                    palette.Destination[lane].HighInclusive);
            }
        }
    }

    /// <summary>
    ///     A one-sided stored local conversion remains one-sided through an identity child instead of becoming a
    ///     symmetric box.
    /// </summary>
    [Fact]
    public void ConvertedParentRetainsItsActualStoredValueWithoutMovingTheReference()
    {
        var original = Matrix4x4.Identity;
        var written = original with { M11 = MathF.BitIncrement(1f) };
        var originalEnvelope = SceneAffineMatrixEnvelope.FromMatrix(original);
        var writtenEnvelope = SceneAffineMatrixEnvelope.FromMatrix(written);
        var errors = new double[16];
        errors[0] = (double)written.M11 - 1;
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, originalEnvelope, errors, [writtenEnvelope]),
            new(0, originalEnvelope, 0, [originalEnvelope])
        ];
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, TestContext.Current.CancellationToken);
        foreach (var node in proof)
        {
            Assert.Equal(1d, node.SourceDocumentRuntimeWorld.Components[0].Low);
            Assert.Equal(1d, node.SourceDocumentRuntimeWorld.Components[0].High);
            Assert.InRange(1d, node.ReferenceWorld.Components[0].Low, node.ReferenceWorld.Components[0].High);
            Assert.Equal(written.M11, node.DestinationRuntimeWorld.Components[0].Low);
            Assert.Equal(written.M11, node.DestinationRuntimeWorld.Components[0].High);
            Assert.True(node.DestinationErrors[0] >= errors[0]);
        }
    }

    /// <summary>A broad but finite conversion allowance does not invalidate an independently finite stored root.</summary>
    [Fact]
    public void RuntimeImageDoesNotAddAFloatRangeRequirementToRootConversionErrors()
    {
        var original = Matrix4x4.Identity with { M11 = float.MaxValue };
        var written = original with { M11 = -float.MaxValue };
        var errors = new double[16];
        errors[0] = 2d * float.MaxValue;
        var node = new SceneHierarchyConversionNode(null, SceneAffineMatrixEnvelope.FromMatrix(original),
            errors, [SceneAffineMatrixEnvelope.FromMatrix(written)]);
        var proof = Assert.Single(
            SceneHierarchyArithmeticCertificate.Enclose([node], TestContext.Current.CancellationToken));
        AssertContains(proof.SourceDocumentRuntimeWorld, original);
        AssertContains(proof.DestinationRuntimeWorld, written);
        Assert.True(proof.DestinationErrors[0] >= errors[0]);
        Assert.True(double.IsFinite(proof.MaximumAbsoluteComponentError));
    }

    /// <summary>Checks all stored components against the complete retained image rather than just its center or sampled error.</summary>
    /// <param name="envelope">Complete runtime image from the certificate.</param>
    /// <param name="matrix">An independently executed allowed matrix profile.</param>
    private static void AssertContains(SceneAffineMatrixEnvelope envelope, Matrix4x4 matrix)
    {
        var actual = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(actual.Components[lane].Low, envelope.Components[lane].Low, envelope.Components[lane].High);
        }
    }
}
