// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Returns independently owned sixteen-bit normal/scalar samples and resolved channel evidence.</summary>
/// <param name="Image">Prepared RGBA16, independent of both source buffers.</param>
/// <param name="Fidelity">Resolved evidence with the plan's original feature identities.</param>
internal sealed record ModelGltfNormalMap16Result(Rgba16Image Image, IReadOnlyList<ModelFidelityRow> Fidelity);
