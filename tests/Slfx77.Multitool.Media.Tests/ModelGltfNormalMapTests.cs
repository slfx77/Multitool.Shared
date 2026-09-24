// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks normal convention conversion and exact companion packing without changing reader-owned pixels.</summary>
public sealed class ModelGltfNormalMapTests
{
    /// <summary>Distinct pixel components expose wrong channels, wrong direction and unintended source writes.</summary>
    [Fact]
    public void DownGreenAndScalarPackingPreserveSourcePixelsAndFeatureIdentity()
    {
        byte[] originalNormal = [1, 0, 3, 99, 4, 255, 6, 88, 7, 128, 9, 77];
        byte[] originalScalar = [19, 20, 21, 22, 29, 30, 31, 32, 39, 40, 41, 42];
        var normalBytes = (byte[])originalNormal.Clone();
        var scalarBytes = (byte[])originalScalar.Clone();
        var plan = ModelGltfNormalMaps.Plan(7, new(0, 1),
            new(SceneNormalGreen.Down, SceneValueProvenance.ReverseEngineered, "fixture convention"),
            new SceneTextureBinding(2, 1), cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.True(plan.RequiresPixelChanges);
        Assert.True(plan.Fidelity.Single(row => row.FeatureId == "normal-map/specular-alpha").IsPending);
        var result = ModelGltfNormalMaps.Apply(plan, new(3, 1, normalBytes), new(3, 1, scalarBytes),
            maximumWorkingBytes: 36, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 1, 255, 3, 19, 4, 0, 6, 29, 7, 127, 9, 39 }, result.Image.Pixels.ToArray());
        Assert.Equal(originalNormal, normalBytes);
        Assert.Equal(originalScalar, scalarBytes);
        Assert.Equal(plan.Fidelity.Select(row => (row.Target, row.FeatureId)),
            result.Fidelity.Select(row => (row.Target, row.FeatureId)));
        Assert.All(result.Fidelity, row => Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome));
        normalBytes[0] = 255;
        scalarBytes[0] = 255;
        Assert.Equal(1, result.Image.Pixels.Span[0]);
        Assert.Equal(19, result.Image.Pixels.Span[3]);
    }

    /// <summary>All explicit channel and constant selections are copied without a transfer function.</summary>
    /// <param name="channel">The reader's selected scalar source.</param>
    /// <param name="expected">The exact packed alpha byte.</param>
    [Theory]
    [InlineData(SceneTextureChannel.Red, 11)]
    [InlineData(SceneTextureChannel.Green, 53)]
    [InlineData(SceneTextureChannel.Blue, 107)]
    [InlineData(SceneTextureChannel.Alpha, 197)]
    [InlineData(SceneTextureChannel.Zero, 0)]
    [InlineData(SceneTextureChannel.One, 255)]
    public void ScalarChannelUsesTheDeclaredByte(SceneTextureChannel channel, int expected)
    {
        var plan = ModelGltfNormalMaps.Plan(0, new(0, 0), Up(), new SceneTextureBinding(1, 0), channel,
            TestContext.Current.CancellationToken);
        var result = ModelGltfNormalMaps.Apply(plan, Pixel(127, 128, 255, 99), Pixel(11, 53, 107, 197),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 127, 128, 255, (byte)expected }, result.Image.Pixels.ToArray());
    }

    /// <summary>Known positive green with no companion permits the caller to retain its original encoded PNG.</summary>
    [Fact]
    public void NoPixelChangesAreRequiredForPositiveGreenWithoutCompanion()
    {
        var plan = ModelGltfNormalMaps.Plan(0, new(0, 0), Up(),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(plan.RequiresPixelChanges);
        Assert.Equal(ModelFidelityOutcome.Exact, Assert.Single(plan.Fidelity).Outcome);
        var result = ModelGltfNormalMaps.Apply(plan, Pixel(13, 42, 101, 177), maximumWorkingBytes: 8,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 13, 42, 101, 177 }, result.Image.Pixels.ToArray());
    }

    /// <summary>A missing source convention stays visibly unverified despite successful pixel preparation.</summary>
    [Fact]
    public void UnknownInterpretationDoesNotBecomeExactAfterApplication()
    {
        var plan = ModelGltfNormalMaps.Plan(0, new(0, 0), null,
            cancellationToken: TestContext.Current.CancellationToken);
        var result = ModelGltfNormalMaps.Apply(plan, Pixel(1, 2, 3, 4),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ModelFidelityOutcome.Degraded, Assert.Single(plan.Fidelity).Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, Assert.Single(result.Fidelity).Outcome);
        Assert.Contains("Unknown", result.Fidelity[0].Description, StringComparison.Ordinal);
    }

    /// <summary>An assumed direction permits the design's stated conversion while retaining the assumption in its report.</summary>
    [Fact]
    public void AssumedConventionIsExplicitInConversionEvidence()
    {
        var plan = ModelGltfNormalMaps.Plan(0, new(0, 0),
            new(SceneNormalGreen.Down, SceneValueProvenance.Assumed, "Pending engine check"),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ModelFidelityOutcome.Converted, Assert.Single(plan.Fidelity).Outcome);
        Assert.Contains("Assumed", plan.Fidelity[0].Description, StringComparison.Ordinal);
    }

    /// <summary>Different sampled images may pack together only when their complete sampling operations agree.</summary>
    /// <param name="difference">Which part of the companion's sampling domain differs.</param>
    [Theory]
    [InlineData("sampler")]
    [InlineData("coordinates")]
    [InlineData("offset")]
    [InlineData("scale")]
    [InlineData("rotation")]
    public void IncompatibleSamplingIsExplicitAndCannotBeApplied(string difference)
    {
        var companion = difference switch
        {
            "sampler" => new SceneTextureBinding(1, 1),
            "coordinates" => new SceneTextureBinding(1, 0) { TextureCoordinateSet = 1 },
            "offset" => new SceneTextureBinding(1, 0) { Transform = new(new(0.01f, 0), Vector2.One) },
            "scale" => new SceneTextureBinding(1, 0) { Transform = new(Vector2.Zero, new(2, 1)) },
            _ => new SceneTextureBinding(1, 0) { Transform = new(Vector2.Zero, Vector2.One, 0.1f) }
        };
        var plan = ModelGltfNormalMaps.Plan(0, new(0, 0), Up(), companion,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(plan.IsSupported);
        Assert.Equal(ModelFidelityOutcome.Degraded,
            plan.Fidelity.Single(row => row.FeatureId == "normal-map/specular-alpha").Outcome);
        Assert.Throws<NotSupportedException>(() => ModelGltfNormalMaps.Apply(plan, Pixel(1, 2, 3, 4),
            Pixel(5, 6, 7, 8), cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>An explicit identity transform and an effective coordinate override retain the same sampled domain.</summary>
    [Fact]
    public void EquivalentEffectiveCoordinateDomainsAreAdmitted()
    {
        var normal = new SceneTextureBinding(0, 2) { TextureCoordinateSet = 3 };
        var companion = new SceneTextureBinding(1, 2)
        {
            TextureCoordinateSet = 7,
            Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 3 }
        };
        var plan = ModelGltfNormalMaps.Plan(0, normal, Up(), companion,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported);
    }

    /// <summary>A mismatch is rejected rather than stretching one source or inventing companion samples.</summary>
    [Fact]
    public void PixelDimensionsMustAgree()
    {
        var plan = MergePlan();
        Assert.Throws<NotSupportedException>(() => ModelGltfNormalMaps.Apply(plan, Pixel(1, 2, 3, 4),
            new(2, 1, new byte[8]), cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The companion cannot be silently discarded or invented after metadata planning.</summary>
    [Fact]
    public void CompanionPresenceMustMatchPlan()
    {
        var none = ModelGltfNormalMaps.Plan(0, new(0, 0), Up(),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() => ModelGltfNormalMaps.Apply(none, Pixel(1, 2, 3, 4),
            Pixel(1, 2, 3, 4), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => ModelGltfNormalMaps.Apply(MergePlan(), Pixel(1, 2, 3, 4),
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The budget includes both retained inputs and the output and is inclusive at the exact boundary.</summary>
    [Fact]
    public void AdmissionCountsSimultaneousPixelMemory()
    {
        var plan = MergePlan();
        var input = Pixel(1, 2, 3, 4);
        Assert.Throws<InvalidDataException>(() => ModelGltfNormalMaps.Apply(plan, input, input,
            maximumWorkingBytes: 11, cancellationToken: TestContext.Current.CancellationToken));
        Assert.NotNull(ModelGltfNormalMaps.Apply(plan, input, input, maximumWorkingBytes: 12,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Already canceled work exits before returning a plan or output pixels.</summary>
    [Fact]
    public void CancellationPreventsPreparation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfNormalMaps.Plan(0, new(0, 0), Up(),
            cancellationToken: cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfNormalMaps.Apply(MergePlan(),
            Pixel(1, 2, 3, 4), Pixel(5, 6, 7, 8), cancellationToken: cancellation.Token));
    }

    /// <summary>Invalid binding identities and nonfinite transforms cannot pass pure admission.</summary>
    [Fact]
    public void InvalidBindingMetadataIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfNormalMaps.Plan(0, new(-1, 0), Up(),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfNormalMaps.Plan(0, new(0, -1), Up(),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => ModelGltfNormalMaps.Plan(0,
            new(0, 0) { Transform = new(Vector2.Zero, Vector2.One, float.NaN) }, Up(),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfNormalMaps.Plan(0, new(0, 0), Up(),
            channel: (SceneTextureChannel)99, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a source convention established for these synthetic samples.</summary>
    /// <returns>An authored positive-green declaration.</returns>
    private static SceneNormalGreenConvention Up() => new(SceneNormalGreen.Up, SceneValueProvenance.Authored);

    /// <summary>Creates one exact-domain companion-packing plan.</summary>
    /// <returns>An admitted plan with its pixel merge pending.</returns>
    private static ModelGltfNormalMapPlan MergePlan() => ModelGltfNormalMaps.Plan(0, new(0, 0), Up(),
        new SceneTextureBinding(1, 0), cancellationToken: TestContext.Current.CancellationToken);

    /// <summary>Creates one independently allocated data pixel.</summary>
    /// <param name="r">The red byte.</param>
    /// <param name="g">The green byte.</param>
    /// <param name="b">The blue byte.</param>
    /// <param name="a">The alpha byte.</param>
    /// <returns>A one-pixel RGBA8 image.</returns>
    private static DecodedImage Pixel(byte r, byte g, byte b, byte a) => new(1, 1, new byte[] { r, g, b, a });
}
