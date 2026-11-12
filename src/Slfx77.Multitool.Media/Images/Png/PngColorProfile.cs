// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using ImageMagick;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Retains source ICC bytes separately when a valid PNG needs a different active color profile.</summary>
/// <remarks>
///     PNG permits only gray/RGB active profiles. CMYK, Lab and gray-to-RGBA conversions use native ICC
///     conversion to sRGB; original profiles remain non-active provenance, never mislabeled as RGB profiles.
///     At most sixteen MiB of original profiles are retained per operation. This explicit metadata admission
///     prevents unbounded provenance expansion; it is not a limit on native decoder/cache workspace.
/// </remarks>
internal static class PngColorProfile
{
    internal const int MaximumProfileBytes = 16 * 1024 * 1024;

    /// <summary>Reads the original PNG ICC bytes under the same aggregate provenance bound used by native sources.</summary>
    internal static byte[] ReadPngProfile(PngImageSequence image, CancellationToken cancellationToken)
    {
        var profiles = image.Metadata.Where(chunk => chunk.Type == "iCCP").ToArray();
        if (profiles.Length != 1)
        {
            throw new InvalidDataException("PNG must contain exactly one active ICC profile.");
        }

        var data = profiles[0].Data;
        var nameEnd = data.AsSpan().IndexOf((byte)0);
        if (nameEnd < 1 || nameEnd + 2 >= data.Length || data[nameEnd + 1] != 0)
        {
            throw new InvalidDataException("The PNG ICC profile has invalid framing.");
        }

        using var input = new MemoryStream(data, nameEnd + 2, data.Length - nameEnd - 2, false);
        using var inflate = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[65536];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = inflate.Read(buffer);
            if (read == 0)
            {
                break;
            }

            if (output.Length + read > MaximumProfileBytes)
            {
                throw new NotSupportedException("Original ICC profiles exceed the sixteen-MiB provenance allowance.");
            }

            output.Write(buffer, 0, read);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return output.ToArray();
    }

    /// <summary>Publishes a valid sRGB working profile and retains the prior profile/color declarations as non-active text.</summary>
    internal static void ReplaceWithSrgb(PngImageSequence image, byte[] originalProfile,
        CancellationToken cancellationToken)
    {
        var background = image.Metadata.Find(chunk => chunk.Type == "bKGD").Data;
        if (background is not null)
        {
            if (background.Length != 2)
            {
                throw new InvalidDataException("The grayscale PNG background has an invalid extent.");
            }

            var maximum = (1u << image.SourceBitDepth) - 1;
            var sample = BinaryPrimitives.ReadUInt16BigEndian(background);
            if (sample > maximum)
            {
                throw new InvalidDataException("The PNG background sample exceeds its source precision.");
            }

            var word = checked((ushort)(((ulong)sample * 65535 + maximum / 2) / maximum));
            var pixels = new byte[8];
            for (var channel = 0; channel < 3; channel++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(pixels.AsSpan(channel * 2), word);
            }

            BinaryPrimitives.WriteUInt16LittleEndian(pixels.AsSpan(6), ushort.MaxValue);
            var singleton = new PngImageSequence
                { Width = 1, Height = 1, BitsPerSample = 16, SourceBitDepth = 16, SourceColorType = 0 };
            singleton.Frames.Add(new PngImageFrame { Pixels = pixels });
            using var encoded = new MemoryStream();
            RawPngEncoder.EncodeSequenceAsync(singleton, 0, 16, encoded, cancellationToken).GetAwaiter().GetResult();
            encoded.Position = 0;
            image.ConvertedBackground =
                NativePngTransform.DecodeProfiledPngPatch(encoded, 1, 1, originalProfile, cancellationToken)[..3];
        }

        var originalColors = image.Metadata.Where(chunk => IsColorDeclaration(chunk.Type) && chunk.Type != "iCCP")
            .Select(chunk => (chunk.Type, Base64: Convert.ToBase64String(chunk.Data))).ToArray();
        if (originalColors.Sum(chunk => (long)chunk.Base64.Length) > MaximumProfileBytes * 2L)
        {
            throw new NotSupportedException("Original color declarations exceed the bounded provenance allowance.");
        }

        var retained = image.Metadata
            .Select((chunk, index) => (Chunk: chunk, After: image.MetadataAfterImageData.Contains(index)))
            .Where(item => !IsColorDeclaration(item.Chunk.Type)).ToArray();
        image.Metadata.Clear();
        image.MetadataAfterImageData.Clear();
        foreach (var item in retained)
        {
            if (item.After)
            {
                image.MetadataAfterImageData.Add(image.Metadata.Count);
            }

            image.Metadata.Add(item.Chunk);
        }

        AddActiveProfile(image, ColorProfiles.SRGB.ToByteArray(), cancellationToken);
        AddProvenance(image, [(0, originalProfile)], originalColors, cancellationToken);
    }

    /// <summary>Writes an already selected active ICC profile without applying or altering it.</summary>
    internal static void AddActiveProfile(PngImageSequence image, byte[] profile, CancellationToken cancellationToken)
    {
        if (profile.Length > MaximumProfileBytes)
        {
            throw new NotSupportedException("The active ICC profile exceeds the sixteen-MiB metadata allowance.");
        }

        using var output = new MemoryStream();
        output.Write("ICC profile\0\0"u8);
        Compress(output, profile, cancellationToken);
        image.Metadata.Add(("iCCP", output.ToArray()));
    }

    /// <summary>Stores original profile bytes in compressed, explicitly non-active provenance text with frame identities.</summary>
    internal static void AddProvenance(PngImageSequence image, IReadOnlyList<(int Frame, byte[] Profile)> profiles,
        IReadOnlyList<(string Type, string Base64)>? originalColorDeclarations, CancellationToken cancellationToken)
    {
        long length = 0;
        foreach (var item in profiles)
        {
            length = checked(length + item.Profile.Length);
        }

        if (length > MaximumProfileBytes)
        {
            throw new NotSupportedException("Original ICC profiles exceed the sixteen-MiB provenance allowance.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var text = new MemoryStream();
        using (var writer = new Utf8JsonWriter(text))
        {
            writer.WriteStartObject();
            writer.WriteString("policy",
                "original profiles are provenance only; active samples use the PNG ICC profile");
            writer.WriteStartArray("profiles");
            foreach (var item in profiles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writer.WriteStartObject();
                writer.WriteNumber("frame", item.Frame);
                writer.WriteBase64String("base64", item.Profile);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            if (originalColorDeclarations is null)
            {
                writer.WriteNull("originalColorDeclarations");
            }
            else
            {
                writer.WriteStartArray("originalColorDeclarations");
                foreach (var declaration in originalColorDeclarations)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.WriteStartObject();
                    writer.WriteString("Type", declaration.Type);
                    writer.WriteString("Base64", declaration.Base64);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var output = new MemoryStream();
        output.Write("Multitool original color profiles\0\x01\0\0\0"u8);
        Compress(output, text.ToArray(), cancellationToken);
        image.Metadata.Add(("iTXt", output.ToArray()));
    }

    /// <summary>Compresses only bounded owned metadata, checking cancellation between physical input blocks.</summary>
    private static void Compress(Stream destination, byte[] data, CancellationToken cancellationToken)
    {
        using var compressor = new ZLibStream(destination, CompressionLevel.Optimal, true);
        for (var offset = 0; offset < data.Length; offset += 65536)
        {
            cancellationToken.ThrowIfCancellationRequested();
            compressor.Write(data.AsSpan(offset, Math.Min(65536, data.Length - offset)));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Recognizes active color declarations that would contradict an explicit ICC conversion to sRGB.</summary>
    private static bool IsColorDeclaration(string type)
    {
        return type is "iCCP" or "gAMA" or "cHRM" or "sRGB" or "cICP" or "mDCV" or "cLLI" or "bKGD" or "sBIT" or "sPLT";
    }
}
