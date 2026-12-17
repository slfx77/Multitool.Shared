// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks bounded stored-value shading measurements independently of renderer-wide material admission.</summary>
public sealed class ModelGltfVertexShadingTests
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 4, 2);

    /// <summary>An asymmetric dark ramp exceeds one display byte and its measurement includes actual emitted FLOAT rounding.</summary>
    [Fact]
    public void AsymmetricDarkRampExceedsBoundUsingActualEmittedColors()
    {
        Vector4[] source = [new(0.1f, 0.5f, 0.9f, 1), new(0.2f, 0.04f, 0.8f, 1), new(0.8f, 0.2f, 0.07f, 1)];
        byte[] pixels = [26, 128, 230, 255, 64, 8, 200, 255, 230, 255, 1, 255];
        var primitive = Primitive(source);
        var sourceBytes = primitive.Attributes[0].CopyContent();
        var emitted = ModelGltfVertexColors.Apply(primitive, 4, 2, TestContext.Current.CancellationToken).Colors!;

        var row = ModelGltfVertexShading.Apply(primitive, new DecodedImage(3, 1, pixels), Target,
            TestContext.Current.CancellationToken);

        Assert.NotNull(row);
        Assert.Equal(Target, row.Target);
        Assert.Equal(ModelGltfVertexColors.ShadingFeatureId, row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("colors.shading-over-bound", row.ReasonCode);
        Assert.True(row.Bounds!.ObservedError > 1d / 255);
        Assert.Equal(ReferenceMaximum(source, emitted, pixels), row.Bounds.ObservedError!.Value, 14);
        Assert.Equal(sourceBytes, primitive.Attributes[0].CopyContent());
        Assert.Contains("Texture filtering, vertex interpolation, lighting, material factors", row.Description,
            StringComparison.Ordinal);
    }

    /// <summary>White colors, a zero texture and the absent-texture white identity all stay inside the measured bound.</summary>
    /// <param name="identity">Zero selects white colors, one selects black texture, and two selects no texture.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void MultiplicationIdentitiesRemainWithinBound(int identity)
    {
        var colors = identity == 0
            ? Enumerable.Repeat(Vector4.One, 3).ToArray()
            :
            [
                new Vector4(0.1f, 0.333f, 0.9f, 0.4f), new Vector4(0.04f, 0.2f, 0.8f, 0.2f),
                new Vector4(0.8f, 0.2f, 0.05f, 1)
            ];
        var texture = identity switch
        {
            0 => new DecodedImage(2, 1, new byte[] { 1, 32, 200, 55, 128, 25, 255, 255 }),
            1 => new DecodedImage(1, 1, new byte[] { 0, 0, 0, 127 }),
            _ => null
        };

        var row = ModelGltfVertexShading.Apply(Primitive(colors), texture, Target,
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelFidelityOutcome.Approximated, row!.Outcome);
        Assert.Equal("colors.shading-within-bound", row.ReasonCode);
        Assert.True(row.Bounds!.IsWithinLimit);
        Assert.InRange(row.Bounds.ObservedError!.Value, 0, 0.000001);
        Assert.Equal("stored-value-rgb-multiplication", row.Bounds.Domain);
        Assert.Equal("normalized-display-channel", row.Bounds.Unit);
    }

    /// <summary>A dark red texture byte cannot incorrectly multiply a green source color when green contains only white.</summary>
    [Fact]
    public void TextureValueSetsRemainSeparatedByChannel()
    {
        var primitive = Primitive(Enumerable.Repeat(new Vector4(0, 0.1f, 1, 1), 3).ToArray());
        var separated = new DecodedImage(2, 1, new byte[] { 26, 255, 255, 255, 64, 255, 255, 0 });
        var crossedControl = new DecodedImage(1, 1, new byte[] { 255, 26, 255, 255 });

        var row = ModelGltfVertexShading.Apply(primitive, separated, Target, TestContext.Current.CancellationToken);
        var control =
            ModelGltfVertexShading.Apply(primitive, crossedControl, Target, TestContext.Current.CancellationToken);

        Assert.Equal(ModelFidelityOutcome.Approximated, row!.Outcome);
        Assert.InRange(row.Bounds!.ObservedError!.Value, 0, 0.000001);
        Assert.Equal(ModelFidelityOutcome.Degraded, control!.Outcome);
        Assert.True(control.Bounds!.ObservedError > ModelGltfVertexShading.MaximumDisplayError);
    }

    /// <summary>The explicit point mapping excludes an unused dark tuple and preserves repeated split-vertex identity.</summary>
    [Fact]
    public void PointDomainUsesOnlyActuallyMappedSourceValues()
    {
        Vector4[] points = [Vector4.One, new(0.1f, 0.1f, 0.1f, 1), new(0, 0, 0, 1)];
        var stream = FloatStream(points, SceneColorSpace.Srgb, SceneAttributeDomain.Point);
        var primitive = new ScenePrimitive("points", Vertices(3), [0, 1, 2])
        {
            Attributes = [stream], PrimaryColorAttributeIndex = 0, PointIndices = new ScenePointIndices(3, [0, 0, 2])
        };

        var row = ModelGltfVertexShading.Apply(primitive, new DecodedImage(1, 1, new byte[] { 26, 26, 26, 255 }),
            Target, TestContext.Current.CancellationToken);

        Assert.Equal(ModelFidelityOutcome.Approximated, row!.Outcome);
        Assert.InRange(row.Bounds!.ObservedError!.Value, 0, 0.000001);
        Assert.Equal(Vector4.One, ModelGltfVertexColors.ReadSourceColor(primitive, 1));
        Assert.Equal(new Vector4(0, 0, 0, 1), ModelGltfVertexColors.ReadSourceColor(primitive, 2));
    }

    /// <summary>Absent primary binding retains legacy behavior instead of inferring a stream from its name.</summary>
    [Fact]
    public void LegacyColorsHaveNoNewShadingRow()
    {
        var primitive = new ScenePrimitive("legacy", Vertices(3), [0, 1, 2])
            { Attributes = [FloatStream([Vector4.One, Vector4.One, Vector4.One], SceneColorSpace.Unknown)] };

        Assert.Null(ModelGltfVertexShading.Apply(primitive, null, Target, TestContext.Current.CancellationToken));
    }

    /// <summary>Linear source storage does not invent a gamma-space comparison or claim material-wide exactness.</summary>
    [Fact]
    public void LinearColorsReportThatTheGammaComparisonDoesNotApply()
    {
        var primitive = Primitive(Enumerable.Repeat(new Vector4(0.1f, 0.5f, 0.9f, 1), 3).ToArray(),
            SceneColorSpace.Linear);
        var row = ModelGltfVertexShading.Apply(primitive, new DecodedImage(1, 1, new byte[] { 26, 64, 128, 255 }),
            Target, TestContext.Current.CancellationToken);

        Assert.Equal(ModelFidelityOutcome.Metadata, row!.Outcome);
        Assert.Null(row.Bounds);
        Assert.Equal("colors.shading-linear-source", row.ReasonCode);
        Assert.Contains("no gamma-space multiplication comparison applies", row.Description, StringComparison.Ordinal);
    }

    /// <summary>Clipped output has no invented shading bound even when only alpha required clipping.</summary>
    /// <param name="space">The declared source transfer function.</param>
    /// <param name="alphaOnly">Whether RGB remains in range and only alpha requires output clipping.</param>
    [Theory]
    [InlineData(SceneColorSpace.Srgb, false)]
    [InlineData(SceneColorSpace.Srgb, true)]
    [InlineData(SceneColorSpace.Linear, false)]
    [InlineData(SceneColorSpace.Linear, true)]
    public void ClippedSourceHasExplicitUnmeasuredShadingLoss(SceneColorSpace space, bool alphaOnly)
    {
        var color = alphaOnly ? new Vector4(0.5f, 0.5f, 0.5f, -0.25f) : new Vector4(16, -0.01f, 0.5f, 1);
        var primitive = Primitive([color, color, color], space);
        var row = ModelGltfVertexShading.Apply(primitive,
            new DecodedImage(1, 1, new byte[] { 26, 64, 128, 255 }), Target, TestContext.Current.CancellationToken);

        Assert.Equal(ModelFidelityOutcome.Degraded, row!.Outcome);
        Assert.Equal("colors.shading-clipped-source", row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.False(row.IsPending);
        Assert.Equal(color, ModelGltfVertexColors.ReadSourceColor(primitive, 0));
    }

    /// <summary>
    ///     Unknown space and unnormalized integer storage degrade explicitly instead of borrowing legacy placeholder
    ///     colors.
    /// </summary>
    [Fact]
    public void UnsupportedSourceInterpretationsHaveNoFabricatedMeasurement()
    {
        var unknown = Primitive([Vector4.One, Vector4.One, Vector4.One], SceneColorSpace.Unknown);
        var integer = new ScenePrimitive("unnormalized", Vertices(3), [0, 1, 2])
        {
            Attributes =
            [
                new SceneAttributeStream("COLOR_0", "COLOR", SceneAttributeDomain.Vertex,
                    SceneAttributeComponentType.UInt8, 4, 3, new byte[12], colorSpace: SceneColorSpace.Srgb)
            ],
            PrimaryColorAttributeIndex = 0
        };
        foreach (var primitive in new[] { unknown, integer })
        {
            var row = ModelGltfVertexShading.Apply(primitive, null, Target, TestContext.Current.CancellationToken);
            Assert.Equal(ModelFidelityOutcome.Degraded, row!.Outcome);
            Assert.Equal("colors.shading-source-unsupported", row.ReasonCode);
            Assert.Null(row.Bounds);
        }
    }

    /// <summary>An oversized distinct-value pair domain returns a work limitation before claiming any observed bound.</summary>
    [Fact]
    public void PairWorkCeilingLeavesTheMeasurementExplicitlyUnavailable()
    {
        var count = checked((int)(ModelGltfVertexShading.MaximumPairEvaluations / (3 * 256) + 1));
        var primitive = Primitive(Enumerable.Repeat(Vector4.One, count).ToArray());
        var pixels = new byte[256 * 4];
        for (var value = 0; value < 256; value++)
        {
            pixels[value * 4] = pixels[value * 4 + 1] = pixels[value * 4 + 2] = (byte)value;
            pixels[value * 4 + 3] = 255;
        }

        var row = ModelGltfVertexShading.Apply(primitive, new DecodedImage(256, 1, pixels), Target,
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelFidelityOutcome.Degraded, row!.Outcome);
        Assert.Equal("colors.shading-work-budget", row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Contains("No measured error is asserted", row.Description, StringComparison.Ordinal);
    }

    /// <summary>Cancellation precedes measurement and the legacy fast path, while a nonprimitive target is rejected.</summary>
    [Fact]
    public void CancellationAndTargetAdmissionDoNotProducePartialRows()
    {
        var primitive = Primitive([Vector4.One, Vector4.One, Vector4.One]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfVertexShading.Apply(primitive, null, Target, cancellation.Token));
        var legacy = new ScenePrimitive("legacy", Vertices(3), [0, 1, 2]);
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfVertexShading.Apply(legacy, null, Target, cancellation.Token));
        Assert.Throws<ArgumentException>(() => ModelGltfVertexShading.Apply(primitive, null,
            new SceneElementRef(SceneElementKind.Image, 0), TestContext.Current.CancellationToken));
    }

    /// <summary>Computes an independent direct all-pixel reference using the lowerer's actual emitted FLOAT values.</summary>
    /// <param name="source">The literal source-space fixture colors.</param>
    /// <param name="emitted">The independently obtained emitted linear FLOAT colors.</param>
    /// <param name="pixels">Actual RGBA8 texture samples.</param>
    /// <returns>The maximum matching-channel normalized display discrepancy.</returns>
    private static double ReferenceMaximum(Vector4[] source, IReadOnlyList<Vector4> emitted, byte[] pixels)
    {
        double maximum = 0;
        for (var vertex = 0; vertex < source.Length; vertex++)
        for (var offset = 0; offset < pixels.Length; offset += 4)
        for (var channel = 0; channel < 3; channel++)
        {
            var texture = pixels[offset + channel] / 255d;
            var linear = texture <= 0.04045 ? texture / 12.92 : Math.Pow((texture + 0.055) / 1.055, 2.4);
            var product = linear * emitted[vertex][channel];
            var display = product <= 0.0031308 ? product * 12.92 : 1.055 * Math.Pow(product, 1 / 2.4) - 0.055;
            maximum = Math.Max(maximum, Math.Abs(display - texture * source[vertex][channel]));
        }

        return maximum;
    }

    /// <summary>Builds explicit Float32 source colors independently of opaque legacy vertex placeholders.</summary>
    /// <param name="colors">One literal source color per vertex.</param>
    /// <param name="space">The declared transfer function.</param>
    /// <returns>A primitive whose original primary stream remains immutable during measurement.</returns>
    private static ScenePrimitive Primitive(Vector4[] colors, SceneColorSpace space = SceneColorSpace.Srgb)
    {
        return new ScenePrimitive("source", Vertices(colors.Length), [])
            { Attributes = [FloatStream(colors, space)], PrimaryColorAttributeIndex = 0 };
    }

    /// <summary>Creates geometry placeholders in the exact requested vertex domain without interpreting their color field.</summary>
    /// <param name="count">The positive fixture vertex count.</param>
    /// <returns>Fresh immutable-value vertex storage for source-domain tests.</returns>
    private static SceneVertex[] Vertices(int count)
    {
        return Enumerable.Repeat(
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero), count).ToArray();
    }

    /// <summary>Encodes literal source colors as little-endian Float32 tuples with explicit color-space and domain metadata.</summary>
    /// <param name="colors">The original vertex or point values.</param>
    /// <param name="space">The declared source transfer function.</param>
    /// <param name="domain">The explicitly selected vertex or point domain.</param>
    /// <returns>An immutable attribute stream without numeric conversion.</returns>
    private static SceneAttributeStream FloatStream(Vector4[] colors, SceneColorSpace space,
        SceneAttributeDomain domain = SceneAttributeDomain.Vertex)
    {
        var bytes = new byte[colors.Length * 16];
        for (var index = 0; index < colors.Length; index++)
        for (var channel = 0; channel < 4; channel++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * 16 + channel * 4), colors[index][channel]);
        }

        return new SceneAttributeStream("same-label", "explicit", domain, SceneAttributeComponentType.Float32,
            4, colors.Length, bytes, colorSpace: space, colorSpaceProvenance: SceneValueProvenance.Authored);
    }
}
