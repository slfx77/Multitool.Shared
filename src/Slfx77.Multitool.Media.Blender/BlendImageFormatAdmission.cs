// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Selects bounded supplied numeric image projections for measured DDS loader failures.</summary>
/// <remarks>
///     HALF storage retains its original words. BC5 signed Float32 derivations additionally compare every level-zero
///     component to the original block equations. Neither path qualifies Blender loading, filtering or rendered fidelity.
/// </remarks>
internal static class BlendImageFormatAdmission
{
    private const int MaximumDimension = 32768;
    private const long MaximumPixels = 32L * 1024 * 1024;
    private const int MaximumHeaderBytes = 65536;
    private const uint Dx10 = 0x30315844;

    /// <summary>Returns a narrowly applicable candidate decision, or null for an unrelated existing image path.</summary>
    /// <param name="source">Original immutable bytes and separately declared alternatives.</param>
    /// <param name="token">Cancellation between bounded header attributes and scanline records.</param>
    /// <returns>A selected packing and its native-qualification limitation; no external files or tools are accessed.</returns>
    internal static (BlenderPackageImagePacking Packing, string Detail)? Select(SceneImageSource source,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (source.Original is not { } original || !IsContainer(original.Container, "dds"))
        {
            return null;
        }

        var bytes = original.Content;
        if (bytes.Length < 128 || U32(bytes, 0) != 0x20534444)
        {
            return Refused(
                "The declared DDS has no complete DDS header; packed bytes do not establish a usable native image.");
        }

        if (U32(bytes, 4) != 124 || U32(bytes, 76) != 32)
        {
            return Refused("The DDS header or pixel-format record has an inconsistent size.");
        }

        var fourCc = (U32(bytes, 80) & 4) != 0 ? U32(bytes, 84) : 0;
        if (fourCc == Dx10 && bytes.Length < 148)
        {
            return Refused("The DDS declares DX10 but its format header is truncated.");
        }

        var code = fourCc == Dx10 ? U32(bytes, 128) : 0;
        if (!HasMatchingDdsIdentity(source.Descriptor, fourCc, code))
        {
            return Refused(
                "The DDS descriptor's format identity contradicts the retained header; unrelated-format routing cannot qualify it.");
        }

        var format = fourCc switch
        {
            0x53354342 => Format.Bc5Snorm,
            113 => Format.Rgba16FloatLegacy,
            Dx10 => code switch
            {
                84 => Format.Bc5Snorm,
                31 => Format.Rgba8Snorm,
                10 => Format.Rgba16FloatDx10,
                _ => Format.Other
            },
            _ => Format.Other
        };
        if (format == Format.Other)
        {
            return null;
        }

        try
        {
            if (format == Format.Bc5Snorm)
            {
                BlendSnormImageAdmission.Require(source, token);
                return (BlenderPackageImagePacking.Derivation,
                    "Source-bound BC5 SNORM level zero is lowered to signed Float32 RG in FLOAT EXR. Comparing every stored component to the original block equations establishes the rational-decoder component bound of 2^-25; hardware decoding, image filtering, normal reconstruction and rendered direction are not covered. Original DDS bytes and all authored mip levels remain in the source snapshot; Blender uses its own sampling/mip behavior.");
            }

            var (width, height) = RequireSourceHeader(bytes, source.Descriptor, format, token);
            if (format is Format.Bc5Snorm or Format.Rgba8Snorm)
            {
                return Refused(
                    "The measured SNORM DDS loader failed. No source-bound precision contract admits a signed-to-EXR fallback; the original numeric domain remains retained and unsupported.");
            }

            if (source.StandardPayload is not { } standard || !IsContainer(standard.Payload.Container, "exr"))
            {
                return Refused(
                    "The measured half-float DDS loader failed and no explicitly supplied HALF EXR standard payload is eligible.");
            }

            RequireSelectedAlpha(bytes, source.Descriptor, standard.Descriptor, format);
            RequireHalfExr(standard.Payload.Content, standard.Descriptor, width, height, token);
            return (BlenderPackageImagePacking.StandardPayload,
                "A supplied single-surface HALF EXR passes bounded header admission for a measured half-DDS loader failure. Original bytes and the reader's lossless note/evidence remain retained; source-derived numeric comparison after a fresh saved-file reopen is still required.");
        }
        catch (InvalidDataException failure)
        {
            return Refused(format == Format.Bc5Snorm ? "BC5 SNORM unsupported: " + failure.Message : failure.Message);
        }
    }

    /// <summary>Retains the source payload while reporting missing native qualification.</summary>
    private static (BlenderPackageImagePacking Packing, string Detail) Refused(string detail)
    {
        return (BlenderPackageImagePacking.Original, detail);
    }

    /// <summary>Checks known DXGI and FourCC identities before an unrelated-format branch can hide a contradiction.</summary>
    private static bool HasMatchingDdsIdentity(SceneTextureDescriptor descriptor, uint fourCc, uint code)
    {
        if (descriptor.PixelFormatNamespace is null)
        {
            return true;
        }

        if (fourCc == Dx10 || descriptor.PixelFormatNamespace.Equals("DXGI", StringComparison.OrdinalIgnoreCase))
        {
            return fourCc == Dx10 &&
                   descriptor.PixelFormatNamespace.Equals("DXGI", StringComparison.OrdinalIgnoreCase) &&
                   descriptor.PixelFormatCode == code.ToString(CultureInfo.InvariantCulture);
        }

        if (!descriptor.PixelFormatNamespace.Equals("FourCC", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        Span<byte> literal = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(literal, fourCc);
        var printable = fourCc != 0;
        foreach (var value in literal)
        {
            printable &= value is >= 32 and <= 126;
        }

        var identity = printable ? Encoding.ASCII.GetString(literal) : fourCc.ToString(CultureInfo.InvariantCulture);
        return fourCc != 0 && descriptor.PixelFormatCode == identity;
    }

    /// <summary>Checks exact measured identity and the single source surface needed for a lossless fallback.</summary>
    private static (int Width, int Height) RequireSourceHeader(ReadOnlySpan<byte> bytes,
        SceneTextureDescriptor descriptor, Format format, CancellationToken token)
    {
        Require(U32(bytes, 4) == 124 && U32(bytes, 76) == 32 && (U32(bytes, 80) & 4) != 0,
            "The measured DDS identity has an inconsistent header or pixel-format declaration.");
        Require((U32(bytes, 8) & 0x1007) == 0x1007, "The measured DDS header omits required surface declarations.");
        var width = Dimension(U32(bytes, 16));
        var height = Dimension(U32(bytes, 12));
        Require((long)width * height <= MaximumPixels, "DDS fallback dimensions exceed the bounded pixel allowance.");
        var dx10 = format != Format.Rgba16FloatLegacy;
        Require(!dx10 || bytes.Length >= 148, "The measured DDS has a truncated DX10 header.");
        Require(U32(bytes, 24) <= 1 && U32(bytes, 28) <= 1 && (U32(bytes, 112) & 0x20fe00) == 0 &&
                (!dx10 || (U32(bytes, 132) == 3 && U32(bytes, 140) == 1 && (U32(bytes, 136) & 4) == 0)),
            "A HALF EXR fallback cannot replace authored DDS mip chains, cube faces, volumes or arrays.");
        var code = dx10 ? U32(bytes, 128) : 113;
        RequireFormatDescriptor(descriptor, dx10 ? "DXGI" : "FourCC", code.ToString(CultureInfo.InvariantCulture));
        var channels = format == Format.Bc5Snorm ? SceneTextureChannels.Rg : SceneTextureChannels.Rgba;
        var bitDepthMatches = format switch
        {
            Format.Bc5Snorm => descriptor.BitsPerPixel is null or 8,
            Format.Rgba8Snorm => descriptor.BitsPerPixel is null or 32,
            _ => descriptor.BitsPerPixel is null or 64
        };
        Require((descriptor.Channels == SceneTextureChannels.Unknown || descriptor.Channels == channels) &&
                bitDepthMatches,
            "The DDS descriptor contradicts the typed source channels or bits per pixel.");
        if (format is Format.Rgba16FloatDx10 or Format.Rgba16FloatLegacy)
        {
            // An absent flag leaves the word unspecified. This profile carries tightly packed HALF rows;
            // a declared padded/short row cannot be replaced by an unpadded EXR projection.
            Require((U32(bytes, 8) & 8) == 0 || U32(bytes, 20) == (uint)width * 8,
                "The declared HALF DDS row pitch differs from its tightly packed source surface.");
            _ = RequireSourceAlpha(bytes, descriptor, format);
        }

        RequireSurface(descriptor, width, height, token);
        var length = format switch
        {
            Format.Bc5Snorm => ((long)width + 3) / 4 * (((long)height + 3) / 4) * 16,
            Format.Rgba8Snorm => (long)width * height * 4,
            _ => (long)width * height * 8
        };
        Require(bytes.Length == (dx10 ? 148 : 128) + length,
            "The measured DDS single-surface payload length differs from its typed dimensions.");
        return (width, height);
    }

    /// <summary>Checks DDS alpha metadata without inventing or changing an unknown descriptor.</summary>
    private static SceneAlphaMeaning RequireSourceAlpha(ReadOnlySpan<byte> bytes,
        SceneTextureDescriptor descriptor, Format format)
    {
        var encoded = SceneAlphaMeaning.Unknown;
        if (format == Format.Rgba16FloatDx10)
        {
            // DDS_HEADER_DXT10.miscFlags2: low three bits are alpha mode, upper bits reserved.
            // Reject unsupported bits rather than assigning them a reader-invented interpretation.
            encoded = U32(bytes, 144) switch
            {
                0 => SceneAlphaMeaning.Unknown,
                1 => SceneAlphaMeaning.Straight,
                2 => SceneAlphaMeaning.Premultiplied,
                3 => SceneAlphaMeaning.Opaque,
                4 when descriptor.AlphaMeaning == SceneAlphaMeaning.Auxiliary => SceneAlphaMeaning.Auxiliary,
                4 => throw new InvalidDataException(
                    "DDS custom alpha needs an explicit compatible original Auxiliary declaration."),
                _ => throw new InvalidDataException("The HALF DDS alpha mode or reserved flags are unsupported.")
            };
        }

        Require(encoded == SceneAlphaMeaning.Unknown || descriptor.AlphaMeaning == SceneAlphaMeaning.Unknown ||
                descriptor.AlphaMeaning == encoded,
            "The HALF DDS alpha mode contradicts its original descriptor.");
        return descriptor.AlphaMeaning == SceneAlphaMeaning.Unknown ? encoded : descriptor.AlphaMeaning;
    }

    /// <summary>Retains known alpha interpretation in the selected metadata consumed by the Blender loader.</summary>
    private static void RequireSelectedAlpha(ReadOnlySpan<byte> bytes, SceneTextureDescriptor original,
        SceneTextureDescriptor selected, Format format)
    {
        var sourceMeaning = RequireSourceAlpha(bytes, original, format);
        Require(selected.AlphaMeaning == sourceMeaning,
            "The HALF EXR descriptor changes, omits or invents the source alpha interpretation.");
    }

    /// <summary>Checks a small scanline HALF EXR structurally; it never asserts source sample equality.</summary>
    private static void RequireHalfExr(ReadOnlySpan<byte> bytes, SceneTextureDescriptor descriptor,
        int width, int height, CancellationToken token)
    {
        RequireExr(bytes, descriptor, width, height, false, token);
    }

    /// <summary>Checks the shared fixed scanline profile; sample precision is explicit, never inferred from the container.</summary>
    internal static void RequireExr(ReadOnlySpan<byte> bytes, SceneTextureDescriptor descriptor,
        int width, int height, bool float32, CancellationToken token)
    {
        Require(bytes.Length >= 9 && U32(bytes, 0) == 20000630 && U32(bytes, 4) == 2,
            "The fallback must be an unflagged single-part OpenEXR version 2 scanline image.");
        RequireSurface(descriptor, width, height, token);
        RequireFormatDescriptor(descriptor, "OpenEXR", float32 ? "FLOAT" : "HALF");
        Require(descriptor.Channels is SceneTextureChannels.Unknown or SceneTextureChannels.Rgba &&
                (descriptor.BitsPerPixel is null || descriptor.BitsPerPixel == (float32 ? 128 : 64)),
            "The EXR descriptor contradicts its four declared numeric channels.");
        var offset = 8;
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            token.ThrowIfCancellationRequested();
            Require(offset < Math.Min(bytes.Length, MaximumHeaderBytes),
                "The EXR header is truncated or exceeds its allowance.");
            var name = Name(bytes, ref offset);
            if (name.Length == 0)
            {
                break;
            }

            Require(names.Count < 64 && names.Add(name),
                "The EXR header repeats an attribute or exceeds its attribute allowance.");
            var type = Name(bytes, ref offset);
            var length = U32(bytes, offset);
            offset += 4;
            Require(length <= MaximumHeaderBytes && offset <= Math.Min(bytes.Length, MaximumHeaderBytes) - length,
                "The EXR attribute exceeds its bounded header or retained bytes.");
            var value = bytes.Slice(offset, (int)length);
            offset += (int)length;
            RequireAttribute(name, type, value, width, height, float32, token);
        }

        Require(names.Count == 8,
            "The EXR fallback omits a required scanline attribute.");
        var table = offset;
        var rowBytes = checked(width * (float32 ? 16 : 8));
        var next = table + height * 8L;
        Require(next <= bytes.Length, "The EXR scanline offset table is truncated.");
        for (var row = 0; row < height; row++)
        {
            token.ThrowIfCancellationRequested();
            var stored = BinaryPrimitives.ReadUInt64LittleEndian(bytes.Slice(table + row * 8, 8));
            Require(stored == (ulong)next && next + 8L + rowBytes <= bytes.Length,
                "The EXR scanlines overlap, escape the payload or omit declared samples.");
            Require(U32(bytes, (int)next) == row && U32(bytes, (int)next + 4) == rowBytes,
                "The EXR scanline identity or byte count differs from the declared surface.");
            next += 8L + rowBytes;
        }

        Require(next == bytes.Length, "The EXR fallback has unaccounted trailing data.");
    }

    /// <summary>Admits only the eight required attributes; duplicate names are separately refused before this call.</summary>
    private static void RequireAttribute(string name, string type, ReadOnlySpan<byte> value,
        int width, int height, bool float32, CancellationToken token)
    {
        switch (name)
        {
            case "channels":
                Require(type == "chlist", "The EXR channels attribute has the wrong type.");
                RequireChannels(value, float32, token);
                break;
            case "compression":
                Require(type == "compression" && value.Length == 1 && value[0] == 0,
                    "Only uncompressed EXR fallback scanlines are admitted.");
                break;
            case "dataWindow":
            case "displayWindow":
                Require(type == "box2i" && value.Length == 16 && U32(value, 0) == 0 && U32(value, 4) == 0 &&
                        U32(value, 8) == width - 1 && U32(value, 12) == height - 1,
                    "The EXR windows must match the original zero-origin surface dimensions.");
                break;
            case "lineOrder":
                Require(type == "lineOrder" && value.Length == 1 && value[0] == 0,
                    "Only increasing-Y EXR fallback scanlines are admitted.");
                break;
            case "pixelAspectRatio":
            case "screenWindowWidth":
                Require(type == "float" && value.Length == 4 && U32(value, 0) == 0x3f800000,
                    "The EXR fallback carries an unsupported pixel or screen scale.");
                break;
            case "screenWindowCenter":
                Require(type == "v2f" && value.Length == 8 && U32(value, 0) == 0 && U32(value, 4) == 0,
                    "The EXR fallback carries an unsupported screen origin.");
                break;
            default:
                throw new InvalidDataException(
                    "An EXR fallback attribute is outside the bounded source-preserving profile.");
        }
    }

    /// <summary>Requires ordered A/B/G/R HALF channels without subsampling or unrecognized channel semantics.</summary>
    private static void RequireChannels(ReadOnlySpan<byte> bytes, bool float32, CancellationToken token)
    {
        var offset = 0;
        foreach (var expected in "ABGR")
        {
            token.ThrowIfCancellationRequested();
            var name = Name(bytes, ref offset);
            Require(name.Length == 1 && name[0] == expected && offset <= bytes.Length - 16,
                "The EXR fallback channel order or cardinality differs from A/B/G/R.");
            Require(U32(bytes, offset) == (float32 ? 2 : 1) && U32(bytes, offset + 4) == 0 &&
                    U32(bytes, offset + 8) == 1 && U32(bytes, offset + 12) == 1,
                "The EXR fallback must retain four channels at the declared precision and unit sampling.");
            offset += 16;
        }

        Require(offset == bytes.Length - 1 && bytes[offset] == 0,
            "The EXR channel list has extra or missing channels.");
    }

    /// <summary>Checks descriptor agreement without filling any previously unknown source fields.</summary>
    private static void RequireSurface(SceneTextureDescriptor descriptor, int width, int height,
        CancellationToken token)
    {
        Require((descriptor.Width is null || descriptor.Width == width) &&
                (descriptor.Height is null || descriptor.Height == height) &&
                descriptor.Depth is null or 1 && descriptor.ArrayLayers is null or 1 && descriptor.IsCube != true,
            "The texture descriptor contradicts the fallback's single 2D surface.");
        foreach (var mip in descriptor.MipLevels)
        {
            token.ThrowIfCancellationRequested();
            Require(mip.Level == 0 && mip.Presence == SceneTextureMipPresence.Authored &&
                    (mip.Width is null || mip.Width == width) && (mip.Height is null || mip.Height == height) &&
                    mip.Depth is null or 1,
                "A fallback cannot discard a source mip or replace missing/unknown authored coverage.");
        }
    }

    /// <summary>Compares an explicit format identity exactly, accepting absent descriptive identity without inventing it.</summary>
    private static void RequireFormatDescriptor(SceneTextureDescriptor descriptor, string space, string code)
    {
        Require(descriptor.PixelFormatNamespace is null ||
                (string.Equals(descriptor.PixelFormatNamespace, space, StringComparison.OrdinalIgnoreCase) &&
                 string.Equals(descriptor.PixelFormatCode, code, StringComparison.OrdinalIgnoreCase)),
            "The texture descriptor's format identity contradicts the retained encoded header.");
    }

    /// <summary>Reads one bounded ASCII attribute/channel name without accepting hidden non-ASCII aliases.</summary>
    private static string Name(ReadOnlySpan<byte> bytes, ref int offset)
    {
        var start = offset;
        while (offset < bytes.Length && offset - start <= 31 && bytes[offset] != 0)
        {
            Require(bytes[offset] is >= 32 and <= 126, "An EXR header name is not bounded printable ASCII.");
            offset++;
        }

        Require(offset < bytes.Length && offset - start <= 31 && bytes[offset] == 0,
            "An EXR header name is unterminated or too long.");
        var name = Encoding.ASCII.GetString(bytes[start..offset]);
        offset++;
        return name;
    }

    /// <summary>Reads a retained little-endian header integer only inside the supplied span.</summary>
    private static uint U32(ReadOnlySpan<byte> bytes, int offset)
    {
        Require(offset >= 0 && offset <= bytes.Length - 4, "An encoded texture header is truncated.");
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
    }

    /// <summary>Admits dimensions before multiplication and offset arithmetic.</summary>
    private static int Dimension(uint value)
    {
        Require(value is > 0 and <= MaximumDimension, "A texture dimension is zero or exceeds the fallback allowance.");
        return (int)value;
    }

    /// <summary>Normalizes only the conventional container label, never encoded format identity.</summary>
    private static bool IsContainer(string actual, string expected)
    {
        return actual.Trim().TrimStart('.').Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reports an unsupported candidate while preserving all immutable source declarations.</summary>
    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(message);
        }
    }

    private enum Format
    {
        Other,
        Bc5Snorm,
        Rgba8Snorm,
        Rgba16FloatDx10,
        Rgba16FloatLegacy
    }
}
