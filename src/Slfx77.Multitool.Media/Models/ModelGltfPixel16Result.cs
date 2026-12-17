// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains independent RGBA16 samples and their resolved original-image fidelity.</summary>
/// <param name="Image">Owned little-endian unsigned sixteen-bit RGBA samples.</param>
/// <param name="Fidelity">Resolved preparation rows, including any measured signed-normal lowering.</param>
internal sealed record ModelGltfPixel16Result(Rgba16Image Image, IReadOnlyList<ModelFidelityRow> Fidelity);
