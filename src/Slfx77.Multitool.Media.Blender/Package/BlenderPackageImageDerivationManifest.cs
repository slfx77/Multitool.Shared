// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Image-production provenance retained as evidence; the script never executes the recipe name.</summary>
/// <param name="Recipe">The producing adapter's invariant recipe identity.</param>
/// <param name="InputImageIndices">Other document image indices in operand order.</param>
/// <param name="Details">Object-shaped recipe parameters or loss counters verbatim, or null.</param>
/// <param name="Reason">The reader's explanation of the derivation or recovery, or null.</param>
/// <param name="Descriptor">The produced payload's storage metadata, or null when no result bytes exist.</param>
public sealed record BlenderPackageImageDerivationManifest(
    string Recipe,
    IReadOnlyList<int> InputImageIndices,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Details,
    string? Reason,
    BlenderPackageTextureDescriptorManifest? Descriptor);
