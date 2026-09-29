// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>A fully admitted native numeric clip, retaining its original identity and separate channel grids.</summary>
/// <param name="SourceIndex">The exact original document clip index; names may repeat.</param>
/// <param name="Name">The unchanged display label.</param>
/// <param name="DurationSeconds">The authored or last-key playback extent.</param>
/// <param name="Channels">Native channels in deterministic source order.</param>
/// <param name="Metadata">Bounded original source declarations; events and policies remain data, not executable callbacks.</param>
/// <param name="Extras">The original object-shaped extras.</param>
public sealed record BlenderPackageAnimationManifest(
    int SourceIndex,
    string Name,
    float DurationSeconds,
    IReadOnlyList<BlenderPackageAnimationChannelManifest> Channels,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Metadata,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras);
