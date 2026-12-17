// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;
using ModelRoot = SharpGLTF.Schema2.ModelRoot;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks recovery display output, immutable originals, provenance and representation precedence.</summary>
public sealed class ModelGltfRecoveryImageTests
{
    /// <summary>
    ///     A referenced proprietary original can use explicit PNG or DDS recovery without changing its ownership
    ///     classification.
    /// </summary>
    /// <param name="dds">Selects a produced DDS that still requires PNG encoding.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferencedOriginalUsesProducedPixelsAndReportsLosses(bool dds)
    {
        var source = Recovery(dds ? Dds() : Png(), dds ? "DDS" : "PNG", dds ? 4 : 1);
        var image = new SceneImage("recovered", source);
        var original = source.Original!.CopyContent();
        var plan = ModelGltfImages.Plan(image, 7, TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported, plan.Description);
        Assert.Same(source.Derivation!.Payload, plan.Payload);
        var prepared = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, TestContext.Current.CancellationToken);
        using var pixels = Image.Load<Rgba32>(prepared.Image.CopyContent());
        Assert.Equal(dds ? new Rgba32(255, 0, 0, 255) : new Rgba32(11, 22, 33, 255), pixels[0, 0]);
        Assert.Equal(original, source.Original.CopyContent());
        Assert.Equal(SceneImageOrigin.SourceReference, source.Origin);
        Assert.Null(source.StandardPayload);
        var row = Assert.Single(prepared.Fidelity, row => row.FeatureId == "recovery/diagnostics");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Null(row.Bounds);
        Assert.Contains("/droppedBytes\"=128", row.Description, StringComparison.Ordinal);
        Assert.Contains("/diagnostics/paddedBlocks\"=2", row.Description, StringComparison.Ordinal);
        Assert.Contains("/diagnostics/heuristic\"=true", row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("privateBytes", row.Description, StringComparison.Ordinal);
        Assert.All(prepared.Fidelity, row => Assert.Equal(new SceneElementRef(SceneElementKind.Image, 7), row.Target));
        Assert.True(plan.RequiredWorkingBytes >= original.LongLength + source.Derivation.Payload!.ByteLength);
        if (!dds)
        {
            Assert.Equal(Png(), prepared.Image.CopyContent());
        }
    }

    /// <summary>The registered GLB writer publishes recovery PNG and the loss report while preserving source bytes.</summary>
    [Fact]
    public async Task RegisteredWriterPublishesRecoveryInsteadOfRejectingWholeModel()
    {
        var directory = Directory.CreateTempSubdirectory("mt-recovery-glb-");
        try
        {
            var image = new SceneImage("recovery", Recovery(Png(), "PNG", 1));
            SceneVertex[] vertices =
            [
                new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ];
            var source = new ModelDocument("fixture", "recovery", [new SceneDefinition("scene", [0])],
                [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
                [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
                [new SceneMaterial("unlit", Vector4.One, new SceneTextureBinding(0, 0))], [image],
                [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
                units: new SceneUnits(1, SceneValueProvenance.Authored),
                sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored));
            var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
            var options = new ModelConvertOptions();
            var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
            var plan = registry.Plan(source, environment, options, TestContext.Current.CancellationToken);
            var path = Path.Combine(directory.FullName, "recovered.glb");
            var result = await registry.WriteAsync(new ModelWriteRequest(plan, path),
                TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            Assert.Equal(0, result.Fidelity.PendingCount);
            Assert.Equal(Png(), Assert.Single(ModelRoot.Load(path).LogicalImages).Content.Content.ToArray());
            var row = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "recovery/diagnostics");
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Contains("droppedBytes", row.Description, StringComparison.Ordinal);
            Assert.Equal(new byte[] { 9, 8, 7, 6 }, source.Images[0].Source!.Original!.CopyContent());
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>Supported originals and declared lossless standard representations take precedence over recovery.</summary>
    [Fact]
    public void SupportedAndLosslessPayloadsRetainPrecedence()
    {
        var recovered = Recovery(Png(99), "PNG", 1).Derivation;
        var original = new SceneImagePayload("PNG", Png());
        var originalSource =
            new SceneImageSource("PNG", new SceneTextureDescriptor(1, 1), original, derivation: recovered);
        var originalPlan = ModelGltfImages.Plan(new SceneImage("original", originalSource), 0,
            TestContext.Current.CancellationToken);
        Assert.Same(original, originalPlan.Payload);
        Assert.DoesNotContain(originalPlan.Fidelity, row => row.FeatureId == "recovery/diagnostics");
        var standard = new SceneStandardImagePayload(original, new SceneTextureDescriptor(1, 1), "Exact relayout",
            "Fixture equivalence");
        var source = new SceneImageSource("DDX", new SceneTextureDescriptor(1, 1), new SceneImagePayload("DDX", [9]),
            standardPayload: standard, derivation: recovered);
        var plan = ModelGltfImages.Plan(new SceneImage("standard", source), 0, TestContext.Current.CancellationToken);
        Assert.Same(original, plan.Payload);
        Assert.Equal(ModelFidelityOutcome.Converted,
            Assert.Single(plan.Fidelity, row => row.FeatureId == "representation").Outcome);
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId == "recovery/diagnostics");
    }

    /// <summary>Malformed recovery, absent produced bytes and unreportable counter sets remain explicit failures.</summary>
    [Fact]
    public void InvalidRecoveryAndDiagnosticOverflowCannotAppearSuccessful()
    {
        var invalid = ModelGltfImages.Plan(new SceneImage("bad", Recovery([1, 2], "PNG", 1)), 0,
            TestContext.Current.CancellationToken);
        Assert.False(invalid.IsSupported);
        Assert.Equal("image.invalid-source", invalid.LimitationCode);
        var absent = new SceneImageSource("DDX", new SceneTextureDescriptor(), new SceneImagePayload("DDX", [1]),
            derivation: new SceneImageDerivation("not executable", [], reason: "no recovered bytes"));
        Assert.False(ModelGltfImages.Plan(new SceneImage("absent", absent), 0, TestContext.Current.CancellationToken)
            .IsSupported);
        var details = "{\"counters\":[" + string.Join(",", Enumerable.Repeat("1", 257)) + "]}";
        var excessive = ModelGltfImages.Plan(new SceneImage("overflow", Recovery(Png(), "PNG", 1, details)), 0,
            TestContext.Current.CancellationToken);
        Assert.False(excessive.IsSupported);
        Assert.Contains("bounded GLB report capacity", excessive.Description, StringComparison.Ordinal);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfImages.Plan(new SceneImage("canceled", absent), 0, cancellation.Token));
    }

    /// <summary>Creates explicit reference ownership with deliberately different original and recovered dimensions.</summary>
    /// <param name="payload">Produced image bytes independently owned by the source.</param>
    /// <param name="container">Their PNG or DDS declaration.</param>
    /// <param name="size">Produced width and height, distinct from the damaged original.</param>
    /// <param name="details">Optional exact diagnostic JSON replacing the small fixture counters.</param>
    /// <returns>A referenced DDX with a produced display payload and no claimed lossless representation.</returns>
    private static SceneImageSource Recovery(byte[] payload, string container, int size, string? details = null)
    {
        return new SceneImageSource("DDX",
            new SceneTextureDescriptor(8, 8, layout: "native-tiles"), new SceneImagePayload("DDX", [9, 8, 7, 6]),
            derivation: new SceneImageDerivation("fixture.recovery", [],
                details ??
                "{\"droppedBytes\":128,\"diagnostics\":{\"paddedBlocks\":2,\"heuristic\":true},\"privateBytes\":\"omit\"}",
                "Damaged source recovered at a different size", new SceneImagePayload(container, payload),
                new SceneTextureDescriptor(size, size, layout: "linear")), origin: SceneImageOrigin.SourceReference);
    }

    /// <summary>Encodes a known pixel so the final output can be checked independently of payload selection.</summary>
    /// <param name="red">The red byte used to distinguish original, standard and recovery payloads.</param>
    /// <returns>An opaque one-pixel PNG.</returns>
    private static byte[] Png(byte red = 11)
    {
        return PngExporter.Encode(new DecodedImage(1, 1, new byte[] { red, 22, 33, 255 }),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Builds a minimal four-by-four BC1 red-block DDS requiring actual conversion to PNG.</summary>
    /// <returns>A complete header and one opaque-red BC1 block.</returns>
    private static byte[] Dds()
    {
        var bytes = new byte[136];
        "DDS "u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 124);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 0x1007);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), 4);
        "DXT1"u8.CopyTo(bytes.AsSpan(84));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(108), 0x1000);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(128), 0xF800);
        return bytes;
    }
}
