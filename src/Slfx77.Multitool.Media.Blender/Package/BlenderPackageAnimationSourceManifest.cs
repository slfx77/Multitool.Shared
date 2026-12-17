// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One original animation's declarations, independently of whether an executable action was admitted.</summary>
/// <param name="SourceIndex">Exact original clip ordinal; the collection contains every original in this order.</param>
/// <param name="Name">Unchanged original display name, which may repeat.</param>
/// <param name="OutputAnimationIndex">Actual ordinal in the legacy executable animations collection, or null without a legacy action.</param>
/// <param name="Metadata">Complete bounded source declarations as a nonexecuting object.</param>
/// <param name="Extras">Original object-shaped extras, or null.</param>
public sealed record BlenderPackageAnimationSourceManifest(
    int SourceIndex,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    int? OutputAnimationIndex,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string Metadata,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras)
{
    /// <summary>Version-twenty action ordinal shared by every direct rig; absent from earlier representations.</summary>
    public int? DirectActionIndex { get; init; }
}
