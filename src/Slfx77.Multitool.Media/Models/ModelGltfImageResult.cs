// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Returns only the prepared level-zero PNG and resolved fidelity, without a native payload or mip chain.</summary>
internal sealed class ModelGltfImageResult
{
    /// <summary>Retains the immutable prepared image and a copied resolved-row list.</summary>
    /// <param name="image">The newly owned PNG-only scene image.</param>
    /// <param name="fidelity">Resolved evidence associated with the original source index.</param>
    /// <param name="preparedPixels">
    ///     Optional already produced RGBA8 retained for another admitted consumer; null preserves the
    ///     prior lifetime. Higher-precision preparation uses its separate field.
    /// </param>
    /// <param name="preparedPixels16">Optional independent RGBA16 retained without an RGBA8 conversion.</param>
    internal ModelGltfImageResult(SceneImage image, IEnumerable<ModelFidelityRow> fidelity,
        DecodedImage? preparedPixels = null, Rgba16Image? preparedPixels16 = null)
    {
        Image = image;
        Fidelity = Array.AsReadOnly(fidelity.ToArray());
        PreparedPixels = preparedPixels;
        PreparedPixels16 = preparedPixels16;
    }

    /// <summary>The legacy PNG image with no original container, source display rules or unused mip payloads.</summary>
    internal SceneImage Image { get; }

    /// <summary>Resolved rows associated with the original document's image index.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>
    ///     Already produced independent RGBA8, retained only on explicit request; PNG-copy and DDS16 recipes do not
    ///     produce narrowed pixels for this field.
    /// </summary>
    internal DecodedImage? PreparedPixels { get; }

    /// <summary>Already produced independent RGBA16, retained only on explicit request.</summary>
    internal Rgba16Image? PreparedPixels16 { get; }
}
