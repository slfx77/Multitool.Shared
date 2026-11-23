// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;
using static Slfx77.Multitool.Media.Blender.Package.BlenderPackageValues;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Maps images to manifest rows and plans one archive entry per distinct stored payload, keyed by SHA-256.</summary>
/// <remarks>
///     The selected payload is checked against the image before any byte is written; the writer never decodes
///     pixels, never re-encodes and hashes only a legacy PNG image, whose payload carries no digest of its own.
/// </remarks>
internal static class BlenderPackageImageMapper
{
    /// <summary>Maps every image in index order and registers the distinct payload entries.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <param name="packing">The admission's per-image packing decisions.</param>
    /// <param name="entries">Receives one entry per distinct <c>images/&lt;sha256&gt;.&lt;ext&gt;</c> path, ordinal order.</param>
    /// <param name="cancellationToken">Cancellation checked per image.</param>
    /// <returns>Image manifests in document order.</returns>
    /// <exception cref="InvalidDataException">A packing decision names a payload the image does not carry.</exception>
    internal static IReadOnlyList<BlenderPackageImageManifest> Map(ModelDocument document,
        IReadOnlyList<BlenderPackageImagePacking> packing, SortedDictionary<string, BlenderPackageEntry> entries,
        CancellationToken cancellationToken)
    {
        var colorBound = new HashSet<int>();
        var dataBound = new HashSet<int>();
        CollectRoles(document, colorBound, dataBound);
        var images = new List<BlenderPackageImageManifest>(document.Images.Count);
        for (var index = 0; index < document.Images.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = document.Images[index];
            var colorSpace = colorBound.Contains(index)
                ? dataBound.Contains(index) ? "Mixed" : "sRGB"
                : dataBound.Contains(index)
                    ? "Non-Color"
                    : null;
            images.Add(MapImage(image, index, packing[index], colorSpace, entries));
        }

        return images.AsReadOnly();
    }

    /// <summary>Maps one image under its packing decision and registers its payload entry when it has one.</summary>
    /// <param name="image">The immutable image.</param>
    /// <param name="index">The document image index, for messages.</param>
    /// <param name="packing">The admission's decision for this image.</param>
    /// <param name="colorSpace">The role-derived color space, or null when unbound.</param>
    /// <param name="entries">The distinct payload entries.</param>
    /// <returns>The image row.</returns>
    private static BlenderPackageImageManifest MapImage(SceneImage image, int index, BlenderPackageImagePacking packing,
        string? colorSpace, SortedDictionary<string, BlenderPackageEntry> entries)
    {
        var label = "image " + Invariant(index) + " ('" + image.Name + "')";
        var source = image.Source;
        if (packing == BlenderPackageImagePacking.LegacyPng)
        {
            if (source is not null)
            {
                Fail("The " + label + " carries a source form and cannot be packed as a legacy PNG.");
            }

            if (image.ByteLength == 0)
            {
                Fail("The " + label + " has no legacy PNG bytes.");
            }

            var bytes = image.CopyContent();
            if (!HasPngSignature(bytes))
            {
                Fail("The " + label + " legacy bytes are not a PNG.");
            }

            var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
            var path = Register(entries, sha256, "png", (stream, token) => stream.WriteAsync(bytes, token));
            return new BlenderPackageImageManifest(image.Name, Name(packing), path, sha256, bytes.Length, "png", null,
                colorSpace,
                null, null, null, null, null, null, null, null, Array.Empty<BlenderPackageDisplayTransformManifest>(),
                image.MipLevels.Count, image.ExtrasJson);
        }

        if (source is null)
        {
            throw new InvalidDataException("The " + label +
                                           " has no source form; only the legacy PNG packing applies.");
        }

        var descriptor = MapDescriptor(source.Descriptor);
        var location = MapLocation(source.Location);
        var derivation = MapDerivation(source.Derivation);
        var transforms = MapDisplayTransforms(source.DisplayTransforms);
        var origin = Name(source.Origin);
        if (packing == BlenderPackageImagePacking.Missing)
        {
            if (source.Original is not null)
            {
                Fail("The " + label + " has original content and cannot be packed as missing.");
            }

            var reason = source.MissingReason ?? "no original content";
            return new BlenderPackageImageManifest(image.Name, Name(packing), null, null, null, null, reason,
                colorSpace,
                source.Container, descriptor, null, origin, location, null, null, derivation, transforms, 0,
                image.ExtrasJson);
        }

        SceneImagePayload payload;
        BlenderPackageTextureDescriptorManifest? payloadDescriptor = null;
        string? note = null;
        string? evidence = null;
        switch (packing)
        {
            case BlenderPackageImagePacking.Original:
                if (source.Original is null)
                {
                    Fail("The " + label + " has no original bytes to pack.");
                }

                payload = source.Original!;
                break;
            case BlenderPackageImagePacking.StandardPayload:
                if (source.StandardPayload is null)
                {
                    Fail("The " + label + " declares no standard payload to pack.");
                }

                payload = source.StandardPayload!.Payload;
                payloadDescriptor = MapDescriptor(source.StandardPayload.Descriptor);
                note = source.StandardPayload.Note;
                evidence = source.StandardPayload.Evidence;
                break;
            case BlenderPackageImagePacking.Derivation:
                if (source.Derivation?.Payload is null)
                {
                    Fail("The " + label + " carries no produced payload to pack.");
                }

                payload = source.Derivation!.Payload!;
                payloadDescriptor = source.Derivation.Descriptor is { } produced ? MapDescriptor(produced) : null;
                break;
            default:
                throw new InvalidDataException("The " + label + " has an undefined packing decision.");
        }

        var extension = Extension(payload.Container);
        var stored = Register(entries, payload.Sha256, extension, payload.WriteToAsync);
        return new BlenderPackageImageManifest(image.Name, Name(packing), stored, payload.Sha256, payload.ByteLength,
            payload.Container, null, colorSpace, source.Container, descriptor, payloadDescriptor, origin, location,
            note,
            evidence, derivation, transforms, 0, image.ExtrasJson);
    }

    /// <summary>Registers the payload path once; a second image with the same bytes and extension shares the entry.</summary>
    /// <param name="entries">The distinct payload entries.</param>
    /// <param name="sha256">The lowercase digest of the bytes.</param>
    /// <param name="extension">The sanitized container extension.</param>
    /// <param name="write">The deferred write of the bytes.</param>
    /// <returns>The entry path.</returns>
    private static string Register(SortedDictionary<string, BlenderPackageEntry> entries, string sha256,
        string extension,
        Func<Stream, CancellationToken, ValueTask> write)
    {
        var path = "images/" + sha256 + "." + extension;
        if (!entries.ContainsKey(path))
        {
            entries.Add(path, new BlenderPackageEntry(path, write, false));
        }

        return path;
    }

    /// <summary>Derives a lowercase alphanumeric extension from a container label so Blender sees a real file type.</summary>
    /// <param name="container">The payload's container label, such as <c>DDS</c>, <c>PNG</c> or <c>TGA</c>.</param>
    /// <returns>The label's lowercase letters and digits, or <c>bin</c> when nothing usable remains.</returns>
    private static string Extension(string container)
    {
        var characters = new List<char>(container.Length);
        foreach (var character in container)
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                characters.Add(char.ToLowerInvariant(character));
            }
        }

        if (characters.Count == 0 || characters.Count > 16)
        {
            return "bin";
        }

        return new string(characters.ToArray());
    }

    /// <summary>Checks the eight-byte PNG signature.</summary>
    /// <param name="bytes">The legacy image bytes.</param>
    /// <returns>Whether the bytes begin with the PNG signature.</returns>
    private static bool HasPngSignature(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        return bytes.StartsWith(signature);
    }

    /// <summary>Records which images are bound as color and which as data, from every portable slot and source layer.</summary>
    /// <param name="document">The document whose materials are inspected.</param>
    /// <param name="colorBound">Receives image indices bound by a color role.</param>
    /// <param name="dataBound">Receives image indices bound by a data role.</param>
    private static void CollectRoles(ModelDocument document, HashSet<int> colorBound, HashSet<int> dataBound)
    {
        foreach (var material in document.Materials)
        {
            Bind(colorBound, material.Texture);
            Bind(colorBound, material.EmissiveTexture);
            Bind(colorBound, material.SpecularColorTexture);
            Bind(dataBound, material.NormalTexture);
            Bind(dataBound, material.MetallicRoughnessTexture);
            Bind(dataBound, material.SpecularTexture);
            Bind(dataBound, material.OcclusionTexture);
            Bind(dataBound, material.TransmissionTexture);
            Bind(dataBound, material.ClearcoatTexture);
            Bind(dataBound, material.ClearcoatRoughnessTexture);
            Bind(dataBound, material.ClearcoatNormalTexture);
            if (material.Source is not { } source)
            {
                continue;
            }

            foreach (var layer in source.Layers)
            {
                (IsColorRole(layer.Role) ? colorBound : dataBound).Add(layer.Binding.ImageIndex);
            }
        }
    }

    /// <summary>Adds an optional binding's image to a role set.</summary>
    /// <param name="set">The color or data set.</param>
    /// <param name="binding">The optional slot.</param>
    private static void Bind(HashSet<int> set, SceneTextureBinding? binding)
    {
        if (binding is { } value)
        {
            set.Add(value.ImageIndex);
        }
    }

    /// <summary>Classifies a layer role as color (sRGB) or data (Non-Color) for Blender's image color space.</summary>
    /// <param name="role">The declared role.</param>
    /// <returns>True for a color role.</returns>
    /// <exception cref="InvalidDataException">The role is not one of the fourteen declared roles.</exception>
    private static bool IsColorRole(SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor or SceneTextureLayerRole.Glow or SceneTextureLayerRole.Detail or
                SceneTextureLayerRole.Dark or SceneTextureLayerRole.Decal or SceneTextureLayerRole.LightMap or
                SceneTextureLayerRole.SpecularColor or SceneTextureLayerRole.Environment => true,
            SceneTextureLayerRole.Normal or SceneTextureLayerRole.Specular or SceneTextureLayerRole.Parallax or
                SceneTextureLayerRole.EnvironmentMask or SceneTextureLayerRole.Occlusion or
                SceneTextureLayerRole.MetallicRoughness or SceneTextureLayerRole.Transmission or
                SceneTextureLayerRole.Clearcoat or SceneTextureLayerRole.ClearcoatRoughness or
                SceneTextureLayerRole.ClearcoatNormal => false,
            _ => throw new InvalidDataException(
                "The texture layer role " + role + " has no color-space classification.")
        };
    }

    /// <summary>Maps a texture descriptor and its mip declarations.</summary>
    /// <param name="descriptor">The immutable descriptor.</param>
    /// <returns>The descriptor row.</returns>
    private static BlenderPackageTextureDescriptorManifest MapDescriptor(SceneTextureDescriptor descriptor)
    {
        var mips = new List<BlenderPackageTextureMipManifest>(descriptor.MipLevels.Count);
        foreach (var mip in descriptor.MipLevels)
        {
            mips.Add(new BlenderPackageTextureMipManifest(mip.Level, Name(mip.Presence), mip.Width, mip.Height,
                mip.Depth));
        }

        return new BlenderPackageTextureDescriptorManifest(descriptor.Width, descriptor.Height, descriptor.Depth,
            descriptor.ArrayLayers, descriptor.IsCube, mips.AsReadOnly(), descriptor.PixelFormatNamespace,
            descriptor.PixelFormatCode,
            descriptor.BitsPerPixel, Name(descriptor.Channels), descriptor.Compression, Name(descriptor.ColorSpace),
            Name(descriptor.ColorSpaceProvenance), descriptor.ColorSpaceEvidence, Name(descriptor.AlphaMeaning),
            descriptor.Layout);
    }

    /// <summary>Maps an optional source location without its asset reference.</summary>
    /// <param name="location">The optional provenance.</param>
    /// <returns>The location row, or null.</returns>
    internal static BlenderPackageSourceLocationManifest? MapLocation(SceneSourceLocation? location)
    {
        return location is null
            ? null
            : new BlenderPackageSourceLocationManifest(location.SourceIdentity, location.ElementIdentity,
                location.ByteOffset, location.ByteLength);
    }

    /// <summary>Maps an optional derivation record.</summary>
    /// <param name="derivation">The optional provenance.</param>
    /// <returns>The derivation row, or null.</returns>
    private static BlenderPackageImageDerivationManifest? MapDerivation(SceneImageDerivation? derivation)
    {
        return derivation is null
            ? null
            : new BlenderPackageImageDerivationManifest(derivation.Recipe, derivation.InputImageIndices,
                derivation.DetailsJson,
                derivation.Reason, derivation.Descriptor is { } descriptor ? MapDescriptor(descriptor) : null);
    }

    /// <summary>Maps the ordered display transforms, naming each shared implementation.</summary>
    /// <param name="transforms">The image's display rules.</param>
    /// <returns>The transform rows.</returns>
    private static ReadOnlyCollection<BlenderPackageDisplayTransformManifest> MapDisplayTransforms(
        IReadOnlyList<SceneImageDisplayTransform> transforms)
    {
        var rows = new List<BlenderPackageDisplayTransformManifest>(transforms.Count);
        foreach (var transform in transforms)
        {
            var reconstruction = transform as SceneNormalZReconstruction;
            rows.Add(new BlenderPackageDisplayTransformManifest(transform.GetType().Name, Name(transform.Provenance),
                transform.Evidence, reconstruction?.InputSigned, reconstruction?.PositiveZ));
        }

        return rows.AsReadOnly();
    }
}
