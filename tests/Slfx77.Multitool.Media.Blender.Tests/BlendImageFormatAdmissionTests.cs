// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using System.Globalization;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks typed fallback selection, unchanged source bytes and deliberately unqualified native pixels.</summary>
public sealed class BlendImageFormatAdmissionTests
{
    /// <summary>Both measured half layouts select supplied HALF EXR while retaining the exact original document.</summary>
    /// <param name="legacy">Whether the source uses numeric legacy FourCC 113 rather than DXGI 10.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HalfFallbackKeepsOriginalPackageIdentity(bool legacy)
    {
        var source = Source(10, legacy);
        var original = source.Original!.CopyContent();
        var fallback = source.StandardPayload!.Payload.CopyContent();
        var decision = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.StandardPayload, decision.Packing);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document(source));
        var image = package.Root.GetProperty("images")[0];
        Assert.Equal("StandardPayload", image.GetProperty("packing").GetString());
        Assert.Equal("exr", image.GetProperty("container").GetString());
        Assert.Equal(source.StandardPayload.Payload.Sha256, image.GetProperty("sha256").GetString());
        Assert.Equal(fallback, package.Read(image.GetProperty("path").GetString()!));
        Assert.Equal(legacy ? "113" : "10", image.GetProperty("descriptor").GetProperty("pixelFormatCode").GetString());
        Assert.Equal("HALF", image.GetProperty("payloadDescriptor").GetProperty("pixelFormatCode").GetString());
        Assert.Equal("literal HALF lanes", image.GetProperty("standardPayloadEvidence").GetString());
        var row = Assert.Single(package.Root.GetProperty("fidelity").EnumerateArray(),
            static item => item.GetProperty("featureId").GetString() == "nativePixels");
        Assert.Equal("Degraded", row.GetProperty("outcome").GetString());
        Assert.Equal(BlendReasonCodes.ImagePixelsUnqualified, row.GetProperty("reasonCode").GetString());
        Assert.Empty(package.Root.GetProperty("materials").EnumerateArray());
        using var dump = JsonDocument.Parse(package.Read("source/model-document.json"));
        var retained = dump.RootElement.GetProperty("document").GetProperty("images")[0].GetProperty("source");
        Assert.Equal(original, retained.GetProperty("original").GetProperty("content").GetBytesFromBase64());
        Assert.Equal(fallback,
            retained.GetProperty("standardPayload").GetProperty("payload").GetProperty("content").GetBytesFromBase64());
        Assert.Equal(original, source.Original.CopyContent());
        Assert.Equal(fallback, source.StandardPayload.Payload.CopyContent());
        var body = original.AsSpan(legacy ? 128 : 148);
        Assert.Equal(new byte[] { 0, 192, 255, 123, 0, 128, 0, 60 }, body.ToArray());
        Assert.Equal(new byte[] { 0, 60, 0, 128, 255, 123, 0, 192 }, fallback[^8..]);
    }

    /// <summary>Signed normalization cannot acquire a lossless label from a container change or opaque recipe text.</summary>
    /// <param name="code">The exact measured signed DDS format.</param>
    [Theory]
    [InlineData(84u)]
    [InlineData(31u)]
    public async Task SnormCannotUseLosslessFallback(uint code)
    {
        var source = Source(code);
        var result = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.Original, result.Packing);
        Assert.Contains("SNORM", result.Detail, StringComparison.Ordinal);
        Assert.Contains("unsupported", result.Detail, StringComparison.Ordinal);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document(source));
        Assert.Contains(plan.Fidelity.Rows, static row => row.FeatureId == "nativePixels" &&
                                                          row.ReasonCode == BlendReasonCodes.ImageFormatUnsupported);
    }

    /// <summary>Other same-container identities do not inherit a measured failure or override original preference.</summary>
    /// <param name="code">An unsigned or unmeasured format with an otherwise same-shaped header.</param>
    [Theory]
    [InlineData(83u)]
    [InlineData(98u)]
    [InlineData(99u)]
    [InlineData(80u)]
    [InlineData(95u)]
    [InlineData(96u)]
    public void UnmeasuredFormatsKeepOriginalPreference(uint code)
    {
        Assert.Null(BlendImageFormatAdmission.Select(Source(code), TestContext.Current.CancellationToken));
    }

    /// <summary>Changed header bits, channel identities and chunk offsets cannot pass through cardinality alone.</summary>
    /// <param name="mutation">The independently changed original or supplied fallback field.</param>
    [Theory]
    [InlineData("dds-size")]
    [InlineData("dds-pixel-format-size")]
    [InlineData("dds-width")]
    [InlineData("dds-truncated")]
    [InlineData("dds-dx10-truncated")]
    [InlineData("dds-code-swapped-to-bc7")]
    [InlineData("dds-wrapper-swapped")]
    [InlineData("dds-fourcc-flag-cleared")]
    [InlineData("dds-mips")]
    [InlineData("dds-array")]
    [InlineData("dds-volume")]
    [InlineData("dds-cube")]
    [InlineData("descriptor-code")]
    [InlineData("descriptor-channels")]
    [InlineData("descriptor-bits")]
    [InlineData("exr-version")]
    [InlineData("exr-float-channel")]
    [InlineData("exr-channel-order")]
    [InlineData("exr-compression")]
    [InlineData("exr-window")]
    [InlineData("exr-offset")]
    [InlineData("exr-attribute-length")]
    [InlineData("exr-subsampled")]
    [InlineData("exr-row-id")]
    [InlineData("exr-row-length")]
    [InlineData("exr-truncated")]
    [InlineData("exr-extra")]
    public void InvalidCandidatesNeverReplaceOriginal(string mutation)
    {
        var dds = Dds(10);
        var exr = Exr();
        var descriptor = Descriptor("DXGI", mutation == "descriptor-code" ? "31" : "10");
        switch (mutation)
        {
            case "dds-size": Put(dds, 4, 123); break;
            case "dds-pixel-format-size": Put(dds, 76, 31); break;
            case "dds-width": Put(dds, 16, uint.MaxValue); break;
            case "dds-truncated": dds = dds[..^1]; break;
            case "dds-dx10-truncated": dds = dds[..128]; break;
            case "dds-code-swapped-to-bc7": Put(dds, 128, 98); break;
            case "dds-wrapper-swapped": Put(dds, 84, 0x31545844); break;
            case "dds-fourcc-flag-cleared": Put(dds, 80, 0x40); break;
            case "dds-mips": Put(dds, 28, 2); break;
            case "dds-array": Put(dds, 140, 2); break;
            case "dds-volume": Put(dds, 132, 4); break;
            case "dds-cube": Put(dds, 136, 4); break;
            case "descriptor-channels":
                descriptor = new SceneTextureDescriptor(1, 1, channels: SceneTextureChannels.Rg); break;
            case "descriptor-bits": descriptor = new SceneTextureDescriptor(1, 1, bitsPerPixel: 32); break;
            case "exr-version": Put(exr, 4, 0x202); break;
            case "exr-float-channel": Put(exr, Attribute(exr, "channels") + 2, 2); break;
            case "exr-channel-order": exr[Attribute(exr, "channels")] = (byte)'B'; break;
            case "exr-compression": exr[Attribute(exr, "compression")] = 3; break;
            case "exr-window": Put(exr, Attribute(exr, "dataWindow") + 8, 1); break;
            case "exr-offset": exr[^24] ^= 1; break;
            case "exr-attribute-length": Put(exr, Attribute(exr, "channels") - 4, uint.MaxValue); break;
            case "exr-subsampled": Put(exr, Attribute(exr, "channels") + 10, 2); break;
            case "exr-row-id": Put(exr, exr.Length - 16, 1); break;
            case "exr-row-length": Put(exr, exr.Length - 12, 4); break;
            case "exr-truncated": exr = exr[..^1]; break;
            case "exr-extra": exr = [.. exr, 0]; break;
            case "descriptor-code": break;
            default: throw new ArgumentOutOfRangeException(nameof(mutation));
        }

        var result = BlendImageFormatAdmission.Select(Source(10, dds: dds, exr: exr, descriptor: descriptor),
            TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.Original, result.Packing);
        Assert.NotEmpty(result.Detail);
    }

    /// <summary>A cube remains on the previous degraded packing path rather than becoming a new single-surface refusal.</summary>
    [Fact]
    public async Task ExistingCubeDegradationRemainsSeparate()
    {
        var descriptor = new SceneTextureDescriptor(1, 1, isCube: true);
        var source = new SceneImageSource("dds", descriptor, new SceneImagePayload("dds", Dds(10)));
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, Document(source)));
        Assert.Equal(BlenderPackageImagePacking.Original, plan.Recipe.ImagePacking[0]);
        Assert.Contains(plan.Fidelity.Rows, static row => row.ReasonCode == BlendReasonCodes.ImageCubeMap);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.FeatureId == "nativePixels");
    }

    /// <summary>Cancellation is checked before any header scan and remains cancellation rather than unsupported data.</summary>
    [Fact]
    public void CancellationIsNotConvertedToAnUnsupportedRow()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => BlendImageFormatAdmission.Select(Source(10), canceled.Token));
    }

    /// <summary>Measured loader failure without an explicit alternative retains original bytes and an unsupported row.</summary>
    [Fact]
    public async Task MissingFallbackDoesNotInventAnImage()
    {
        var source = new SceneImageSource("dds", Descriptor("DXGI", "10"), new SceneImagePayload("dds", Dds(10)));
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, Document(source)));
        Assert.Equal(BlenderPackageImagePacking.Original, plan.Recipe.ImagePacking[0]);
        Assert.Contains(plan.Fidelity.Rows, static row => row.ReasonCode == BlendReasonCodes.ImageFormatUnsupported);
        Assert.Null(source.StandardPayload);
        Assert.Null(source.Derivation);
    }

    /// <summary>Unrelated explicitly produced images retain their existing independent derivation path.</summary>
    [Fact]
    public async Task ExistingExplicitDerivationIsNotReinterpreted()
    {
        var descriptor = Descriptor("OpenEXR", "HALF");
        var source = new SceneImageSource("exr", descriptor, null,
            derivation: new SceneImageDerivation("reader-owned", [], reason: "explicit produced data",
                payload: new SceneImagePayload("exr", Exr()), descriptor: descriptor),
            origin: SceneImageOrigin.Derived);
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, Document(source)));
        Assert.Equal(BlenderPackageImagePacking.Derivation, plan.Recipe.ImagePacking[0]);
        Assert.Contains(plan.Fidelity.Rows, static row => row.ReasonCode == BlendReasonCodes.ImageDerived);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.ImageFormatUnsupported);
    }

    /// <summary>A changed sample with the same header remains unqualified; structural admission cannot certify pixels.</summary>
    [Fact]
    public async Task SameHeaderSampleMutationNeverCreatesAnExactNativePixelClaim()
    {
        var fallback = Exr();
        fallback[^1] ^= 0x40;
        var source = Source(10, exr: fallback);
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, Document(source)));
        Assert.Equal(BlenderPackageImagePacking.StandardPayload, plan.Recipe.ImagePacking[0]);
        var row = Assert.Single(plan.Fidelity.Rows, static value => value.FeatureId == "nativePixels");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.ImagePixelsUnqualified, row.ReasonCode);
        Assert.Null(row.Bounds);
    }

    /// <summary>Explicit HALF pitch agrees with the retained row; an absent flag does not invent a declaration.</summary>
    /// <param name="legacy">Whether the source is legacy numeric FourCC 113.</param>
    /// <param name="declared">Whether DDSD_PITCH declares the pitch word meaningful.</param>
    /// <param name="pitch">The retained literal pitch word.</param>
    [Theory]
    [InlineData(false, true, 8u)]
    [InlineData(true, true, 8u)]
    [InlineData(false, false, 0u)]
    [InlineData(true, false, 0u)]
    [InlineData(false, false, 1234u)]
    [InlineData(true, false, 1234u)]
    public void HalfPitchPreservesDeclaredAndUnknownRows(bool legacy, bool declared, uint pitch)
    {
        var dds = Dds(10, legacy);
        Put(dds, 8, declared ? 0x100fu : 0x1007u);
        Put(dds, 20, pitch);
        var source = Source(10, legacy, dds);
        var decision = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.StandardPayload, decision.Packing);
        Assert.Equal(dds, source.Original!.CopyContent());
    }

    /// <summary>Declared row pitch and full payload extent must agree independently of matching dimensions.</summary>
    /// <param name="legacy">Whether the source is legacy numeric FourCC 113.</param>
    /// <param name="pitch">The declared row bytes.</param>
    /// <param name="extraBytes">The independently changed payload extent, including one-byte truncation.</param>
    [Theory]
    [InlineData(false, 0u, 0)]
    [InlineData(true, 0u, 0)]
    [InlineData(false, 4u, 0)]
    [InlineData(true, 4u, 0)]
    [InlineData(false, 16u, 0)]
    [InlineData(true, 16u, 0)]
    [InlineData(false, 16u, 8)]
    [InlineData(true, 16u, 8)]
    [InlineData(false, 8u, -1)]
    [InlineData(true, 8u, -1)]
    [InlineData(false, 8u, 8)]
    [InlineData(true, 8u, 8)]
    public void ContradictoryHalfPitchOrExtentKeepsOriginal(bool legacy, uint pitch, int extraBytes)
    {
        var dds = Dds(10, legacy);
        Array.Resize(ref dds, dds.Length + extraBytes);
        Put(dds, 8, 0x100f);
        Put(dds, 20, pitch);
        var source = Source(10, legacy, dds);
        var decision = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.Original, decision.Packing);
        Assert.Contains(extraBytes != 0 && pitch == 8 ? "payload length" : "row pitch", decision.Detail,
            StringComparison.Ordinal);
        Assert.Equal(dds, source.Original!.CopyContent());
    }

    /// <summary>Known alpha survives the selected descriptor; header zero and original unknown remain unknown.</summary>
    /// <param name="mode">Literal DDS_HEADER_DXT10 alpha mode.</param>
    /// <param name="original">The independently authored source meaning.</param>
    /// <param name="selected">The independently authored selected meaning.</param>
    [Theory]
    [InlineData(0u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Unknown)]
    [InlineData(0u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    [InlineData(0u, SceneAlphaMeaning.Premultiplied, SceneAlphaMeaning.Premultiplied)]
    [InlineData(0u, SceneAlphaMeaning.Coverage, SceneAlphaMeaning.Coverage)]
    [InlineData(1u, SceneAlphaMeaning.Straight, SceneAlphaMeaning.Straight)]
    [InlineData(1u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Straight)]
    [InlineData(2u, SceneAlphaMeaning.Premultiplied, SceneAlphaMeaning.Premultiplied)]
    [InlineData(2u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Premultiplied)]
    [InlineData(3u, SceneAlphaMeaning.Opaque, SceneAlphaMeaning.Opaque)]
    [InlineData(3u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Opaque)]
    [InlineData(4u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    public async Task HalfAlphaAgreementRetainsBothPackageDeclarations(uint mode, SceneAlphaMeaning original,
        SceneAlphaMeaning selected)
    {
        var dds = Dds(10);
        Put(dds, 144, mode);
        var source = Source(10, dds: dds, descriptor: Descriptor("DXGI", "10", original),
            fallbackDescriptor: Descriptor("OpenEXR", "HALF", selected));
        var decision = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.StandardPayload, decision.Packing);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document(source));
        var image = package.Root.GetProperty("images")[0];
        Assert.Equal(original.ToString(), image.GetProperty("descriptor").GetProperty("alphaMeaning").GetString());
        Assert.Equal(selected.ToString(),
            image.GetProperty("payloadDescriptor").GetProperty("alphaMeaning").GetString());
        Assert.Equal(source.StandardPayload!.Payload.CopyContent(),
            package.Read(image.GetProperty("path").GetString()!));
        using var dump = JsonDocument.Parse(package.Read("source/model-document.json"));
        var retained = dump.RootElement.GetProperty("document").GetProperty("images")[0].GetProperty("source");
        Assert.Equal(dds, retained.GetProperty("original").GetProperty("content").GetBytesFromBase64());
        Assert.Equal(original, source.Descriptor.AlphaMeaning);
        Assert.Equal(selected, source.StandardPayload.Descriptor.AlphaMeaning);
        Assert.Equal(mode, BinaryPrimitives.ReadUInt32LittleEndian(source.Original!.Content[144..]));
        var row = Assert.Single(package.Root.GetProperty("fidelity").EnumerateArray(),
            static value => value.GetProperty("featureId").GetString() == "nativePixels");
        Assert.Equal("Degraded", row.GetProperty("outcome").GetString());
        Assert.Equal(BlendReasonCodes.ImagePixelsUnqualified, row.GetProperty("reasonCode").GetString());
    }

    /// <summary>Malformed modes, contradictory meanings and lost/invented selected metadata cannot select a fallback.</summary>
    /// <param name="mode">Literal DDS_HEADER_DXT10 miscFlags2, including unsupported flags.</param>
    /// <param name="original">Source descriptor alpha meaning.</param>
    /// <param name="selected">Selected descriptor alpha meaning.</param>
    [Theory]
    [InlineData(5u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    [InlineData(6u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    [InlineData(7u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    [InlineData(8u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    [InlineData(0x100u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    [InlineData(1u, SceneAlphaMeaning.Premultiplied, SceneAlphaMeaning.Premultiplied)]
    [InlineData(2u, SceneAlphaMeaning.Straight, SceneAlphaMeaning.Straight)]
    [InlineData(3u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Auxiliary)]
    [InlineData(4u, SceneAlphaMeaning.Straight, SceneAlphaMeaning.Straight)]
    [InlineData(4u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Auxiliary)]
    [InlineData(4u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Unknown)]
    [InlineData(1u, SceneAlphaMeaning.Straight, SceneAlphaMeaning.Premultiplied)]
    [InlineData(2u, SceneAlphaMeaning.Premultiplied, SceneAlphaMeaning.Straight)]
    [InlineData(2u, SceneAlphaMeaning.Premultiplied, SceneAlphaMeaning.Unknown)]
    [InlineData(2u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Unknown)]
    [InlineData(0u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Unknown)]
    [InlineData(0u, SceneAlphaMeaning.Unknown, SceneAlphaMeaning.Auxiliary)]
    [InlineData(0u, SceneAlphaMeaning.Auxiliary, SceneAlphaMeaning.Straight)]
    public void HalfAlphaConflictsKeepOriginal(uint mode, SceneAlphaMeaning original, SceneAlphaMeaning selected)
    {
        var dds = Dds(10);
        Put(dds, 144, mode);
        var source = Source(10, dds: dds, descriptor: Descriptor("DXGI", "10", original),
            fallbackDescriptor: Descriptor("OpenEXR", "HALF", selected));
        var decision = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.Original, decision.Packing);
        Assert.Contains("alpha", decision.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(dds, source.Original!.CopyContent());
        Assert.Equal(original, source.Descriptor.AlphaMeaning);
        Assert.Equal(selected, source.StandardPayload!.Descriptor.AlphaMeaning);
    }

    /// <summary>Legacy half sources still retain their explicit source interpretation without a DX10 alpha header.</summary>
    [Fact]
    public void LegacyHalfCannotChangeKnownAlphaInSelectedDescriptor()
    {
        var source = Source(10, true, descriptor: Descriptor("FourCC", "113", SceneAlphaMeaning.Premultiplied),
            fallbackDescriptor: Descriptor("OpenEXR", "HALF", SceneAlphaMeaning.Straight));
        var decision = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.Original, decision.Packing);
        Assert.Contains("alpha", decision.Detail, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Discrete bits-per-pixel metadata uses exact equality; a nearby floating value is contradictory.</summary>
    [Fact]
    public void HalfBitCountIsExactDiscreteMetadata()
    {
        var exact = Source(10, descriptor: new SceneTextureDescriptor(1, 1, bitsPerPixel: 64,
            alphaMeaning: SceneAlphaMeaning.Auxiliary));
        var adjacent = Source(10, descriptor: new SceneTextureDescriptor(1, 1,
            bitsPerPixel: Math.BitIncrement(64d), alphaMeaning: SceneAlphaMeaning.Auxiliary));
        Assert.Equal(BlenderPackageImagePacking.StandardPayload,
            BlendImageFormatAdmission.Select(exact, TestContext.Current.CancellationToken)!.Value.Packing);
        var decision = BlendImageFormatAdmission.Select(adjacent, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.Original, decision.Packing);
        Assert.Contains("bits per pixel", decision.Detail, StringComparison.Ordinal);
    }

    /// <summary>Creates exact measured DDS header identities independently of the classifier, with one retained surface.</summary>
    internal static byte[] Dds(uint code, bool legacy = false)
    {
        var size = code switch { 84 or 98 or 99 => 16, 31 => 4, _ => 8 };
        var result = new byte[(legacy ? 128 : 148) + size];
        Put(result, 0, 0x20534444);
        Put(result, 4, 124);
        Put(result, 8, 0x1007);
        Put(result, 12, 1);
        Put(result, 16, 1);
        Put(result, 28, 1);
        Put(result, 76, 32);
        Put(result, 80, 4);
        Put(result, 84, legacy ? 113u : 0x30315844);
        Put(result, 108, 0x1000);
        if (!legacy)
        {
            Put(result, 128, code);
            Put(result, 132, 3);
            Put(result, 140, 1);
        }

        if (code == 10)
        {
            new byte[] { 0, 192, 255, 123, 0, 128, 0, 60 }.CopyTo(result, legacy ? 128 : 148);
        }

        return result;
    }

    /// <summary>Builds one explicitly supplied reader alternative; no production decoder creates either payload.</summary>
    private static SceneImageSource Source(uint code, bool legacy = false, byte[]? dds = null, byte[]? exr = null,
        SceneTextureDescriptor? descriptor = null, SceneTextureDescriptor? fallbackDescriptor = null)
    {
        return new SceneImageSource("dds",
            descriptor ?? Descriptor(legacy ? "FourCC" : "DXGI",
                legacy ? "113" : code.ToString(CultureInfo.InvariantCulture)),
            new SceneImagePayload("dds", dds ?? Dds(code, legacy)), standardPayload: new SceneStandardImagePayload(
                new SceneImagePayload("exr", exr ?? Exr()), fallbackDescriptor ?? Descriptor("OpenEXR", "HALF"),
                "retained HALF recontainerization", "literal HALF lanes"));
    }

    /// <summary>Declares only the source surface and exact format identity used by these independent byte fixtures.</summary>
    private static SceneTextureDescriptor Descriptor(string space, string code,
        SceneAlphaMeaning alphaMeaning = SceneAlphaMeaning.Auxiliary)
    {
        return new SceneTextureDescriptor(1, 1, pixelFormatNamespace: space, pixelFormatCode: code,
            colorSpace: SceneColorSpace.Linear, colorSpaceProvenance: SceneValueProvenance.Authored,
            colorSpaceEvidence: "literal synthetic data channels", alphaMeaning: alphaMeaning);
    }

    /// <summary>Leaves the texture unbound so package retention cannot be confused with invented material assignment.</summary>
    private static ModelDocument Document(SceneImageSource source)
    {
        return BlendTestDocuments.Single(
            images: [new SceneImage("unbound original", source)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            basis: BlendTestScenes.ZUp);
    }

    /// <summary>Encodes a literal one-pixel HALF EXR fixture with independent planar A/B/G/R payload bits.</summary>
    private static byte[] Exr()
    {
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory, Encoding.ASCII, true);
        writer.Write(20000630u);
        writer.Write(2u);
        using var channels = new MemoryStream();
        using (var channelWriter = new BinaryWriter(channels, Encoding.ASCII, true))
        {
            foreach (var name in "ABGR")
            {
                channelWriter.Write((byte)name);
                channelWriter.Write((byte)0);
                channelWriter.Write(1);
                channelWriter.Write(0);
                channelWriter.Write(1);
                channelWriter.Write(1);
            }

            channelWriter.Write((byte)0);
        }

        WriteAttribute(writer, "channels", "chlist", channels.ToArray());
        WriteAttribute(writer, "compression", "compression", [0]);
        WriteAttribute(writer, "dataWindow", "box2i", new byte[16]);
        WriteAttribute(writer, "displayWindow", "box2i", new byte[16]);
        WriteAttribute(writer, "lineOrder", "lineOrder", [0]);
        WriteAttribute(writer, "pixelAspectRatio", "float", [0, 0, 128, 63]);
        WriteAttribute(writer, "screenWindowCenter", "v2f", new byte[8]);
        WriteAttribute(writer, "screenWindowWidth", "float", [0, 0, 128, 63]);
        writer.Write((byte)0);
        writer.Write((ulong)(memory.Position + 8));
        writer.Write(0);
        writer.Write(8);
        writer.Write(new byte[] { 0, 60, 0, 128, 255, 123, 0, 192 });
        writer.Flush();
        return memory.ToArray();
    }

    /// <summary>Writes a fixed test attribute; this fixture helper is not a production EXR encoder.</summary>
    private static void WriteAttribute(BinaryWriter writer, string name, string type, byte[] value)
    {
        writer.Write(Encoding.ASCII.GetBytes(name));
        writer.Write((byte)0);
        writer.Write(Encoding.ASCII.GetBytes(type));
        writer.Write((byte)0);
        writer.Write(value.Length);
        writer.Write(value);
    }

    /// <summary>Locates the independently authored attribute value for a single-bit negative fixture.</summary>
    private static int Attribute(byte[] bytes, string name)
    {
        var marker = Encoding.ASCII.GetBytes(name + "\0");
        var start = bytes.AsSpan().IndexOf(marker) + marker.Length;
        Assert.True(start >= marker.Length);
        var end = Array.IndexOf(bytes, (byte)0, start);
        Assert.True(end > start);
        return end + 5;
    }

    /// <summary>Writes a literal little-endian header word independent of admission.</summary>
    private static void Put(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
    }
}
