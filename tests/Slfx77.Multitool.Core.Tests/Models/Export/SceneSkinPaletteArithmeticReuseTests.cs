// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks transient raw-dot reuse against independent recomputation and incomplete-evidence fallback.</summary>
public sealed class SceneSkinPaletteArithmeticReuseTests
{
    /// <summary>Exported lanes are the independently recomputed raw DP values, with every original product field unchanged.</summary>
    [Fact]
    public void ExportedArithmeticRetainsRawValuesInsteadOfRefinedErrors()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var local = SceneHierarchyArithmetic.Nodes(identity);
        var parent = SceneHierarchyArithmetic.Nodes(identity);
        var expected =
            SceneHierarchyArithmetic.FloatProduct(local, parent, identity, identity, out var expectedRuntime);
        var scratch = new double[16];
        var actual =
            SceneHierarchyArithmetic.FloatProduct(local, parent, identity, identity, out var actualRuntime, scratch);
        Assert.Equal(expected, actual);
        Assert.Equal(expectedRuntime.Components, actualRuntime.Components);
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(SceneHierarchyDotArithmetic.Enclose(local, parent, row, axis), scratch[row * 4 + axis]);
        }

        Assert.Contains(Enumerable.Range(0, 16), lane => scratch[lane] > actual[lane].Error);
        Assert.All(new[] { scratch[3], scratch[7], scratch[11], scratch[15] }, static value => Assert.Equal(0, value));
    }

    /// <summary>
    ///     Joint scratch reuse preserves all scalar, image, position, weight and direction-map fields across changed
    ///     phases.
    /// </summary>
    /// <param name="converted">Adds a signed nonunit output transform without sharing its evidence with the identity case.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompletePaletteAndPointResultsMatchIndependentPreparation(bool converted)
    {
        var token = TestContext.Current.CancellationToken;
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f, -.25f, 2));
        var output = converted ? new SceneHierarchyOutputTransform(root, root, new double[16]) : null;
        Matrix4x4[] binds =
            [Matrix4x4.CreateTranslation(-127.5f, 63.25f, -31.125f), Matrix4x4.CreateScale(.75f, 1.25f, -2)];
        ReadOnlySpan<float> offsets = [0, 64];
        foreach (var offset in offsets)
        {
            var parent = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateRotationZ(.37f) *
                                                              Matrix4x4.CreateTranslation(offset + 8.25f, -2.125f,
                                                                  .5f));
            var child = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateRotationX(-.23f) *
                                                             Matrix4x4.CreateScale(1.5f, .75f, 1.25f) *
                                                             Matrix4x4.CreateTranslation(2, -3, 4));
            var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
            [
                new SceneHierarchyConversionNode(null, parent, 0, [parent]),
                new SceneHierarchyConversionNode(0, child, 0, [child])
            ], output, token);
            var actual = SceneSkinPositionCertificate.Prepare(hierarchy, binds, output, token);
            var expected = IndependentPalette(hierarchy, binds, output);
            for (var joint = 0; joint < actual.JointCount; joint++)
            {
                var a = actual.Joint(joint);
                var e = expected.Joint(joint);
                Assert.Equal(e.Source, a.Source);
                Assert.Equal(e.Destination, a.Destination);
                Assert.Equal(e.SourceRuntime.Components, a.SourceRuntime.Components);
                Assert.Equal(e.DestinationRuntime.Components, a.DestinationRuntime.Components);
                Assert.Equal(e.RuntimeComparisonErrors, a.RuntimeComparisonErrors);
            }

            int[] indices = [0, 1, 0, 1, 0];
            float[] source = [.5f, -.125f, .25f, 0, .375f];
            float[] written = [.625f, -.0625f, .125f, -0f, .3125f];
            Vector3[] points = [Vector3.Zero, new(127.5f, -63.25f, 31.125f)];
            foreach (var point in points)
            {
                AssertEquivalent(SceneSkinPositionCertificate.Enclose(expected, indices, source, written, point, token),
                    SceneSkinPositionCertificate.Enclose(actual, indices, source, written, point, token));
            }
        }
    }

    /// <summary>A source side completed before destination overflow never publishes a partial raw arithmetic pair.</summary>
    [Fact]
    public void FailedDestinationInvalidatesBothScratchRecords()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var large = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue, 1, 1));
        var destinationErrors = new double[16];
        destinationErrors[0] = float.MaxValue;
        var world = new SceneHierarchyNodeError(identity, new double[16], destinationErrors, identity,
            new double[16], identity, large);
        var bind = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var source = Enumerable.Repeat(42d, 16).ToArray();
        var destination = Enumerable.Repeat(42d, 16).ToArray();
        Assert.False(SceneSkinBindError.TryCreate(bind, world, source, destination, out var evidence));
        Assert.Null(evidence);
        Assert.All(source, static value => Assert.True(double.IsNaN(value)));
        Assert.All(destination, static value => Assert.True(double.IsNaN(value)));
        Assert.Equal(SceneSkinPaletteComparison.TryEnclose(bind, world, null),
            SceneSkinPaletteComparison.TryEnclose(bind, world, null, source, destination));
    }

    /// <summary>Malformed or partial scratch reruns both original dot proofs instead of treating missing lanes as zero.</summary>
    /// <param name="sourceInvalid">Selects the side whose scratch is unavailable or malformed.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnavailableScratchUsesTheUnchangedComparisonFallback(bool sourceInvalid)
    {
        var token = TestContext.Current.CancellationToken;
        var image = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateRotationY(.31f) *
                                                         Matrix4x4.CreateTranslation(7, -3, 2));
        var world = SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, image, 0, [image])], token)[0];
        var bind = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(-17, 13, -5));
        var source = new double[16];
        var destination = new double[16];
        Assert.True(SceneSkinBindError.TryCreate(bind, world, source, destination, out _));
        var expected = SceneSkinPaletteComparison.TryEnclose(bind, world, null);
        Assert.NotNull(expected);
        for (var variant = 0; variant < 6; variant++)
        {
            var invalid = (sourceInvalid ? source : destination).ToArray();
            switch (variant)
            {
                case 0: invalid = []; break;
                case 1: invalid = invalid[..15]; break;
                case 2: invalid[0] = double.NaN; break;
                case 3: invalid[8] = double.PositiveInfinity; break;
                case 4: invalid[12] = -1; break;
                default: invalid[15] = 1; break;
            }

            Assert.Equal(expected, SceneSkinPaletteComparison.TryEnclose(bind, world, null,
                sourceInvalid ? invalid : source, sourceInvalid ? destination : invalid));
        }
    }

    /// <summary>Original product overflow and public cancellation remain mandatory before scratch or palette publication.</summary>
    [Fact]
    public void OriginalAdmissionAndCancellationStillRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var large = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue, 1, 1));
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var scratch = Enumerable.Repeat(42d, 16).ToArray();
        Assert.Throws<NotSupportedException>(() => SceneHierarchyArithmetic.FloatProduct(
            SceneHierarchyArithmetic.Nodes(large), SceneHierarchyArithmetic.Nodes(scale), identity, identity, out _,
            scratch));
        Assert.All(scratch, static value => Assert.True(double.IsNaN(value)));
        // An unmultiplied finite root is valid evidence. Construct it directly so the asserted failure
        // belongs to the subsequent inverse-bind palette multiplication, not hierarchy preparation.
        SceneHierarchyNodeError[] world =
            [new(large, new double[16], new double[16], large, new double[16], large, large)];
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Prepare(world,
            [Matrix4x4.CreateScale(2)], cancellationToken: token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Prepare(world,
            [Matrix4x4.Identity], cancellationToken: canceled.Token));
    }

    /// <summary>Builds the original path with independently recomputed palette comparison rather than shared scratch.</summary>
    /// <param name="hierarchy">Complete joint evidence for one phase.</param>
    /// <param name="binds">Unchanged exact stored binds.</param>
    /// <param name="output">The phase's matching output context.</param>
    /// <returns>A control retaining the previous computation path.</returns>
    private static SceneSkinPositionPalette IndependentPalette(IReadOnlyList<SceneHierarchyNodeError> hierarchy,
        Matrix4x4[] binds, SceneHierarchyOutputTransform? output)
    {
        var joints = new SceneSkinPositionJoint[hierarchy.Count];
        for (var index = 0; index < joints.Length; index++)
        {
            var world = hierarchy[index];
            var bind = SceneAffineMatrixEnvelope.FromMatrix(binds[index]);
            var left = SceneHierarchyArithmetic.Nodes(bind);
            var source = SceneHierarchyArithmetic.FloatProduct(left,
                SceneHierarchyArithmetic.Nodes(world.SourceDocumentWorld, world.SourceDocumentArithmeticErrors),
                bind, world.SourceDocumentRuntimeWorld, out var sourceRuntime);
            var destination = SceneHierarchyArithmetic.FloatProduct(left,
                SceneHierarchyArithmetic.Nodes(world.ReferenceWorld, world.DestinationErrors),
                bind, world.DestinationRuntimeWorld, out var destinationRuntime);
            Assert.True(SceneSkinBindError.TryCreate(bind, world, out var bindError));
            joints[index] = new SceneSkinPositionJoint(source, destination, sourceRuntime, destinationRuntime,
                bindError,
                SceneSkinPaletteComparison.TryEnclose(bind, world, output));
        }

        return new SceneSkinPositionPalette(joints, output);
    }

    /// <summary>Compares every public point and linear-map field affected by prepared palette evidence.</summary>
    /// <param name="expected">Independently recomputed control.</param>
    /// <param name="actual">Scratch-reusing result.</param>
    private static void AssertEquivalent(SceneSkinPositionError expected, SceneSkinPositionError actual)
    {
        Assert.Equal(expected.Position.ReferencePosition, actual.Position.ReferencePosition);
        Assert.Equal(expected.Position.SourceArithmeticErrors, actual.Position.SourceArithmeticErrors);
        Assert.Equal(expected.Position.DestinationErrors, actual.Position.DestinationErrors);
        Assert.Equal(expected.Position.MaximumAbsoluteAxisErrors, actual.Position.MaximumAbsoluteAxisErrors);
        Assert.Equal(expected.MaximumEuclideanDisplacement, actual.MaximumEuclideanDisplacement);
        Assert.Equal(expected.WeightConversionAxisErrors, actual.WeightConversionAxisErrors);
        Assert.Equal(expected.LinearMap.SourceDocumentReference.Components,
            actual.LinearMap.SourceDocumentReference.Components);
        Assert.Equal(expected.LinearMap.Reference.Components, actual.LinearMap.Reference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentErrors, actual.LinearMap.SourceDocumentErrors);
        Assert.Equal(expected.LinearMap.SourceArithmeticErrors, actual.LinearMap.SourceArithmeticErrors);
        Assert.Equal(expected.LinearMap.DestinationErrors, actual.LinearMap.DestinationErrors);
    }
}
