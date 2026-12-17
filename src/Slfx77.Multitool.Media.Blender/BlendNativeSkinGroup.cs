// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>One stored Blender vertex-group membership after duplicate merging and RNA weight clamping.</summary>
/// <param name="Joint">The original palette index, also the importer's vertex-group index.</param>
/// <param name="Weight">The stored finite Float32 weight in [0, 1]; explicit clamped zero memberships are retained.</param>
internal readonly record struct BlendNativeSkinGroup(int Joint, float Weight);
