// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains prepared RGBA8 pixels for material-dependent processing without an encoded PNG or new source owner.</summary>
internal sealed class ModelGltfPixelResult
{
    /// <summary>Retains privately produced pixels and freezes their resolved preparation evidence.</summary>
    /// <param name="image">The prepared pixel storage that subsequent processing may borrow without decoding again.</param>
    /// <param name="fidelity">Resolved decoding and typed display-rule rows keyed by original image identity.</param>
    internal ModelGltfPixelResult(DecodedImage image, IEnumerable<ModelFidelityRow> fidelity)
    {
        Image = image;
        Fidelity = Array.AsReadOnly(fidelity.ToArray());
    }

    /// <summary>The decoded level-zero pixels; source bytes were never mutated.</summary>
    internal DecodedImage Image { get; }

    /// <summary>Resolved preparation rows; encoding or material-dependent changes have their own later evidence.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
