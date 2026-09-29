// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One source-declared node group; the script creates a collection per set and hides it by the layer selection.</summary>
/// <param name="Id">The exact ordinal identity, unique within the document.</param>
/// <param name="Label">The unchanged source display label, possibly empty.</param>
/// <param name="Members">Node indices in source order, including repetitions.</param>
/// <param name="DefaultOn">The source-declared initial visibility choice.</param>
/// <param name="ExclusiveGroup">The ordinal identity shared by mutually exclusive alternatives, or null.</param>
/// <param name="SourceKind">The opaque adapter-defined classification, retained without interpretation.</param>
public sealed record BlenderPackageLayerSetManifest(
    string Id,
    string Label,
    IReadOnlyList<int> Members,
    bool DefaultOn,
    string? ExclusiveGroup,
    string SourceKind);
