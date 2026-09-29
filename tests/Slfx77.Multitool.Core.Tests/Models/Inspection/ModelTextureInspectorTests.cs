// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks original texture metadata, encoded-only PNG inspection, and explicit unknown values.</summary>
public sealed class ModelTextureInspectorTests
{
    /// <summary>Stored channels, compression, mips, layout, color evidence, and digest survive replacement payloads.</summary>
    [Fact]
    public void SourceMetadataRemainsIndependentOfStandardPayload()
    {
        var original = new SceneImagePayload("DDX", [1, 2, 3]);
        SceneTextureMip[] mips =
        [
            new(0, SceneTextureMipPresence.Authored, 8, 4),
            new(2, SceneTextureMipPresence.Missing, 2, 1)
        ];
        var descriptor = new SceneTextureDescriptor(8, 4, mipLevels: mips, bitsPerPixel: 8,
            channels: SceneTextureChannels.Rg, compression: "BC5", colorSpace: SceneColorSpace.Linear,
            colorSpaceProvenance: SceneValueProvenance.Authored, colorSpaceEvidence: "linear channel declaration",
            layout: "source-tiles");
        var standard = new SceneStandardImagePayload(new SceneImagePayload("DDS", [4, 5]),
            new SceneTextureDescriptor(8, 4, mipLevels: mips, bitsPerPixel: 32,
                channels: SceneTextureChannels.Rgba, compression: "None", layout: "linear"),
            "synthetic re-containerization", "synthetic metadata boundary");
        var image = new SceneImage("textures/normal.ddx", new SceneImageSource("DDX", descriptor, original,
            standardPayload: standard, origin: SceneImageOrigin.PlatformCompanion));

        var info = ModelTextureInspector.Inspect(image, 7, TestContext.Current.CancellationToken);

        Assert.Equal(7, info.Index);
        Assert.Equal(image.Name, info.Name);
        Assert.Equal(8, info.Width);
        Assert.Equal(4, info.Height);
        Assert.Equal(8, info.BitsPerPixel);
        Assert.Equal(SceneTextureChannels.Rg, info.Channels);
        Assert.Equal("BC5", info.Compression);
        Assert.Equal("DDX", info.Container);
        Assert.Equal("source-tiles", info.Layout);
        Assert.Equal(SceneColorSpace.Linear, info.ColorSpace);
        Assert.Equal(SceneValueProvenance.Authored, info.ColorSpaceProvenance);
        Assert.Equal("linear channel declaration", info.ColorSpaceEvidence);
        Assert.Equal(original.Sha256, info.Sha256);
        Assert.NotEqual(standard.Payload.Sha256, info.Sha256);
        Assert.Null(info.MissingReason);
        Assert.Null(info.Palette);
        Assert.NotSame(descriptor.MipLevels, info.MipLevels);
        Assert.Equal([0, 2], info.MipLevels.Select(mip => mip.Level));
        Assert.Equal(SceneTextureMipPresence.Missing, info.MipLevels[1].Presence);
    }

    /// <summary>Missing content retains partial original declarations and an explicit reason without a fabricated digest.</summary>
    [Fact]
    public void MissingSourceRetainsUnknownFields()
    {
        var source = new SceneImageSource("native-container", new SceneTextureDescriptor(height: 64),
            null, missingReason: "companion not found");

        var info = ModelTextureInspector.Inspect(new SceneImage("missing.tex", source), 0,
            TestContext.Current.CancellationToken);

        Assert.Null(info.Width);
        Assert.Equal(64, info.Height);
        Assert.Null(info.BitsPerPixel);
        Assert.Equal(SceneTextureChannels.Unknown, info.Channels);
        Assert.Null(info.Compression);
        Assert.Null(info.Layout);
        Assert.Null(info.Sha256);
        Assert.Equal("companion not found", info.MissingReason);
        Assert.Empty(info.MipLevels);
    }

    /// <summary>A produced image without original bytes is neither falsely missing nor assigned its result's original hash.</summary>
    [Fact]
    public void DerivedContentDoesNotReplaceOriginalMetadata()
    {
        var derivation = new SceneImageDerivation("generated", [], payload: new SceneImagePayload("PNG", [9]),
            descriptor: new SceneTextureDescriptor(1, 1, bitsPerPixel: 32, channels: SceneTextureChannels.Rgba));
        var source = new SceneImageSource("source-domain", new SceneTextureDescriptor(height: 128), null,
            derivation: derivation, origin: SceneImageOrigin.Derived);

        var info = ModelTextureInspector.Inspect(new SceneImage("produced", source), 0,
            TestContext.Current.CancellationToken);

        Assert.Null(info.MissingReason);
        Assert.Null(info.Sha256);
        Assert.Null(info.Width);
        Assert.Equal(128, info.Height);
        Assert.Null(info.BitsPerPixel);
        Assert.Equal(SceneTextureChannels.Unknown, info.Channels);
        Assert.Equal("source-domain", info.Container);
    }

    /// <summary>IHDR alone establishes stored channels and sample depth without requiring compressed pixel chunks.</summary>
    /// <param name="depth">The valid PNG sample bit depth.</param>
    /// <param name="colorType">The valid PNG color type.</param>
    /// <param name="bits">The stored bits per pixel before container compression.</param>
    /// <param name="channels">The exact stored channel organization.</param>
    [Theory]
    [InlineData(1, 0, 1, SceneTextureChannels.Luminance)]
    [InlineData(2, 0, 2, SceneTextureChannels.Luminance)]
    [InlineData(4, 0, 4, SceneTextureChannels.Luminance)]
    [InlineData(8, 0, 8, SceneTextureChannels.Luminance)]
    [InlineData(16, 0, 16, SceneTextureChannels.Luminance)]
    [InlineData(8, 2, 24, SceneTextureChannels.Rgb)]
    [InlineData(16, 2, 48, SceneTextureChannels.Rgb)]
    [InlineData(1, 3, 1, SceneTextureChannels.Indexed)]
    [InlineData(2, 3, 2, SceneTextureChannels.Indexed)]
    [InlineData(4, 3, 4, SceneTextureChannels.Indexed)]
    [InlineData(8, 3, 8, SceneTextureChannels.Indexed)]
    [InlineData(8, 4, 16, SceneTextureChannels.LuminanceAlpha)]
    [InlineData(16, 4, 32, SceneTextureChannels.LuminanceAlpha)]
    [InlineData(8, 6, 32, SceneTextureChannels.Rgba)]
    [InlineData(16, 6, 64, SceneTextureChannels.Rgba)]
    public void LegacyPngReportsStoredSamples(byte depth, byte colorType, double bits, SceneTextureChannels channels)
    {
        var bytes = PngHeader(depth, colorType);
        var info = ModelTextureInspector.Inspect(new SceneImage("header.png", bytes), 0,
            TestContext.Current.CancellationToken);

        Assert.Equal(3, info.Width);
        Assert.Equal(5, info.Height);
        Assert.Equal(bits, info.BitsPerPixel);
        Assert.Equal(channels, info.Channels);
        Assert.Equal("PNG", info.Container);
        Assert.Equal("None", info.Compression);
        Assert.Equal(SceneColorSpace.Unknown, info.ColorSpace);
        Assert.Null(info.Palette);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), info.Sha256);
        var mip = Assert.Single(info.MipLevels);
        Assert.Equal(0, mip.Level);
        Assert.Equal(SceneTextureMipPresence.Authored, mip.Presence);
    }

    /// <summary>Invalid required header fields leave inferred values unknown instead of producing plausible metadata.</summary>
    /// <param name="offset">The required header byte to damage.</param>
    /// <param name="value">The invalid replacement value.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(11, 12)]
    [InlineData(12, 0)]
    [InlineData(16, 255)]
    [InlineData(19, 0)]
    [InlineData(23, 0)]
    [InlineData(24, 4)]
    [InlineData(25, 1)]
    [InlineData(26, 1)]
    [InlineData(27, 1)]
    [InlineData(28, 2)]
    public void InvalidLegacyHeaderDoesNotInventMetadata(int offset, byte value)
    {
        var bytes = PngHeader(8, 6);
        bytes[offset] = value;
        var info = ModelTextureInspector.Inspect(new SceneImage("invalid.png", bytes), 0,
            TestContext.Current.CancellationToken);

        Assert.Null(info.Width);
        Assert.Null(info.Height);
        Assert.Null(info.BitsPerPixel);
        Assert.Equal(SceneTextureChannels.Unknown, info.Channels);
        Assert.Null(info.Compression);
        Assert.Null(info.Container);
        Assert.Null(info.ColorSpace);
        Assert.Empty(info.MipLevels);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), info.Sha256);
    }

    /// <summary>A truncated header cannot read beyond the encoded span or borrow metadata from the image label.</summary>
    [Fact]
    public void TruncatedLegacyHeaderRemainsUnknown()
    {
        var info = ModelTextureInspector.Inspect(new SceneImage("claimed.png", PngHeader(8, 6).AsSpan(0, 32)), 0,
            TestContext.Current.CancellationToken);

        Assert.Null(info.Width);
        Assert.Null(info.Container);
        Assert.Null(info.MissingReason);
        Assert.NotNull(info.Sha256);
    }

    /// <summary>Legacy lower levels retain their declared indices and dimensions without decoding their bytes.</summary>
    [Fact]
    public void LegacyMipDeclarationsRemainSeparateFromBase()
    {
        var image = new SceneImage("mipped.png", PngHeader(8, 6), mipLevels: [new SceneImageMipLevel(1, 2, [1])]);
        var info = ModelTextureInspector.Inspect(image, 0, TestContext.Current.CancellationToken);

        Assert.Equal(2, info.MipLevels.Count);
        Assert.Equal(1, info.MipLevels[1].Level);
        Assert.Equal(1, info.MipLevels[1].Width);
        Assert.Equal(2, info.MipLevels[1].Height);
    }

    /// <summary>Conflicting legacy lower dimensions yield unknown metadata instead of an invalid inferred descriptor.</summary>
    [Fact]
    public void IncreasingLegacyMipDimensionsRemainUnknown()
    {
        var image = new SceneImage("invalid-chain.png", PngHeader(8, 6),
            mipLevels: [new SceneImageMipLevel(4, 2, [1])]);
        var info = ModelTextureInspector.Inspect(image, 0, TestContext.Current.CancellationToken);

        Assert.Null(info.Width);
        Assert.Null(info.Container);
        Assert.Empty(info.MipLevels);
    }

    /// <summary>Cancellation and argument checks occur before inspecting either encoded or source metadata.</summary>
    [Fact]
    public void CancellationAndInvalidArgumentsArePreserved()
    {
        var image = new SceneImage("image.png", PngHeader(8, 6));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => ModelTextureInspector.Inspect(image, 0, cancellation.Token));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelTextureInspector.Inspect(image, -1,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => ModelTextureInspector.Inspect(null!, 0,
            TestContext.Current.CancellationToken));
    }

    /// <summary>The read-only payload view observes the owned copy independently of mutable input and copy buffers.</summary>
    [Fact]
    public void PayloadContentViewRetainsOwnedBytes()
    {
        byte[] bytes = [1, 2, 3];
        var payload = new SceneImagePayload("native", bytes);
        bytes[0] = 9;
        var copy = payload.CopyContent();
        copy[1] = 8;

        ReadOnlySpan<byte> expected = [1, 2, 3];
        Assert.True(payload.Content.SequenceEqual(expected));
        Assert.Equal(3, payload.Content.Length);
    }

    /// <summary>Creates IHDR-only encoded data to prove inspection does not depend on a pixel decoder.</summary>
    /// <param name="depth">The requested sample bit depth.</param>
    /// <param name="colorType">The requested PNG color type.</param>
    /// <returns>A 33-byte PNG header with positive dimensions and no pixel chunks.</returns>
    private static byte[] PngHeader(byte depth, byte colorType)
    {
        var bytes = new byte[33];
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        signature.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), 13);
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), 3);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), 5);
        bytes[24] = depth;
        bytes[25] = colorType;
        return bytes;
    }
}
