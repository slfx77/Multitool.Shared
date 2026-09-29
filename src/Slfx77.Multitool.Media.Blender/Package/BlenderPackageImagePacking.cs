// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Selects which owned payload of one document image the package stores; admission decides, the writer checks.</summary>
/// <remarks>
///     The package writer never chooses a payload by container name or by decoding pixels. It validates that the
///     selected payload exists on the image and otherwise fails before any package byte is written.
/// </remarks>
public enum BlenderPackageImagePacking
{
    /// <summary>The exact original bytes of <see cref="SceneImageSource.Original" />.</summary>
    Original = 0,

    /// <summary>The reader-declared lossless bytes of <see cref="SceneImageSource.StandardPayload" />.</summary>
    StandardPayload = 1,

    /// <summary>The produced bytes of <see cref="SceneImageSource.Derivation" />.</summary>
    Derivation = 2,

    /// <summary>The legacy PNG level zero of an image constructed without a source form.</summary>
    LegacyPng = 3,

    /// <summary>No file: the content is explicitly missing and only the manifest entry with its reason is written.</summary>
    Missing = 4
}
