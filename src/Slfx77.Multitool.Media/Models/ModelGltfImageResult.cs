// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Returns only the prepared level-zero PNG and resolved fidelity, without a native payload or mip chain.</summary>
internal sealed class ModelGltfImageResult
{
    /// <summary>Retains the immutable prepared image and a copied resolved-row list.</summary>
    /// <param name="image">The newly owned PNG-only scene image.</param>
    /// <param name="fidelity">Resolved evidence associated with the original source index.</param>
    internal ModelGltfImageResult(SceneImage image, IEnumerable<ModelFidelityRow> fidelity)
    {
        Image = image;
        Fidelity = Array.AsReadOnly(fidelity.ToArray());
    }

    /// <summary>The legacy PNG image with no original container, source display rules or unused mip payloads.</summary>
    internal SceneImage Image { get; }
    /// <summary>Resolved rows associated with the original document's image index.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
