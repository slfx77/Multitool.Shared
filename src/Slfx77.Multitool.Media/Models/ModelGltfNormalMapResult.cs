// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Returns independently owned normal/specular pixels and resolved channel-conversion evidence.</summary>
/// <param name="Image">The prepared RGBA8 pixels, independent of both source buffers.</param>
/// <param name="Fidelity">Resolved evidence with the plan's original feature identities.</param>
internal sealed record ModelGltfNormalMapResult(DecodedImage Image, IReadOnlyList<ModelFidelityRow> Fidelity);
