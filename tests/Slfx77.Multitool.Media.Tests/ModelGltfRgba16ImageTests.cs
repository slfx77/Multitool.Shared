using System.Numerics;
using SharpGLTF.Schema2;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using Image = SixLabors.ImageSharp.Image;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks exact DDS16 level-zero preparation and actual registered GLB publication without admitting RGBA8
///     rewriting.
/// </summary>
public sealed class ModelGltfRgba16ImageTests
{
    /// <summary>
    ///     Original, reader-standard and explicitly derived DDS selections retain every low bit and transparent RGB
    ///     value.
    /// </summary>
    /// <param name="selection">The source ownership route selecting the DDS payload.</param>
    [Theory]
    [InlineData("original")]
    [InlineData("standard")]
    [InlineData("derived")]
    public void SelectedDds16PreservesSamplesAndReportsOnlyItsActualConversion(string selection)
    {
        var fixture = Fixture(selection);
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfImages.Plan(fixture.Image, 5, token);
        Assert.True(plan.IsSupported, plan.Description);
        Assert.Same(fixture.Image, plan.Source);
        Assert.Same(fixture.Selected, plan.Payload);
        Assert.Equal("dds16-to-png", plan.Recipe);
        Assert.False(plan.CanPreparePixels);
        Assert.Equal("image.dds-higher-precision", plan.PixelLimitationCode);
        Assert.Equal((2, 1), (plan.Width, plan.Height));
        Assert.Equal(64, plan.Dds!.BitsPerPixel);

        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, true, token);

        AssertPng(result.Image.CopyContent());
        Assert.Null(result.PreparedPixels);
        Assert.Null(result.Image.Source);
        Assert.Empty(result.Image.MipLevels);
        Assert.Equal(fixture.Original, fixture.Image.Source!.Original!.CopyContent());
        Assert.Equal(fixture.Dds, fixture.Selected.CopyContent());
        AssertPixelFidelity(result.Fidelity);
        var mips = Assert.Single(result.Fidelity, row => row.FeatureId == "mips");
        Assert.Equal(ModelFidelityOutcome.Degraded, mips.Outcome);
        Assert.Equal("image.lower-mips-omitted", mips.ReasonCode);
        Assert.Null(mips.Bounds);
        Assert.All(result.Fidelity, row => Assert.Equal(new SceneElementRef(SceneElementKind.Image, 5), row.Target));
        if (selection == "standard")
        {
            Assert.Equal(ModelFidelityOutcome.Converted,
                Assert.Single(result.Fidelity, row => row.FeatureId == "representation").Outcome);
        }

        if (selection == "derived")
        {
            var derivation = Assert.Single(result.Fidelity, row => row.FeatureId == "derivation");
            Assert.Equal(ModelFidelityOutcome.Degraded, derivation.Outcome);
            Assert.Null(derivation.Bounds);
            Assert.Contains(fixture.Selected.Sha256, derivation.Description, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     The complete high-precision plan succeeds at its stated budget and rejects one byte less before publishing
    ///     output.
    /// </summary>
    [Fact]
    public void ExactWorkingBudgetAdmitsRgba16AndOneByteLessFails()
    {
        var fixture = Fixture("original");
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfImages.Plan(fixture.Image, 0, token);
        Assert.True(plan.IsSupported, plan.Description);
        Assert.True(plan.RequiredWorkingBytes > fixture.Dds.Length);
        Assert.Throws<InvalidDataException>(() => ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes - 1, token));
        var result = ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, token);
        AssertPng(result.Image.CopyContent());
        Assert.True(result.Image.ByteLength <= plan.MaximumPngBytes);
        Assert.Equal(fixture.Dds, fixture.Selected.CopyContent());
    }

    /// <summary>
    ///     A supported precise PNG recipe still rejects requests for an eight-bit preparation instead of returning
    ///     quantized pixels.
    /// </summary>
    [Fact]
    public void PreparePixelsRemainsAnExplicitPrecisionRefusal()
    {
        var fixture = Fixture("original");
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfImages.Plan(fixture.Image, 0, token);
        Assert.True(plan.IsSupported, plan.Description);
        Assert.False(plan.CanPreparePixels);
        Assert.Equal("image.dds-higher-precision", plan.PixelLimitationCode);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes, token));
        Assert.Null(ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, true, token).PreparedPixels);
        Assert.Equal(fixture.Dds, fixture.Selected.CopyContent());
    }

    /// <summary>
    ///     Cancellation takes precedence over planning, precision refusal and conversion without changing source
    ///     ownership.
    /// </summary>
    [Fact]
    public void PreCancellationNeverPreparesOrMutatesDds16()
    {
        var fixture = Fixture("original");
        var plan = ModelGltfImages.Plan(fixture.Image, 0, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfImages.Plan(fixture.Image, 0, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfImages.Apply(plan, plan.RequiredWorkingBytes, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfImages.PreparePixels(plan, plan.RequiredPixelWorkingBytes, cancellation.Token));
        Assert.Equal(fixture.Dds, fixture.Selected.CopyContent());
    }

    /// <summary>
    ///     The public registered writer emits an actually bound sixteen-bit PNG while reporting its PNG-only lower-mip
    ///     policy.
    /// </summary>
    /// <returns>Completion after GLB readback and removal of the uniquely owned temporary output.</returns>
    [Fact]
    public async Task PublicGlbWriterPublishesBoundPng16WithResolvedFidelity()
    {
        var fixture = Fixture("original");
        var source = Document(fixture.Image);
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = writer.Plan(source, environment, new ModelConvertOptions(), token);
        Assert.True(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
        var directory = Directory.CreateTempSubdirectory("mt-model-dds16-").FullName;
        try
        {
            var output = Path.Combine(directory, "exact-dds16.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, output), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            Assert.Equal(output, result.OutputPath);
            Assert.Equal(new FileInfo(output).Length, result.BytesWritten);
            Assert.Equal(0, result.Fidelity.PendingCount);
            AssertPixelFidelity(result.Fidelity.Rows.Where(row => row.Target.Kind == SceneElementKind.Image).ToArray());
            Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "image.lower-mips-omitted" &&
                                                         row.Outcome == ModelFidelityOutcome.Degraded &&
                                                         row.Bounds is null);

            var graph = ModelRoot.Load(output);
            var material = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives).Material;
            Assert.NotNull(material);
            var texture = material.FindChannel("BaseColor")!.Value.Texture;
            Assert.NotNull(texture);
            Assert.Null(texture.FallbackImage);
            AssertPng(texture.PrimaryImage.Content.Content.ToArray());
            Assert.DoesNotContain("MSFT_texture_dds", graph.ExtensionsUsed);
            Assert.DoesNotContain(graph.LogicalImages, image => image.Content.IsDds);
            Assert.Equal(fixture.Dds, fixture.Selected.CopyContent());
        }
        finally
        {
            RemoveOwnedDirectory(directory);
        }
    }

    /// <summary>Checks resolved pixel conversion without accepting a claim that source samples were decoded to RGBA8.</summary>
    /// <param name="rows">Fidelity rows for the selected image.</param>
    private static void AssertPixelFidelity(IReadOnlyList<ModelFidelityRow> rows)
    {
        var pixels = Assert.Single(rows, row => row.FeatureId == "pixels");
        Assert.Equal(ModelFidelityOutcome.Converted, pixels.Outcome);
        Assert.DoesNotContain("RGBA8", pixels.Description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("eight-bit", pixels.Description, StringComparison.OrdinalIgnoreCase);
        Assert.All(rows, row => Assert.NotNull(row.Outcome));
    }

    /// <summary>Independently reads PNG header and exact words, including adjacent low bytes and invisible color.</summary>
    /// <param name="png">The actual produced level-zero PNG.</param>
    private static void AssertPng(byte[] png)
    {
        Assert.Equal(16, png[24]);
        Assert.Equal(6, png[25]);
        using var pixels = Image.Load<Rgba64>(png);
        Assert.Equal(2, pixels.Width);
        Assert.Equal(1, pixels.Height);
        Assert.Equal(new Rgba64(0x1200, 0x8000, 0xffff, 0), pixels[0, 0]);
        Assert.Equal(new Rgba64(0x1201, 0x8001, 0xfffe, 0x8001), pixels[1, 0]);
    }

    /// <summary>Supplies independently encoded DDS words through each explicit source-selection route.</summary>
    /// <param name="selection">Original, standard or derived ownership.</param>
    /// <returns>The immutable source plus exact selected/original evidence bytes.</returns>
    private static (SceneImage Image, SceneImagePayload Selected, byte[] Dds, byte[] Original) Fixture(string selection)
    {
        var dds = Rgba16DdsFixture.Dds(2, 1,
            [0x1200, 0x8000, 0xffff, 0, 0x1201, 0x8001, 0xfffe, 0x8001], [0x6789, 0x3456, 0x2345, 0]);
        var selected = new SceneImagePayload("DDS", dds);
        var descriptor = new SceneTextureDescriptor(2, 1, bitsPerPixel: 64, channels: SceneTextureChannels.Rgba,
            alphaMeaning: SceneAlphaMeaning.Straight, layout: "linear");
        var original = selection == "original" ? dds : [9, 8, 7, 6];
        var originalPayload = selection == "original" ? selected : new SceneImagePayload("private-layout", original);
        var source = selection switch
        {
            "original" => new SceneImageSource("DDS", descriptor, originalPayload),
            "standard" => new SceneImageSource("private-layout", new SceneTextureDescriptor(2, 1), originalPayload,
                standardPayload: new SceneStandardImagePayload(selected, descriptor, "Exact uncompressed samples",
                    "Synthetic same-sample source")),
            "derived" => new SceneImageSource("private-layout", new SceneTextureDescriptor(2, 1), originalPayload,
                derivation: new SceneImageDerivation("fixture-output", [], reason: "Original equivalence is unbounded",
                    payload: selected, descriptor: descriptor), origin: SceneImageOrigin.Derived),
            _ => throw new ArgumentOutOfRangeException(nameof(selection))
        };
        return (new SceneImage("precise", source), selected, dds, original);
    }

    /// <summary>Binds the source image to an actual triangle using material one, leaving material zero unused.</summary>
    /// <param name="image">The DDS source image requiring precise preparation.</param>
    /// <returns>A small complete writer input.</returns>
    private static ModelDocument Document(SceneImage image)
    {
        return new ModelDocument("dds16", "precise writer fixture",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 1)
                ])
            ],
            [
                new SceneMaterial("unused", Vector4.One),
                new SceneMaterial("bound", Vector4.One, new SceneTextureBinding(0, 0))
            ],
            [image], [new SceneSampler()], units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Removes only the uniquely created directory directly beneath the process temporary root.</summary>
    /// <param name="directory">The exact owned test output directory.</param>
    private static void RemoveOwnedDirectory(string directory)
    {
        var resolved = Path.GetFullPath(directory);
        var temporary = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(resolved), temporary, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-model-dds16-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to delete a directory outside this test's ownership.");
        }

        Directory.Delete(resolved, true);
    }
}
