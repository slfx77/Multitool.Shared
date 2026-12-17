// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks ideal source output conversion against an independently evaluated destination root and hierarchy.</summary>
public sealed class SceneHierarchyOutputTransformTests
{
    /// <summary>
    ///     Omitting output conversion preserves every original reference and error bit, including forward-parent
    ///     traversal.
    /// </summary>
    [Fact]
    public void NullOutputPreservesTheOriginalCertificateExactly()
    {
        var parent = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2, 3, 4));
        var local = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1, 2, 3));
        var shear = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M12 = .125f });
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        SceneHierarchyConversionNode[] nodes =
        [
            new(2, local, .0001, [local], SceneWorldComposition.Granny1Pc53),
            new(0, shear, 0, [shear]),
            new(null, parent, 0, [parent]),
            new(null, local, 0, [local, identity])
        ];
        var token = TestContext.Current.CancellationToken;
        var original = SceneHierarchyArithmeticCertificate.Enclose(nodes, token);
        var explicitNull = SceneHierarchyArithmeticCertificate.Enclose(nodes, null, token);
        for (var node = 0; node < nodes.Length; node++)
        {
            Assert.Equal(original[node].ReferenceWorld.Components, explicitNull[node].ReferenceWorld.Components);
            Assert.Equal(original[node].SourceArithmeticErrors, explicitNull[node].SourceArithmeticErrors);
            Assert.Equal(original[node].DestinationErrors, explicitNull[node].DestinationErrors);
            Assert.Equal(original[node].MaximumAbsoluteComponentError,
                explicitNull[node].MaximumAbsoluteComponentError);
            Assert.Equal(original[node].ReferenceWorld.Components, original[node].SourceDocumentWorld.Components);
            Assert.Same(original[node].SourceArithmeticErrors, original[node].SourceDocumentArithmeticErrors);
        }
    }

    /// <summary>
    ///     An explicit identity target object still executes a matrix product; source ideal postconversion adds no
    ///     runtime store.
    /// </summary>
    [Fact]
    public void ExplicitIdentityChargesTheActualDestinationRootEdge()
    {
        var local = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(17, 23, 29));
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var output = new SceneHierarchyOutputTransform(identity, identity, new double[16]);
        var node = new SceneHierarchyConversionNode(null, local, 0, [local], SceneWorldComposition.Granny1Pc53);
        var token = TestContext.Current.CancellationToken;
        var absent = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([node], token));
        var present = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([node], output, token));
        Assert.All(absent.DestinationErrors, error => Assert.Equal(0d, error));
        Assert.All(present.SourceDocumentArithmeticErrors, error => Assert.Equal(0d, error));
        Assert.All(present.SourceArithmeticErrors, error => Assert.Equal(0d, error));
        Assert.True(present.DestinationErrors[12] > 0);
        Assert.True(present.MaximumAbsoluteComponentError > absent.MaximumAbsoluteComponentError);
        AssertContained(17, present.ReferenceWorld.Components[12], present.DestinationErrors[12]);
    }

    /// <summary>Native source cancellation happens in document space before the ideal noncommuting output scale.</summary>
    [Fact]
    public void OutputTransformDoesNotBecomeASyntheticNativeParent()
    {
        var parent = Matrix4x4.CreateTranslation(100_000_000, 0, 0);
        var child = Matrix4x4.CreateTranslation(-99_999_992, 0, 0);
        var basis = Matrix4x4.CreateScale(.1f, .25f, .5f);
        var parentEnvelope = SceneAffineMatrixEnvelope.FromMatrix(parent);
        var childEnvelope = SceneAffineMatrixEnvelope.FromMatrix(child);
        var basisEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, parentEnvelope, 0, [parentEnvelope], SceneWorldComposition.Granny1Pc53),
            new(0, childEnvelope, 0, [childEnvelope], SceneWorldComposition.Granny1Pc53)
        ];
        var output = new SceneHierarchyOutputTransform(basisEnvelope, basisEnvelope, new double[16]);
        var token = TestContext.Current.CancellationToken;
        var document = SceneHierarchyArithmeticCertificate.Enclose(nodes, token);
        var converted = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        var nativeDocument = SceneGrannySrtMath.ComposeWorld(child, parent);
        var incorrectlyRegrouped =
            SceneGrannySrtMath.ComposeWorld(child, SceneGrannySrtMath.ComposeWorld(parent, basis));
        var sourceOutput = (double)nativeDocument.M41 * basis.M11;
        var targetOutput = child * parent * basis;
        Assert.Equal(8f, nativeDocument.M41);
        Assert.True(Math.Abs(sourceOutput - incorrectlyRegrouped.M41) > .1);
        for (var index = 0; index < nodes.Length; index++)
        {
            Assert.Equal(document[index].ReferenceWorld.Components, converted[index].SourceDocumentWorld.Components);
            Assert.Equal(document[index].SourceArithmeticErrors, converted[index].SourceDocumentArithmeticErrors);
        }

        AssertContained(sourceOutput, converted[1].ReferenceWorld.Components[12],
            converted[1].SourceArithmeticErrors[12]);
        Assert.True(converted[1].SourceArithmeticErrors[12] > 0);
        AssertContained(targetOutput.M41, converted[1].ReferenceWorld.Components[12],
            converted[1].DestinationErrors[12]);
        Assert.InRange(Math.Abs(sourceOutput - targetOutput.M41), 0, converted[1].MaximumAbsoluteComponentError);
        Assert.InRange(8d, converted[1].SourceDocumentWorld.Components[12].Low,
            converted[1].SourceDocumentWorld.Components[12].High);
    }

    /// <summary>A root scale reconstruction loss is amplified through the actual descendant translations in output space.</summary>
    [Fact]
    public void RootConversionErrorPropagatesThroughEveryDescendant()
    {
        var ideal = Matrix4x4.CreateScale(2, 1, 1);
        var actual = Matrix4x4.CreateScale(2.125f, 1, 1);
        var root = Matrix4x4.CreateTranslation(16, 0, 0);
        var child = Matrix4x4.CreateTranslation(8, 0, 0);
        var rootEnvelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var childEnvelope = SceneAffineMatrixEnvelope.FromMatrix(child);
        var rootErrors = new double[16];
        rootErrors[0] = .125;
        var output = new SceneHierarchyOutputTransform(SceneAffineMatrixEnvelope.FromMatrix(ideal),
            SceneAffineMatrixEnvelope.FromMatrix(actual), rootErrors);
        Array.Clear(rootErrors);
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, rootEnvelope, 0, [rootEnvelope], SceneWorldComposition.Granny1Pc53),
            new(0, childEnvelope, 0, [childEnvelope], SceneWorldComposition.Granny1Pc53)
        ];
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, TestContext.Current.CancellationToken);
        var source = SceneGrannySrtMath.ComposeWorld(child, root);
        var target = child * root * actual;
        var sourceOutput = (double)source.M41 * ideal.M11;
        Assert.Equal(.125, output.MaximumRootComponentErrors[0]);
        Assert.Equal(48d, sourceOutput);
        Assert.Equal(51f, target.M41);
        Assert.All(proof[0].SourceArithmeticErrors, error => Assert.Equal(0d, error));
        Assert.True(proof[0].DestinationErrors[12] >= 2);
        Assert.True(proof[1].DestinationErrors[12] >= 3);
        Assert.True(proof[1].MaximumAbsoluteComponentError >= 3);
        AssertContained(sourceOutput, proof[1].ReferenceWorld.Components[12], proof[1].SourceArithmeticErrors[12]);
        AssertContained(target.M41, proof[1].ReferenceWorld.Components[12], proof[1].DestinationErrors[12]);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(output.MaximumRootComponentErrors)[0] = 9);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(proof[1].SourceDocumentArithmeticErrors)[0] = 9);
    }

    /// <summary>
    ///     A root contract requires all finite affine component errors and cannot infer reconstruction error from
    ///     serialized bits.
    /// </summary>
    [Fact]
    public void InvalidRootContractsAreRejectedBeforeCertification()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var errors = new double[16];
        Assert.Throws<ArgumentNullException>(() => new SceneHierarchyOutputTransform(null!, identity, errors));
        Assert.Throws<ArgumentNullException>(() => new SceneHierarchyOutputTransform(identity, null!, errors));
        Assert.Throws<ArgumentNullException>(() => new SceneHierarchyOutputTransform(identity, identity, null!));
        Assert.Throws<ArgumentException>(() => new SceneHierarchyOutputTransform(identity, identity, new double[15]));
        foreach (var invalid in new[] { -1d, double.NaN, double.PositiveInfinity })
        {
            errors[0] = invalid;
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneHierarchyOutputTransform(identity, identity, errors));
        }

        errors[0] = 0;
        foreach (var index in new[] { 3, 7, 11, 15 })
        {
            errors[index] = double.Epsilon;
            Assert.Throws<ArgumentException>(() => new SceneHierarchyOutputTransform(identity, identity, errors));
            errors[index] = 0;
        }

        var components = identity.Components.ToArray();
        components[0] = Bound.Exact((double)float.MaxValue * 2);
        var outOfFloatRange = new SceneAffineMatrixEnvelope(components);
        errors[0] = (double)float.MaxValue * 2;
        var invalidRoot = new SceneHierarchyOutputTransform(identity, outOfFloatRange, errors);
        var node = new SceneHierarchyConversionNode(null, identity, 0, [identity]);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmeticCertificate.Enclose([node], invalidRoot,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation leaves the ideal and actual root and its immutable error evidence unchanged.</summary>
    [Fact]
    public void CanceledOutputCertificateDoesNotConsumeItsContract()
    {
        var ideal = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var actual = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2.125f));
        var errors = new double[16];
        errors[0] = errors[5] = errors[10] = .125;
        var output = new SceneHierarchyOutputTransform(ideal, actual, errors);
        var node = new SceneHierarchyConversionNode(null, ideal, 0, [ideal]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyArithmeticCertificate.Enclose([node], output, cancellation.Token)).CancellationToken);
        Assert.Same(ideal, output.IdealSourceTransform);
        Assert.Same(actual, output.ActualDestinationRoot);
        Assert.Equal(errors, output.MaximumRootComponentErrors);
    }

    /// <summary>Compares independent arithmetic against the reference and its separately propagated absolute loss.</summary>
    /// <param name="value">The actual source or destination output-space result.</param>
    /// <param name="reference">The exact-real comparison-space interval.</param>
    /// <param name="error">The certified nonnegative execution and conversion error.</param>
    private static void AssertContained(double value, Bound reference, double error)
    {
        Assert.True(double.IsFinite(error));
        Assert.True(error >= 0);
        Assert.InRange(value, Math.BitDecrement(reference.Low - error), Math.BitIncrement(reference.High + error));
    }
}
