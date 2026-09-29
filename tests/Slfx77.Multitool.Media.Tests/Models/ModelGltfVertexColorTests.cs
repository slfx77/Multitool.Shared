using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks explicit primary-color lowering and keeps storage conversion independent from unmeasured shading error.</summary>
public sealed class ModelGltfVertexColorTests
{
    /// <summary>
    ///     An asymmetric byte ramp uses the selected ordinal, applies sRGB only to RGB and leaves source buffers
    ///     unchanged.
    /// </summary>
    [Fact]
    public void SrgbByteColorsUseActualSourceTuplesAndKeepShadingPending()
    {
        byte[] bytes = [0, 10, 128, 64, 255, 64, 32, 128, 32, 200, 17, 255];
        var selected = Bytes(bytes, SceneColorSpace.Srgb);
        var decoy = Bytes(new byte[12], SceneColorSpace.Srgb);
        var primitive = Primitive([decoy, selected], 1);

        var plan = ModelGltfVertexColors.Plan(primitive, 4, 7, TestContext.Current.CancellationToken);
        var applied = ModelGltfVertexColors.Apply(primitive, 4, 7, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Null(plan.Colors);
        Assert.Equal(1, applied.SourceAttributeIndex);
        Assert.Equal(SceneColorEncoding.FloatingPoint, applied.ColorEncoding);
        Near(new Vector4(0, 0.003035270f, 0.21586050f, 64 / 255f), applied.Colors![0]);
        Near(new Vector4(1, 0.051269458f, 0.014443844f, 128 / 255f), applied.Colors[1]);
        Assert.NotEqual(128 / 255f, applied.Colors[0].Z);
        Assert.Equal(bytes, selected.CopyContent());
        Assert.All(primitive.Vertices, vertex => Assert.Equal(Vector4.One, vertex.Color));
        Assert.Equal(plan.Fidelity, applied.Fidelity);
        Assert.Equal(ModelFidelityOutcome.Converted, applied.StorageFidelity!.Outcome);
        Assert.Equal(new SceneElementRef(SceneElementKind.Primitive, 4, 7), applied.StorageFidelity.Target);
        Assert.Equal(ModelGltfVertexColors.ShadingFeatureId, applied.ShadingFidelity!.FeatureId);
        Assert.Null(applied.ShadingFidelity.Outcome);
        Assert.Null(applied.ShadingFidelity.Bounds);
        Assert.Throws<NotSupportedException>(() => ((IList<Vector4>)applied.Colors)[0] = Vector4.Zero);
    }

    /// <summary>Float32 sources use the same sRGB curve, including its linear toe, while their alpha bits retain their value.</summary>
    [Fact]
    public void SrgbFloatColorsUseTheSameRuleWithoutTransformingAlpha()
    {
        var stream = Floats(new Vector4(0.04045f, 0.5f, 1, 0.25f), SceneColorSpace.Srgb);
        var result = ModelGltfVertexColors.Apply(Primitive([stream]), 0, 0, TestContext.Current.CancellationToken);

        Near(new Vector4(0.003130805f, 0.21404114f, 1, 0.25f), result.Colors![0]);
        Assert.Equal("colors.srgb-float32", result.StorageFidelity!.ReasonCode);
    }

    /// <summary>A declared linear stream is not accidentally gamma-corrected or inferred to be sRGB from its labels.</summary>
    [Fact]
    public void DeclaredLinearFloatColorsRemainLinear()
    {
        var original = new Vector4(0.1f, 0.2f, 0.3f, 0.4f);
        var result = ModelGltfVertexColors.Apply(Primitive([Floats(original, SceneColorSpace.Linear)]), 0, 0,
            TestContext.Current.CancellationToken);

        Assert.All(result.Colors!, color => Assert.Equal(original, color));
        Assert.Equal("colors.linear-float32", result.StorageFidelity!.ReasonCode);
        Assert.Null(result.ShadingFidelity!.Outcome);
    }

    /// <summary>Three-component source colors supply opaque alpha independently of the legacy vertex placeholder.</summary>
    [Fact]
    public void RgbTuplesSupplyOpaqueAlpha()
    {
        var stream = new SceneAttributeStream("not-a-color-name", "arbitrary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 3, 3, new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255 },
            true, SceneColorSpace.Linear);
        var result = ModelGltfVertexColors.Apply(Primitive([stream]), 0, 0, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { new Vector4(1, 0, 0, 1), new Vector4(0, 1, 0, 1), new Vector4(0, 0, 1, 1) },
            result.Colors);
    }

    /// <summary>Point-domain tuples expand through the explicit vertex mapping, including repeated split vertices.</summary>
    [Fact]
    public void PointColorIdentityExpandsThroughPointIndices()
    {
        var stream = new SceneAttributeStream("duplicate", "arbitrary", SceneAttributeDomain.Point,
            SceneAttributeComponentType.UInt8, 3, 3, new byte[] { 255, 0, 0, 0, 0, 255, 0, 255, 0 },
            true, SceneColorSpace.Linear);
        var vertices = Vertices();
        vertices[1] = vertices[0];
        var primitive = new ScenePrimitive("primitive", vertices, [0, 1, 2])
        {
            Attributes = [stream], PrimaryColorAttributeIndex = 0, PointIndices = new ScenePointIndices(3, [1, 1, 0])
        };

        var result = ModelGltfVertexColors.Apply(primitive, 2, 3, TestContext.Current.CancellationToken);

        Assert.Equal(new[] { new Vector4(0, 0, 1, 1), new Vector4(0, 0, 1, 1), new Vector4(1, 0, 0, 1) },
            result.Colors);
        Assert.Equal(3, primitive.PointIndices.PointCount);
        int[] expectedPointIndices = [1, 1, 0];
        Assert.Equal(expectedPointIndices, primitive.PointIndices.Values);
    }

    /// <summary>Unknown color space is an explicit unsupported interpretation with no guessed colors or exact fidelity claim.</summary>
    [Fact]
    public void UnknownColorSpaceCannotProduceLinearColors()
    {
        var primitive = Primitive([Bytes(new byte[12], SceneColorSpace.Unknown)]);
        var plan = ModelGltfVertexColors.Plan(primitive, 0, 0, TestContext.Current.CancellationToken);
        var result = ModelGltfVertexColors.Apply(primitive, 0, 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.False(result.IsSupported);
        Assert.Equal("colors.space-unknown", result.LimitationCode);
        Assert.Null(result.Colors);
        Assert.Equal(ModelFidelityOutcome.Degraded, result.StorageFidelity!.Outcome);
        Assert.Null(result.ShadingFidelity!.Outcome);
    }

    /// <summary>A color-looking name never supplies a primary binding when the adapter leaves the ordinal unspecified.</summary>
    [Fact]
    public void NullPrimaryBindingRetainsLegacyBehaviorWithoutGuessing()
    {
        var stream = new SceneAttributeStream("COLOR_0", "COLOR", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3, new byte[12], true, SceneColorSpace.Srgb);
        var primitive = Primitive([stream], null);
        var result = ModelGltfVertexColors.Apply(primitive, 0, 0, TestContext.Current.CancellationToken);

        Assert.True(result.IsSupported);
        Assert.Null(result.SourceAttributeIndex);
        Assert.Null(result.Colors);
        Assert.Empty(result.Fidelity);
        Assert.Equal(SceneColorEncoding.UnsignedByteNormalized, result.ColorEncoding);
    }

    /// <summary>Nonfinite Float32 values remain unsupported rather than receiving a plausible replacement.</summary>
    /// <param name="red">A nonfinite source red value.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfiniteFloatColorsDoNotReceiveAFallback(float red)
    {
        var result = ModelGltfVertexColors.Apply(Primitive([Floats(new Vector4(red, 0, 0, 1), SceneColorSpace.Linear)]),
            0, 0,
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSupported);
        Assert.Equal("colors.nonfinite", result.LimitationCode);
        Assert.Null(result.Colors);
    }

    /// <summary>Finite excursions are clipped only in emitted colors and recorded as measured storage loss.</summary>
    /// <param name="red">The finite source red value outside the glTF unit range.</param>
    /// <param name="expectedRed">The literal expected output value after clipping.</param>
    [Theory]
    [InlineData(-0.01f, 0f)]
    [InlineData(1.01f, 1f)]
    [InlineData(16f, 1f)]
    [InlineData(float.MaxValue, 1f)]
    public void FiniteExcursionsRetainRawSourceAndReportClipping(float red, float expectedRed)
    {
        var stream = Floats(new Vector4(red, 0.25f, 0.5f, 1), SceneColorSpace.Linear);
        var bytes = stream.CopyContent();
        var primitive = Primitive([stream]);
        var plan = ModelGltfVertexColors.Plan(primitive, 0, 0, TestContext.Current.CancellationToken);
        var result = ModelGltfVertexColors.Apply(primitive, 0, 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Null(plan.Colors);
        Assert.True(result.IsSupported);
        Assert.Null(result.LimitationCode);
        Assert.All(result.Colors!, color => Assert.Equal(new Vector4(expectedRed, 0.25f, 0.5f, 1), color));
        Assert.Equal(3, result.ClippedVertexCount);
        Assert.Equal(3, result.ClippedComponentCount);
        Assert.Equal(Math.Abs((double)red - expectedRed), result.MaximumSourceComponentChange);
        Assert.Equal(plan.Fidelity, result.Fidelity);
        Assert.Equal(ModelFidelityOutcome.Degraded, result.StorageFidelity!.Outcome);
        Assert.Equal("colors.unit-range-clipped", result.StorageFidelity.ReasonCode);
        Assert.Equal(0, result.StorageFidelity.Bounds!.MaximumError);
        Assert.Equal(result.MaximumSourceComponentChange, result.StorageFidelity.Bounds.ObservedError);
        Assert.False(result.StorageFidelity.Bounds.IsWithinLimit);
        Assert.Equal(bytes, stream.CopyContent());
        Assert.Equal(red, ModelGltfVertexColors.ReadSourceColor(primitive, 0).X);
        Assert.All(primitive.Vertices, vertex => Assert.Equal(Vector4.One, vertex.Color));
    }

    /// <summary>
    ///     Clipping precedes sRGB conversion, includes alpha and leaves valid non-boundary RGB values subject to the
    ///     transfer curve.
    /// </summary>
    [Fact]
    public void SrgbClippingUsesUnitRangeBeforeTransferAndPreservesAlphaSemantics()
    {
        var stream = Floats(new Vector4(16, -0.01f, 0.5f, 1.25f), SceneColorSpace.Srgb);
        var primitive = Primitive([stream]);
        var result = ModelGltfVertexColors.Apply(primitive, 0, 0, TestContext.Current.CancellationToken);

        Assert.All(result.Colors!, color => Near(new Vector4(1, 0, 0.21404114f, 1), color));
        Assert.Equal(3, result.ClippedVertexCount);
        Assert.Equal(9, result.ClippedComponentCount);
        Assert.Equal(15, result.MaximumSourceComponentChange);
        Assert.Equal(new Vector4(16, -0.01f, 0.5f, 1.25f), ModelGltfVertexColors.ReadSourceColor(primitive, 0));
    }

    /// <summary>A later nonfinite tuple still rejects the entire conversion after an earlier finite value required clipping.</summary>
    [Fact]
    public void NonfiniteTupleAfterFiniteExcursionIsNotHidden()
    {
        var bytes = Floats(new Vector4(16, 0, 0, 1), SceneColorSpace.Srgb).CopyContent();
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(16), float.NaN);
        var stream = new SceneAttributeStream("source", "primary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, 4, 3, bytes, colorSpace: SceneColorSpace.Srgb);
        var result = ModelGltfVertexColors.Apply(Primitive([stream]), 0, 0, TestContext.Current.CancellationToken);

        Assert.False(result.IsSupported);
        Assert.Null(result.Colors);
        Assert.Equal("colors.nonfinite", result.LimitationCode);
        Assert.Equal(bytes, stream.CopyContent());
    }

    /// <summary>Only visible mapped point tuples affect clipping counts, including repeated visible occurrences.</summary>
    [Fact]
    public void ClippingCountsVisiblePointOccurrencesWithoutReadingUnusedValues()
    {
        var bytes = Floats(Vector4.One, SceneColorSpace.Srgb).CopyContent();
        BinaryPrimitives.WriteSingleLittleEndian(bytes, 16);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(32), float.NaN);
        var stream = new SceneAttributeStream("points", "primary", SceneAttributeDomain.Point,
            SceneAttributeComponentType.Float32, 4, 3, bytes, colorSpace: SceneColorSpace.Srgb);
        var primitive = new ScenePrimitive("point colors", Vertices(), [0, 1, 2])
        {
            Attributes = [stream], PrimaryColorAttributeIndex = 0, PointIndices = new ScenePointIndices(3, [0, 0, 1])
        };
        var result = ModelGltfVertexColors.Apply(primitive, 0, 0, TestContext.Current.CancellationToken);

        Assert.True(result.IsSupported);
        Assert.Equal(2, result.ClippedVertexCount);
        Assert.Equal(2, result.ClippedComponentCount);
        Assert.Equal(15, result.MaximumSourceComponentChange);
        Assert.All(result.Colors!, color => Assert.Equal(Vector4.One, color));
        Assert.Equal(bytes, stream.CopyContent());
    }

    /// <summary>
    ///     Signed normalized negatives are clipped for output while their original signed representation remains
    ///     unchanged.
    /// </summary>
    [Fact]
    public void NegativeSignedNormalizedColorsReportClipping()
    {
        var stream = new SceneAttributeStream("duplicate", "arbitrary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Int8, 3, 3, new byte[] { 128, 0, 0, 0, 0, 0, 0, 0, 0 },
            true, SceneColorSpace.Linear);
        var result = ModelGltfVertexColors.Apply(Primitive([stream]), 0, 0, TestContext.Current.CancellationToken);

        Assert.True(result.IsSupported);
        Assert.Equal("colors.unit-range-clipped", result.StorageFidelity!.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Degraded, result.StorageFidelity.Outcome);
        Assert.Equal(1, result.ClippedVertexCount);
        Assert.Equal(1, result.ClippedComponentCount);
        Assert.Equal(1, result.MaximumSourceComponentChange);
        Assert.All(result.Colors!, color => Assert.Equal(new Vector4(0, 0, 0, 1), color));
        Assert.Equal(128, stream.CopyContent()[0]);
    }

    /// <summary>Unsigned 16-bit values are normalized from their actual storage and emitted as floating-point linear colors.</summary>
    [Fact]
    public void NormalizedUInt16ComponentsUseTheirDeclaredWidth()
    {
        var bytes = new byte[24];
        for (var tuple = 0; tuple < 3; tuple++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(tuple * 8), ushort.MaxValue);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(tuple * 8 + 2), 32768);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(tuple * 8 + 4), 0);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(tuple * 8 + 6), 16384);
        }

        var stream = new SceneAttributeStream("duplicate", "arbitrary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt16, 4, 3, bytes, true, SceneColorSpace.Linear);

        var result = ModelGltfVertexColors.Apply(Primitive([stream]), 0, 0, TestContext.Current.CancellationToken);

        Assert.Equal(new Vector4(1, 32768 / 65535f, 0, 16384 / 65535f), result.Colors![0]);
        Assert.Equal(SceneColorEncoding.FloatingPoint, result.ColorEncoding);
    }

    /// <summary>
    ///     Every other admitted integer width and signedness normalizes its positive endpoint from actual little-endian
    ///     bytes.
    /// </summary>
    /// <param name="type">The declared normalized integer representation.</param>
    /// <param name="tupleHex">One literal RGB tuple with the positive maximum in red and zero in green/blue.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Int8, "7F0000")]
    [InlineData(SceneAttributeComponentType.Int16, "FF7F00000000")]
    [InlineData(SceneAttributeComponentType.Int32, "FFFFFF7F0000000000000000")]
    [InlineData(SceneAttributeComponentType.UInt32, "FFFFFFFF0000000000000000")]
    [InlineData(SceneAttributeComponentType.Int64, "FFFFFFFFFFFFFF7F00000000000000000000000000000000")]
    [InlineData(SceneAttributeComponentType.UInt64, "FFFFFFFFFFFFFFFF00000000000000000000000000000000")]
    public void NormalizedIntegerEndpointsUseTheExplicitComponentRepresentation(SceneAttributeComponentType type,
        string tupleHex)
    {
        var tuple = Convert.FromHexString(tupleHex);
        var stream = new SceneAttributeStream("duplicate", "arbitrary", SceneAttributeDomain.Vertex,
            type, 3, 3, [.. tuple, .. tuple, .. tuple], true, SceneColorSpace.Linear);

        var result = ModelGltfVertexColors.Apply(Primitive([stream]), 0, 0, TestContext.Current.CancellationToken);

        Assert.True(result.IsSupported);
        Assert.All(result.Colors!, color => Assert.Equal(new Vector4(1, 0, 0, 1), color));
    }

    /// <summary>Cancellation prevents both metadata admission and any color output, including the no-primary fast path.</summary>
    [Fact]
    public void PreCancellationProducesNoPlanOrAppliedColors()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var primitive = Primitive([Bytes(new byte[12], SceneColorSpace.Srgb)]);
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfVertexColors.Plan(primitive, 0, 0, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfVertexColors.Apply(primitive, 0, 0, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfVertexColors.Plan(Primitive([], null), 0, 0, cancellation.Token));
    }

    /// <summary>
    ///     Constructs a source primitive whose placeholder vertex colors are distinct from the selected raw source
    ///     tuples.
    /// </summary>
    /// <param name="attributes">The ordered immutable source streams.</param>
    /// <param name="primary">The exact selected ordinal, or null for unchanged legacy behavior.</param>
    /// <returns>An unmodified triangle with explicit source metadata.</returns>
    private static ScenePrimitive Primitive(IReadOnlyList<SceneAttributeStream> attributes, int? primary = 0)
    {
        return new ScenePrimitive("primitive", Vertices(), [0, 1, 2],
                colorEncoding: SceneColorEncoding.UnsignedByteNormalized)
            { Attributes = attributes, PrimaryColorAttributeIndex = primary };
    }

    /// <summary>Creates three distinct source positions with opaque legacy placeholder colors.</summary>
    /// <returns>One ordinary triangle's immutable-value vertices.</returns>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
    }

    /// <summary>Creates normalized RGBA8 tuples with intentionally duplicate labels and declared transfer-function provenance.</summary>
    /// <param name="bytes">Three complete RGBA8 tuples.</param>
    /// <param name="space">The adapter's color-space declaration.</param>
    /// <returns>The owned source stream, without modifying the supplied bytes.</returns>
    private static SceneAttributeStream Bytes(byte[] bytes, SceneColorSpace space)
    {
        return new SceneAttributeStream("duplicate", "arbitrary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3,
            bytes, true, space, SceneValueProvenance.Assumed);
    }

    /// <summary>Writes one literal Float32 color into three independently stored little-endian source tuples.</summary>
    /// <param name="value">The source-space RGBA value, including malformed values used for admission controls.</param>
    /// <param name="space">The explicit source transfer function.</param>
    /// <returns>A complete immutable Float32 stream.</returns>
    private static SceneAttributeStream Floats(Vector4 value, SceneColorSpace space)
    {
        var bytes = new byte[48];
        for (var tuple = 0; tuple < 3; tuple++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(tuple * 16), value.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(tuple * 16 + 4), value.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(tuple * 16 + 8), value.Z);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(tuple * 16 + 12), value.W);
        }

        return new SceneAttributeStream("duplicate", "arbitrary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32,
            4, 3, bytes, colorSpace: space, colorSpaceProvenance: SceneValueProvenance.Authored);
    }

    /// <summary>Checks fixed independent sRGB reference values within float32 rounding tolerance.</summary>
    /// <param name="expected">The independently calculated linear RGBA value.</param>
    /// <param name="actual">The applied color.</param>
    private static void Near(Vector4 expected, Vector4 actual)
    {
        Assert.InRange(Vector4.Distance(expected, actual), 0, 0.0000001f);
    }
}
